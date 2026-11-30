using System.Security.Cryptography;
using System.Text;

namespace AMCore.Application;

// Optionale lokale Konten. PBKDF2 mit Zufallssalz, keine Klartextkennwörter.
// Ein Konto ohne Kennwort bleibt an die Windows-Sitzung gebunden und ist kein Schutz gegen Datenbankzugriff.
public static class Passwords
{
    private const int Iterations = 210_000;

    public static string Hash(string password)
    {
        if (password.Length < 8) throw new ArgumentException("Das Kennwort braucht mindestens 8 Zeichen.");
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, Iterations, HashAlgorithmName.SHA256, 32);
        return $"pbkdf2${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string password, string stored)
    {
        var parts = stored.Split('$');
        if (parts.Length != 4 || parts[0] != "pbkdf2" || !int.TryParse(parts[1], out var iterations)) return false;
        try
        {
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException) { return false; }
    }
}
