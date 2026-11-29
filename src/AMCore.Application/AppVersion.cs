using System.Globalization;

namespace AMCore.Application;

// Semantische Version mit optionalem Vorabteil. Build-Metadaten nach '+' werden ignoriert.
public readonly record struct AppVersion(int Major, int Minor, int Patch, string Pre = "") : IComparable<AppVersion>
{
    public static bool TryParse(string? text, out AppVersion version)
    {
        version = default;
        var value = text?.Trim();
        if (string.IsNullOrEmpty(value)) return false;
        if (value[0] is 'v' or 'V') value = value[1..];
        var plus = value.IndexOf('+');
        if (plus >= 0) value = value[..plus];
        var pre = "";
        var dash = value.IndexOf('-');
        if (dash >= 0)
        {
            pre = value[(dash + 1)..];
            value = value[..dash];
            if (pre.Length == 0) return false;
        }
        var parts = value.Split('.');
        if (parts.Length is not (3 or 4)) return false;
        var numbers = new int[parts.Length];
        for (var i = 0; i < parts.Length; i++)
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i])) return false;
        version = new AppVersion(numbers[0], numbers[1], numbers[2], pre);
        return true;
    }

    public int CompareTo(AppVersion other)
    {
        var result = Major.CompareTo(other.Major);
        if (result != 0) return result;
        result = Minor.CompareTo(other.Minor);
        if (result != 0) return result;
        result = Patch.CompareTo(other.Patch);
        if (result != 0) return result;
        var mine = Pre ?? "";
        var theirs = other.Pre ?? "";
        if (mine.Length == 0 && theirs.Length == 0) return 0;
        if (mine.Length == 0) return 1;
        if (theirs.Length == 0) return -1;
        return string.CompareOrdinal(mine, theirs);
    }

    public bool IsNewerThan(AppVersion other) => CompareTo(other) > 0;

    public override string ToString() => $"{Major}.{Minor}.{Patch}" + (string.IsNullOrEmpty(Pre) ? "" : "-" + Pre);
}
