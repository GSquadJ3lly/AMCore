using System.Security.Cryptography;
using System.Text.Json;
using AMCore.Application;
using Xunit;

namespace AMCore.Tests;

public class CompanyLicenseTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SignedLicenseBindsProductAndOrganization(bool modified)
    {
        using var issuer = RSA.Create(2048);
        var key = Convert.ToBase64String(issuer.ExportSubjectPublicKeyInfo());
        var license = new CompanyLicense("AMCore.Desktop", "Testbetrieb", Guid.NewGuid());
        var payload = JsonSerializer.SerializeToUtf8Bytes(license);
        var signature = issuer.SignData(payload, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        if (modified) payload = JsonSerializer.SerializeToUtf8Bytes(license with { Organization = "Andere Firma" });
        var envelope = JsonSerializer.SerializeToUtf8Bytes(new { payload, signature });
        if (modified) Assert.Throws<InvalidDataException>(() => CompanyLicense.Verify(envelope, key));
        else Assert.Equal(license, CompanyLicense.Verify(envelope, key));
    }
}
