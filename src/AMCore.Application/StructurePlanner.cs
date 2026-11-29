using AMCore.Domain;

namespace AMCore.Application;

// Geplanter Eintrag: ExistingId ist gesetzt, wenn das Objekt bereits vorhanden ist und unverändert bleibt.
public sealed record PlanEntry(StructureNode Node, string Name, string Path, long? ExistingId, IReadOnlyList<PlanEntry> Children);

public sealed record StructurePlan(IReadOnlyList<PlanEntry> Roots)
{
    public IEnumerable<PlanEntry> Entries()
    {
        var stack = new Stack<PlanEntry>(Roots.Reverse());
        while (stack.Count > 0)
        {
            var entry = stack.Pop();
            yield return entry;
            foreach (var child in entry.Children.Reverse()) stack.Push(child);
        }
    }

    public int AdditionCount => Entries().Count(x => x.ExistingId is null);
    public int ExistingCount => Entries().Count(x => x.ExistingId is not null);
    public IEnumerable<string> AddedPaths => Entries().Where(x => x.ExistingId is null).Select(x => x.Path);
}

// Reine Abgleichlogik ohne Datenbankzugriff: vergleicht eine Strukturdatei mit dem Bestand und plant ausschließlich Ergänzungen.
public static class StructurePlanner
{
    public static StructurePlan Plan(IReadOnlyList<Asset> assets, IReadOnlyList<StructureNode> nodes)
    {
        var lookup = assets.ToLookup(x => x.ParentId ?? 0);
        return new StructurePlan(Level(lookup, 0, null, nodes, ""));
    }

    private static List<PlanEntry> Level(ILookup<long, Asset> lookup, long parentId, NodeKind? parentKind,
        IReadOnlyList<StructureNode> nodes, string parentPath)
    {
        var place = parentPath.Length == 0 ? "Oberste Ebene" : parentPath;
        var expected = Hierarchy.ChildOf(parentKind);
        if (nodes.Count > 0 && expected is null)
            throw new StructureFormatException([$"{place}: Unter einem Melder ist keine weitere Ebene vorgesehen."]);
        var siblings = lookup[parentId].GroupBy(x => NameRules.Key(x.Name)).ToDictionary(x => x.Key, x => x.First());
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<PlanEntry>(nodes.Count);
        foreach (var node in nodes)
        {
            string name;
            try { name = Hierarchy.Name(node.Name); }
            catch (ArgumentException e) { throw new StructureFormatException([$"{place}: {e.Message}"]); }
            var path = parentPath.Length == 0 ? name : parentPath + " / " + name;
            if (node.Kind != expected)
                throw new StructureFormatException([$"{path}: Typ {node.Kind} passt nicht zur Ebene, erwartet {expected}."]);
            var key = NameRules.Key(name);
            if (!seen.Add(key))
                throw new StructureFormatException([$"{path}: Der Name kommt auf dieser Ebene doppelt vor."]);
            long? existingId = null;
            if (siblings.TryGetValue(key, out var found))
            {
                if (found.Kind != node.Kind)
                    throw new StructureFormatException([$"{path}: Das vorhandene Objekt hat den Typ {found.Kind}."]);
                existingId = found.Id;
            }
            var children = Level(lookup, existingId ?? -1, node.Kind, node.Children, path);
            result.Add(new PlanEntry(node, name, path, existingId, children));
        }
        return result;
    }
}
