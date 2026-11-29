using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using AMCore.Domain;

namespace AMCore.Application;

public sealed class StructureFormatException(IReadOnlyList<string> problems)
    : Exception("Strukturdatei abgelehnt: " + string.Join(" ", problems.Take(3)))
{
    public IReadOnlyList<string> Problems { get; } = problems;
}

// Versioniertes Austauschformat der Objekthierarchie (eigene Festlegung, kein Herstellerformat).
public static class StructureFile
{
    public const string FormatName = "amcore-structure";
    public const int LegacyVersion = 1;
    public const int CurrentVersion = 2;
    public const int MaxBytes = 20_000_000;
    public const int MaxNodes = 50_000;
    private const int MaxProblems = 50;

    public static string Serialize(IReadOnlyList<Asset> assets, IReadOnlyList<AreaAssignment>? assignments = null)
    {
        var lookup = assets.ToLookup(x => x.ParentId ?? 0);
        var areaLookup = (assignments ?? []).ToLookup(x => x.AssetId);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
        {
            Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        }))
        {
            writer.WriteStartObject();
            writer.WriteString("format", FormatName);
            writer.WriteNumber("version", CurrentVersion);
            writer.WriteStartArray("nodes");
            WriteLevel(writer, lookup, areaLookup, 0);
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static void WriteLevel(Utf8JsonWriter writer, ILookup<long, Asset> lookup,
        ILookup<long, AreaAssignment> areaLookup, long parent)
    {
        foreach (var asset in lookup[parent].OrderBy(x => x.Id))
        {
            writer.WriteStartObject();
            writer.WriteString("kind", asset.Kind.ToString());
            writer.WriteString("name", asset.Name);
            var areas = areaLookup[asset.Id].Select(x => x.AreaName).DistinctBy(NameRules.Key)
                .Order(StringComparer.OrdinalIgnoreCase).ThenBy(x => x, StringComparer.Ordinal).ToArray();
            if (areas.Length > 0)
            {
                writer.WriteStartArray("areas");
                foreach (var area in areas) writer.WriteStringValue(area);
                writer.WriteEndArray();
            }
            if (lookup[asset.Id].Any())
            {
                writer.WriteStartArray("children");
                WriteLevel(writer, lookup, areaLookup, asset.Id);
                writer.WriteEndArray();
            }
            writer.WriteEndObject();
        }
    }

    // Liest die Datei vollständig ein. Bei jedem Fehler wird nichts zurückgegeben, sondern mit allen gefundenen Hinweisen abgelehnt.
    public static IReadOnlyList<StructureNode> Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (json.Length > MaxBytes)
            throw new StructureFormatException([$"Die Datei überschreitet {MaxBytes / 1_000_000} MB."]);
        JsonDocument document;
        try { document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 }); }
        catch (JsonException e) { throw new StructureFormatException([$"Kein gültiges JSON: {e.Message}"]); }
        using (document)
        {
            var reader = new Reader();
            IReadOnlyList<StructureNode> nodes = [];
            JsonElement nodesValue = default;
            var schemaVersion = 0;
            var nodesFound = false;
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                reader.Add("Die Datei muss ein JSON-Objekt enthalten.");
            else
            {
                bool formatOk = false, versionOk = false;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var property in root.EnumerateObject())
                {
                    if (!seen.Add(property.Name))
                    {
                        reader.Add($"Das Feld '{Printable(property.Name)}' kommt doppelt vor.");
                        continue;
                    }
                    switch (property.Name)
                    {
                        case "format":
                            formatOk = property.Value.ValueKind == JsonValueKind.String && property.Value.GetString() == FormatName;
                            break;
                        case "version":
                            versionOk = property.Value.ValueKind == JsonValueKind.Number &&
                                property.Value.TryGetInt32(out schemaVersion) &&
                                schemaVersion is >= LegacyVersion and <= CurrentVersion;
                            break;
                        case "nodes":
                            nodesFound = true;
                            nodesValue = property.Value;
                            break;
                        default:
                            reader.Add($"Unbekanntes Feld '{Printable(property.Name)}'.");
                            break;
                    }
                }
                if (!formatOk) reader.Add($"Das Feld 'format' fehlt oder ist nicht '{FormatName}'.");
                if (!versionOk) reader.Add($"Das Feld 'version' fehlt oder wird nicht unterstützt (erwartet {LegacyVersion} oder {CurrentVersion}).");
                if (!nodesFound) reader.Add("Das Feld 'nodes' fehlt.");
                else nodes = reader.Level(nodesValue, null, "", schemaVersion >= CurrentVersion);
            }
            if (reader.Problems.Count > 0) throw new StructureFormatException(reader.Problems);
            return nodes;
        }
    }

    private static string Printable(string? text)
    {
        if (text is null) return "fehlt";
        var clean = new string(text.Select(c => char.IsControl(c) ? '?' : c).ToArray());
        return clean.Length > 40 ? clean[..40] + "…" : clean;
    }

    private sealed class Reader
    {
        public readonly List<string> Problems = [];
        private int count;

        public void Add(string text)
        {
            if (Problems.Count < MaxProblems) Problems.Add(text);
        }

        public IReadOnlyList<StructureNode> Level(JsonElement array, NodeKind? parentKind, string parentPath,
            bool supportsAreas)
        {
            var result = new List<StructureNode>();
            var place = parentPath.Length == 0 ? "Oberste Ebene" : parentPath;
            if (array.ValueKind != JsonValueKind.Array)
            {
                Add($"{place}: Eine Liste wurde erwartet.");
                return result;
            }
            var expected = Hierarchy.ChildOf(parentKind);
            if (expected is null)
            {
                if (array.GetArrayLength() > 0) Add($"{place}: Unter einem Melder ist keine weitere Ebene vorgesehen.");
                return result;
            }
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in array.EnumerateArray())
            {
                if (Problems.Count >= MaxProblems) break;
                if (++count > MaxNodes)
                {
                    Add($"Mehr als {MaxNodes} Objekte in einer Datei.");
                    break;
                }
                var node = Node(item, expected.Value, parentPath, names, supportsAreas);
                if (node != null) result.Add(node);
            }
            return result;
        }

        private StructureNode? Node(JsonElement item, NodeKind expected, string parentPath, HashSet<string> names,
            bool supportsAreas)
        {
            var place = parentPath.Length == 0 ? "Oberste Ebene" : parentPath;
            if (item.ValueKind != JsonValueKind.Object)
            {
                Add($"{place}: Ein Objekt wurde erwartet.");
                return null;
            }
            string? kind = null, rawName = null;
            JsonElement children = default;
            var hasChildren = false;
            JsonElement areas = default;
            var hasAreas = false;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in item.EnumerateObject())
            {
                if (!seen.Add(property.Name))
                {
                    Add($"{place}: Das Feld '{Printable(property.Name)}' kommt doppelt vor.");
                    return null;
                }
                switch (property.Name)
                {
                    case "kind":
                        kind = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : null;
                        break;
                    case "name":
                        rawName = property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : null;
                        break;
                    case "children":
                        children = property.Value;
                        hasChildren = true;
                        break;
                    case "areas" when supportsAreas:
                        areas = property.Value;
                        hasAreas = true;
                        break;
                    default:
                        Add($"{place}: Unbekanntes Feld '{Printable(property.Name)}'.");
                        return null;
                }
            }
            if (rawName is null)
            {
                Add($"{place}: Das Feld 'name' fehlt oder ist kein Text.");
                return null;
            }
            string name;
            try { name = Hierarchy.Name(rawName); }
            catch (ArgumentException)
            {
                Add($"{place}: Ungültiger Name '{Printable(rawName)}' (1 bis 100 druckbare Zeichen erforderlich).");
                return null;
            }
            var path = parentPath.Length == 0 ? name : parentPath + " / " + name;
            if (kind != expected.ToString())
                Add($"{path}: Typ '{Printable(kind)}' passt nicht zur Ebene, erwartet '{expected}'.");
            if (!names.Add(NameRules.Key(name)))
                Add($"{path}: Der Name kommt auf dieser Ebene doppelt vor.");
            var areaNames = ReadAreas(areas, hasAreas, path);
            IReadOnlyList<StructureNode> nested = hasChildren
                ? Level(children, expected, path, supportsAreas)
                : Array.Empty<StructureNode>();
            return new StructureNode(expected, name, nested) { Areas = areaNames };
        }

        private IReadOnlyList<string> ReadAreas(JsonElement areas, bool present, string path)
        {
            if (!present) return [];
            if (areas.ValueKind != JsonValueKind.Array)
            {
                Add($"{path}: 'areas' muss eine Liste von Bereichsnamen sein.");
                return [];
            }
            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in areas.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String || item.GetString() is not string rawName)
                {
                    Add($"{path}: Jeder Bereichsname muss Text sein.");
                    continue;
                }
                string name;
                try { name = Hierarchy.Name(rawName); }
                catch (ArgumentException)
                {
                    Add($"{path}: Ungültiger Bereichsname '{Printable(rawName)}'.");
                    continue;
                }
                if (!seen.Add(NameRules.Key(name)))
                    Add($"{path}: Der Bereich '{Printable(name)}' ist mehrfach aufgeführt.");
                else result.Add(name);
            }
            return result;
        }
    }
}
