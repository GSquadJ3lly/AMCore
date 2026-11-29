using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using AMCore.Infrastructure;
using Xunit;

namespace AMCore.Tests;

public sealed class MainBranchUpdateTests
{
    private static readonly string Current = new('a', 40);
    private static readonly string Latest = new('b', 40);

    private sealed class Handler(Func<HttpRequestMessage, HttpContent> reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("api.github.com", request.RequestUri!.Host);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = reply(request) });
        }
    }

    private static StringContent Json(object value) => new(JsonSerializer.Serialize(value));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ResolvesOnlySuccessfulPushForMainHead(bool valid)
    {
        var run = new { head_sha = Latest, head_branch = valid ? "main" : "feature/test", @event = "push",
            conclusion = "success", head_repository = new { full_name = MainBranchUpdates.Repository }, id = 32 };
        using var client = new HttpClient(new Handler(request => request.RequestUri!.AbsolutePath.Split('/').Last() switch
        {
            "main" => Json(new { commit = new { sha = Latest } }),
            "runs" => Json(new { workflow_runs = new[] { run } }),
            "artifacts" => Json(new { artifacts = new[] { new { name = "AMCore-Update-x64", id = 17,
                expired = false, digest = "sha256:" + new string('f', 64) } } }),
            _ => Json(new { status = "ahead" })
        }));
        var service = new MainBranchUpdates(client);
        Assert.Null(await service.Check(Latest, "", default));
        if (valid) Assert.Equal(17, (await service.Check(Current, "", default))!.ArtifactId);
        else await Assert.ThrowsAsync<InvalidOperationException>(() => service.Check(Current, "", default));
    }

    [Theory]
    [InlineData("AMCore-0.2.1-Setup-x64.exe", true, true)]
    [InlineData("AMCore-0.2.1-Setup-x64.exe", false, false)]
    [InlineData("../AMCore-0.2.1-Setup-x64.exe", true, false)]
    [InlineData("AMCore-0.1.0-Setup-x64.exe", true, false)]
    public async Task ExtractsOnlyVerifiedInstaller(string name, bool goodDigest, bool accepted)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, true))
        using (var file = archive.CreateEntry(name).Open()) file.WriteByte(42);
        var bytes = stream.ToArray();
        var digest = goodDigest ? Convert.ToHexString(SHA256.HashData(bytes)) : new string('0', 64);
        using var client = new HttpClient(new Handler(_ => new ByteArrayContent(bytes)));
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            var task = new MainBranchUpdates(client).Download(new(Latest, 17, digest), new Version(0, 2, 0), "", folder.FullName, default);
            if (accepted) Assert.Equal(new byte[] { 42 }, await File.ReadAllBytesAsync(await task));
            else { await Assert.ThrowsAsync<InvalidDataException>(() => task); Assert.Empty(folder.GetFiles()); }
        }
        finally { folder.Delete(true); }
    }
}
