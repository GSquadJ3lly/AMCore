using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using AMCore.Application;
using Xunit;

namespace AMCore.Tests;

public sealed class UpdateTests : IDisposable
{
    private const string Repo = "GSquadJ3lly/AMCore";
    private const string InstallerFile = "AMCore-0.2.0-Setup-x64.exe";
    private readonly string folder = Directory.CreateTempSubdirectory("amcore-update-").FullName;

    private sealed class FakeHandler(Func<Uri, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request.RequestUri!));
    }

    private static HttpResponseMessage Reply(string text) => new(HttpStatusCode.OK) { Content = new StringContent(text) };

    private static UpdateService Service(Func<Uri, HttpResponseMessage> respond) =>
        new(new HttpClient(new FakeHandler(respond)), UpdateService.DefaultFeed, Repo);

    private static Func<Uri, HttpResponseMessage> Server(string json, byte[] installer, string checksums) => uri =>
        uri.AbsolutePath.EndsWith("SHA256SUMS") ? Reply(checksums)
        : uri.AbsolutePath.EndsWith(".exe") ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(installer) }
        : Reply(json);

    private static string ReleaseJson(string tag = "v0.2.0", string installer = InstallerFile, string host = "https://github.com",
        bool checksums = true, bool prerelease = false)
    {
        var url = $"{host}/{Repo}/releases/download/{tag}";
        var assets = new[]
        {
            new { name = installer, browser_download_url = $"{url}/{installer}" },
            new { name = "SHA256SUMS", browser_download_url = $"{url}/SHA256SUMS" }
        };
        return JsonSerializer.Serialize(new
        {
            tag_name = tag, draft = false, prerelease, body = "Neue Funktionen",
            html_url = $"https://github.com/{Repo}/releases/tag/{tag}",
            assets = assets.Take(checksums ? 2 : 1).ToArray()
        });
    }

    [Theory]
    [InlineData("0.1.0", 0, 1, 0, "")]
    [InlineData("v1.2.3", 1, 2, 3, "")]
    [InlineData("1.2.3+abcdef", 1, 2, 3, "")]
    [InlineData("0.1.0.0", 0, 1, 0, "")]
    [InlineData("2.0.0-rc.1", 2, 0, 0, "rc.1")]
    public void VersionsAreParsed(string text, int major, int minor, int patch, string pre)
    {
        Assert.True(AppVersion.TryParse(text, out var version));
        Assert.Equal(new AppVersion(major, minor, patch, pre), version);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1.2")]
    [InlineData("1.2.x")]
    [InlineData("1.2.3-")]
    [InlineData("-1.2.3")]
    public void InvalidVersionsAreRejected(string text) => Assert.False(AppVersion.TryParse(text, out _));

    [Theory]
    [InlineData("0.2.0", "0.1.0", true)]
    [InlineData("0.1.1", "0.1.0", true)]
    [InlineData("1.0.0", "1.0.0-rc.1", true)]
    [InlineData("1.0.0-rc.1", "1.0.0", false)]
    [InlineData("0.1.0", "0.1.0", false)]
    [InlineData("0.1.0", "0.10.0", false)]
    public void NewerVersionsAreDetected(string candidate, string current, bool newer)
    {
        Assert.True(AppVersion.TryParse(candidate, out var left));
        Assert.True(AppVersion.TryParse(current, out var right));
        Assert.Equal(newer, left.IsNewerThan(right));
    }

    [Fact]
    public void MatchingReleaseIsParsedAndPrereleaseIgnored()
    {
        var release = UpdateService.ParseRelease(ReleaseJson(), Repo);
        Assert.NotNull(release);
        Assert.Equal(new AppVersion(0, 2, 0, ""), release.Version);
        Assert.Equal(InstallerFile, release.InstallerName);
        Assert.Null(UpdateService.ParseRelease(ReleaseJson(prerelease: true), Repo));
    }

    [Fact]
    public void UntrustedOrIncompleteReleasesAreRejected()
    {
        Assert.Throws<UpdateException>(() => UpdateService.ParseRelease(ReleaseJson(host: "https://evil.example"), Repo));
        Assert.Throws<UpdateException>(() => UpdateService.ParseRelease(ReleaseJson(host: "http://github.com"), Repo));
        Assert.Throws<UpdateException>(() => UpdateService.ParseRelease(ReleaseJson(checksums: false), Repo));
        Assert.Throws<UpdateException>(() => UpdateService.ParseRelease(ReleaseJson(installer: "AMCore-0.3.0-Setup-x64.exe"), Repo));
        Assert.Throws<UpdateException>(() => UpdateService.ParseRelease(ReleaseJson(tag: "nightly"), Repo));
        Assert.Throws<UpdateException>(() => UpdateService.ParseRelease(ReleaseJson(), "Fremd/Repo"));
        Assert.Throws<UpdateException>(() => UpdateService.ParseRelease("[]", Repo));
        Assert.Throws<UpdateException>(() => UpdateService.ParseRelease("{ kaputt", Repo));
    }

    [Fact]
    public void ChecksumLookupUsesFileNameAndRejectsDefects()
    {
        var good = new string('a', 64);
        var other = new string('b', 64);
        var text = $"{other}  win-x64/AMCore.Desktop.exe\n{good}  installer/{InstallerFile}\n";
        Assert.Equal(good, UpdateService.ChecksumFor(text, InstallerFile));
        Assert.Equal(good, UpdateService.ChecksumFor($"{good} *{InstallerFile}", InstallerFile));
        Assert.Throws<UpdateException>(() => UpdateService.ChecksumFor(text, "Anderes.exe"));
        Assert.Throws<UpdateException>(() => UpdateService.ChecksumFor($"{new string('z', 64)}  {InstallerFile}", InstallerFile));
        Assert.Throws<UpdateException>(() =>
            UpdateService.ChecksumFor($"{good}  {InstallerFile}\n{other}  installer/{InstallerFile}", InstallerFile));
    }

    [Fact]
    public async Task CheckReturnsOnlyNewerReleasesAndReportsSourceProblems()
    {
        var service = Service(Server(ReleaseJson(), [1], ""));
        var found = await service.CheckAsync(new AppVersion(0, 1, 0, ""));
        Assert.NotNull(found);
        Assert.Equal(new AppVersion(0, 2, 0, ""), found.Version);
        Assert.Null(await service.CheckAsync(new AppVersion(0, 2, 0, "")));
        Assert.Null(await service.CheckAsync(new AppVersion(1, 0, 0, "")));
        var missing = Service(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        await Assert.ThrowsAsync<UpdateException>(() => missing.CheckAsync(default));
        var foreign = new UpdateService(new HttpClient(new FakeHandler(_ => Reply("{}"))), new Uri("https://evil.example/feed"), Repo);
        await Assert.ThrowsAsync<UpdateException>(() => foreign.CheckAsync(default));
    }

    [Fact]
    public async Task VerifiedInstallerIsStoredAndTamperedOneIsDiscarded()
    {
        byte[] payload = [1, 2, 3, 4, 5];
        var hash = Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();
        var service = Service(Server(ReleaseJson(), payload, $"{hash}  installer/{InstallerFile}\n"));
        var release = await service.CheckAsync(new AppVersion(0, 1, 0, ""));
        Assert.NotNull(release);
        var download = await service.DownloadAsync(release, folder, null);
        Assert.Equal(payload, await File.ReadAllBytesAsync(download.FilePath));
        Assert.True(UpdateService.Verify(download));
        await File.AppendAllTextAsync(download.FilePath, "x");
        Assert.False(UpdateService.Verify(download));

        var tamperedFolder = Path.Combine(folder, "bad");
        var bad = Service(Server(ReleaseJson(), payload, $"{new string('0', 64)}  installer/{InstallerFile}\n"));
        await Assert.ThrowsAsync<UpdateException>(() => bad.DownloadAsync(release, tamperedFolder, null));
        Assert.Empty(Directory.GetFiles(tamperedFolder));
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);
}
