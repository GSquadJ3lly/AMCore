using System.Security.Cryptography;
using System.Text.Json;

namespace AMCore.Application;

public sealed record CompanyLicense(string Product, string Organization, Guid LicenseId)
{
    public static CompanyLicense Verify(byte[] file, string publicKey)
    {
        if (file.Length > 16384) throw new InvalidDataException("Lizenzdatei zu groß.");
        using var envelope = JsonDocument.Parse(file);
        var payload = envelope.RootElement.GetProperty("payload").GetBytesFromBase64();
        var signature = envelope.RootElement.GetProperty("signature").GetBytesFromBase64();
        using var rsa = RSA.Create();
        rsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _);
        if (rsa.KeySize < 2048 || !rsa.VerifyData(payload, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
            throw new InvalidDataException("Die Lizenzsignatur ist ungültig.");
        var license = JsonSerializer.Deserialize<CompanyLicense>(payload);
        if (license?.Product != "AMCore.Desktop" || license.LicenseId == Guid.Empty ||
            string.IsNullOrWhiteSpace(license.Organization) || license.Organization.Length > 120 ||
            license.Organization.Any(char.IsControl))
            throw new InvalidDataException("Die Lizenz enthält keine gültige Firmenzuordnung.");
        return license;
    }
}
