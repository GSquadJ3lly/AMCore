namespace AMCore.Domain;

public enum AlarmState { Offen, InBearbeitung, Erledigt }
public enum StationRole { Administrator, Operator, Betrachter }
public enum StepState { Ausstehend, Erledigt }

public static class TextRules
{
    // Freitext für Notizen, Maßnahmen und Einstellungen. Keine Steuerzeichen, begrenzte Länge.
    public static string Free(string? value, int max = 2000, bool required = false)
    {
        var text = (value ?? "").Trim();
        if (required && text.Length == 0) throw new ArgumentException("Bitte einen Text eingeben.");
        if (text.Length > max || text.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
            throw new ArgumentException($"Bitte bis zu {max} druckbare Zeichen eingeben.");
        return text;
    }
}

public sealed record Session(string Name, StationRole Role, string Ticket)
{
    public bool IsAdmin => Role == StationRole.Administrator;
    public bool CanOperate => Role is StationRole.Administrator or StationRole.Operator;
}

public sealed record WorkStep(long Id, int Position, string Text, int DueMinutes, StepState State,
    DateTimeOffset Due, DateTimeOffset? Done, string? Actor)
{
    public string StateText => State == StepState.Erledigt ? "Erledigt" : "Ausstehend";
    public DateTime LocalDue => Due.LocalDateTime;
}

public sealed record AlarmDetail(Alarm Alarm, AlarmState State, string Notes, int PlanVersion,
    IReadOnlyList<WorkStep> Steps, IReadOnlyList<JournalEntry> Protocol)
{
    public string StateText => State switch
    {
        AlarmState.InBearbeitung => "In Bearbeitung",
        AlarmState.Erledigt => "Erledigt",
        _ => "Offen"
    };
}

public sealed record PlanStep(int Position, string Text, int DueMinutes);
public sealed record PlanTemplate(long Id, SignalKind Kind, int Version, IReadOnlyList<PlanStep> Steps, long Updated, long? ScopeAssetId);
public sealed record SettingEntry(string Key, string Value, long Updated);
