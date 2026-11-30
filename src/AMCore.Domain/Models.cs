namespace AMCore.Domain;

public enum NodeKind { Kunde, Standort, Gebäude, Anlage, Zentrale, Meldergruppe, Melder }
public enum SignalKind { Brand, Einbruch, Überfall, Technik, Störung, Sabotage }
public enum Priority { Information = 1, Betriebsstörung, Alarm, Notfall }

public static class Hierarchy
{
    public static NodeKind? ChildOf(NodeKind? parent) => parent switch
    {
        null => NodeKind.Kunde,
        NodeKind.Kunde => NodeKind.Standort,
        NodeKind.Standort => NodeKind.Gebäude,
        NodeKind.Gebäude => NodeKind.Anlage,
        NodeKind.Anlage => NodeKind.Zentrale,
        NodeKind.Zentrale => NodeKind.Meldergruppe,
        NodeKind.Meldergruppe => NodeKind.Melder,
        _ => null
    };

    public static string Name(string value)
    {
        var name = value.Trim();
        if (name.Length is < 1 or > 100 || name.Any(char.IsControl))
            throw new ArgumentException("Bitte einen Namen mit 1 bis 100 druckbaren Zeichen eingeben.");
        return name;
    }
}

public sealed record Asset(long Id, long? ParentId, NodeKind Kind, string Name, long? ArchiveRootId = null)
{
    public bool IsArchived => ArchiveRootId.HasValue;
}
public sealed record Area(long Id, string Name);
public sealed record AreaAssignment(long AreaId, string AreaName, long AssetId, string AssetPath);
public sealed record SimulatedSignal(Guid DeliveryId, long AssetId, SignalKind Kind, DateTimeOffset Occurred);
public enum IntakeChannel { Simulation, Telefon, Funk, VorOrt, EMail }

public sealed record Alarm(long Id, long AssetId, string SourcePath, SignalKind Kind, Priority Priority,
    DateTimeOffset Occurred, DateTimeOffset? Acknowledged, string? Operator, IntakeChannel Channel = IntakeChannel.Simulation, string Report = "", AlarmState State = AlarmState.Offen)
{
    public string Status => State == AlarmState.InBearbeitung ? "In Bearbeitung" : State.ToString();
    public DateTime LocalTime => Occurred.LocalDateTime;
}
public sealed record JournalEntry(long Id, long? AlarmId, string Action, string Actor, DateTimeOffset Time,
    long? AssetId = null, string? Details = null)
{
    public DateTime LocalTime => Time.LocalDateTime;
}
