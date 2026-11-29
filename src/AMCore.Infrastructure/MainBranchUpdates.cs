using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AMCore.Infrastructure;

public sealed record MainBuild(string Commit, long ArtifactId, string Digest);

// The caller owns the HttpClient. Production uses the framework's HTTPS redirect
// handling, which removes Authorization on redirect to GitHub's artifact storage.
public sealed class MainBranchUpdates(HttpClient http)
{
    public const string Repository = "GSquadJ3lly/AMCore";
    private const string Api = "https://api.github.com/repos/" + Repository + "/";
    private const long MaxBytes = 512L * 1024 * 1024;

    private async Task<HttpResponseMessage> Get(string path, string token, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Api + path);
        request.Headers.UserAgent.ParseAdd("AMCore-Desktop/0.2");
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        if (!string.IsNullOrWhiteSpace(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());
        var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (response.IsSuccessStatusCode) return response;
        var code = (int)response.StatusCode;
        response.Dispose();
        throw new HttpRequestException(code is 401 or 403 or 404
            ? $"GitHub meldet HTTP {code}. Repository-Zugriff, Tokenrechte und API-Limit prüfen."
            : $"GitHub meldet HTTP {code}.");
    }

    private async Task<JsonElement> Read(string path, string token, CancellationToken ct)
    {
        using var response = await Get(path, token, ct);
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        return json.RootElement.Clone();
    }

    public async Task<MainBuild?> Check(string current, string token, CancellationToken ct)
    {
        if (!IsCommit(current)) throw new InvalidOperationException("Dieser Build enthält keine gültige Commit-ID.");
        var branch = await Read("branches/main", token, ct);
        var sha = branch.GetProperty("commit").GetProperty("sha").GetString();
        if (!IsCommit(sha)) throw new InvalidDataException("Ungültiger main-Commit.");
        if (string.Equals(current, sha, StringComparison.OrdinalIgnoreCase)) return null;
        var comparison = await Read($"compare/{current}...{sha}?per_page=1", token, ct);
        if (comparison.GetProperty("status").GetString() != "ahead")
            throw new InvalidOperationException("Der installierte Stand lässt sich nicht vorwärts auf main aktualisieren.");
        var result = await Read($"actions/workflows/windows.yml/runs?branch=main&event=push&head_sha={sha}&status=success&per_page=10", token, ct);
        var run = result.GetProperty("workflow_runs").EnumerateArray().FirstOrDefault(x =>
            x.GetProperty("head_sha").GetString() == sha && x.GetProperty("head_branch").GetString() == "main" &&
            x.GetProperty("event").GetString() == "push" && x.GetProperty("conclusion").GetString() == "success" &&
            string.Equals(x.GetProperty("head_repository").GetProperty("full_name").GetString(), Repository, StringComparison.OrdinalIgnoreCase));
        if (run.ValueKind == JsonValueKind.Undefined)
            throw new InvalidOperationException("Für den aktuellen main-Stand liegt noch kein erfolgreicher Windows-Build vor.");
        var artifacts = await Read($"actions/runs/{run.GetProperty("id").GetInt64()}/artifacts", token, ct);
        var artifact = artifacts.GetProperty("artifacts").EnumerateArray().SingleOrDefault(x =>
            x.GetProperty("name").GetString() == "AMCore-Update-x64" && !x.GetProperty("expired").GetBoolean());
        if (artifact.ValueKind == JsonValueKind.Undefined)
            throw new InvalidOperationException("Das Updatepaket fehlt oder ist abgelaufen.");
        var digest = artifact.GetProperty("digest").GetString();
        if (digest == null || !Regex.IsMatch(digest, @"\Asha256:[a-fA-F0-9]{64}\z"))
            throw new InvalidDataException("GitHub liefert keine gültige Paketprüfsumme.");
        return new(sha!, artifact.GetProperty("id").GetInt64(), digest[7..]);
    }

    private static bool IsCommit(string? value) => value != null && Regex.IsMatch(value, @"\A[a-fA-F0-9]{40}\z");

    public async Task<string> Download(MainBuild build, Version installed, string token, string directory, CancellationToken ct)
    {
        using var response = await Get($"actions/artifacts/{build.ArtifactId}/zip", token, ct);
        if (response.Content.Headers.ContentLength > MaxBytes) throw new InvalidDataException("Updatepaket zu groß.");
        using var zip = new FileStream(Path.Combine(directory, "paket.zip"), FileMode.CreateNew,
            FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        using var body = await response.Content.ReadAsStreamAsync(ct);
        var buffer = new byte[81920];
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        int n;
        while ((n = await body.ReadAsync(buffer, ct)) > 0)
        {
            if (zip.Length + n > MaxBytes) throw new InvalidDataException("Updatepaket zu groß.");
            hash.AppendData(buffer, 0, n);
            await zip.WriteAsync(buffer.AsMemory(0, n), ct);
        }
        if (!Convert.ToHexString(hash.GetHashAndReset()).Equals(build.Digest, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Die Paketprüfsumme stimmt nicht überein.");
        zip.Position = 0;
        using var archive = new ZipArchive(zip, ZipArchiveMode.Read);
        var entry = archive.Entries.Single();
        var name = Regex.Match(entry.FullName, @"\AAMCore-(\d+\.\d+\.\d+)-Setup-x64\.exe\z");
        if (!name.Success || !Version.TryParse(name.Groups[1].Value, out var version) ||
            version < installed || entry.Length is <= 0 or > MaxBytes)
            throw new InvalidDataException("Unzulässige Installationsdatei oder ältere Produktversion.");
        var path = Path.Combine(directory, entry.Name);
        using var input = entry.Open();
        using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await input.CopyToAsync(output, ct);
        return path;
    }
}
