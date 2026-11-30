namespace AMCore.Application;

// Zulässige Arbeitsplatzeinstellungen. Unbekannte Schlüssel werden abgelehnt, damit keine beliebigen Werte gespeichert werden.
public static class StationSettings
{
    public const string Company = "betrieb.name";
    public const string StationName = "arbeitsplatz.name";
    public const string AudioEnabled = "akustik.aktiv";
    public const string AutoRefresh = "aktualisierung.sekunden";
    public const string Accent = "darstellung.akzent";
    public const string Compact = "darstellung.kompakt";

    public static readonly string[] Allowed = [Company, StationName, AudioEnabled, AutoRefresh, Accent, Compact];

    public static int MaxLength(string key) => key switch
    {
        Company or StationName => 100,
        _ => 20
    };

    public static bool Required(string key) => key is Company or StationName;

    public static void Validate(string key, string value)
    {
        switch (key)
        {
            case AudioEnabled:
            case Compact:
                if (value is not ("true" or "false")) throw new ArgumentException("Erwartet wird true oder false.");
                break;
            case AutoRefresh:
                if (!int.TryParse(value, out var seconds) || seconds is < 0 or > 300)
                    throw new ArgumentException("Aktualisierungsintervall: 0 bis 300 Sekunden, 0 schaltet ab.");
                break;
            case Accent:
                if (value is not ("petrol" or "blau" or "bernstein"))
                    throw new ArgumentException("Akzent: petrol, blau oder bernstein.");
                break;
        }
    }

    public static string Default(string key) => key switch
    {
        Company => "AMCore Sicherheit",
        StationName => "Arbeitsplatz 1",
        AudioEnabled => "true",
        AutoRefresh => "0",
        Accent => "petrol",
        Compact => "false",
        _ => ""
    };
}
