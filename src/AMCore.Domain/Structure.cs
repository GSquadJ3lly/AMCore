namespace AMCore.Domain;

// Knoten einer Strukturdatei. Der Typ ergibt sich aus der Tiefe und wird beim Einlesen gegen die Hierarchie geprüft.
public sealed record StructureNode(NodeKind Kind, string Name, IReadOnlyList<StructureNode> Children)
{
    public IReadOnlyList<string> Areas { get; init; } = [];
}

public static class NameRules
{
    // Entspricht dem SQLite-Vergleich NOCASE: nur ASCII-Buchstaben werden ohne Beachtung der Großschreibung verglichen.
    public static string Key(string name) => string.Create(name.Length, name, static (target, source) =>
    {
        for (var i = 0; i < source.Length; i++)
            target[i] = source[i] is >= 'A' and <= 'Z' ? (char)(source[i] + 32) : source[i];
    });
}
