using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AMCore.Application;

public sealed record UpdateRelease(AppVersion Version, string Tag, string InstallerName, Uri InstallerUrl,
    Uri ChecksumsUrl, string Notes, Uri? PageUrl);

public sealed record DownloadedUpdate(string FilePath, string Sha256);

public sealed class UpdateException : Exception
{
    public UpdateException(string message) : base(message) { }
    public UpdateException(string message, Exception inner) : base(message, inner) { }
}

// Prüft eine feste GitHub-Release-Quelle und lädt den Installer. Nur HTTPS, nur github.com und githubusercontent.com,
// nur Dateien des konfigurierten Repositorys. Integrität: SHA-256 aus SHA256SUMS desselben Releases (keine Signaturprüfung).
// Der HttpClient sollte mit AllowAutoRedirect = false erstellt werden, weil Weiterleitungen hier einzeln geprüft werden.
public sealed class UpdateService(HttpClient http, Uri feed, string repository)
{
    public static readonly Uri DefaultFeed = new("https://api.github.com/repos/GSquadJ3lly/AMCore/releases/latest");
    public const string DefaultRepository = "GSquadJ3lly/AMCore";
    public static readonly Uri ReleasesPage = new("https://github.com/GSquadJ3lly/AMCore/releases");
    public const int MaxFeedBytes = 2_000_000;
    public const int MaxChecksumBytes = 100_000;
    public const long MaxInstallerBytes = 300_000_000;
    private const int MaxRedirects = 5;

    public static bool IsAllowed(Uri uri) => uri.Scheme == Uri.UriSchemeHttps &&
        (uri.Host is "api.github.com" or "github.com" || uri.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase));

    // Liefert das Release nur, wenn es neuer als die installierte Version ist.
    public async Task<UpdateRelease?> CheckAsync(AppVersion current, CancellationToken ct = default)
    {
        try
        {
            using var response = await GetAsync(feed, HttpCompletionOption.ResponseHeadersRead, ct);
            var json = Encoding.UTF8.GetString(await ReadLimitedAsync(response, MaxFeedBytes, ct));
            var release = ParseRelease(json, repository);
            return release is not null && release.Version.IsNewerThan(current) ? release : null;
        }
        catch (HttpRequestException e) { throw new UpdateException("Die Update-Quelle ist nicht erreichbar.", e); }
        catch (TaskCanceledException e) when (!ct.IsCancellationRequested)
        { throw new UpdateException("Zeitüberschreitung bei der Update-Quelle.", e); }
    }

    // Lädt den Installer in den Zielordner. Die Datei wird erst nach erfolgreicher Prüfsummenprüfung unter ihrem Namen abgelegt.
    public async Task<DownloadedUpdate> DownloadAsync(UpdateRelease release, string folder, IProgress<double>? progress,
        CancellationToken ct = default)
    {
        if (release.InstallerName != Path.GetFileName(release.InstallerName))
            throw new UpdateException("Der Installername ist ungültig.");
        Directory.CreateDirectory(folder);
        foreach (var old in Directory.EnumerateFiles(folder, "AMCore-*-Setup-x64.exe*"))
        {
            try { File.Delete(old); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        var target = Path.Combine(folder, release.InstallerName);
        var partial = target + ".part";
        try
        {
            string expected;
            using (var sums = await GetAsync(release.ChecksumsUrl, HttpCompletionOption.ResponseHeadersRead, ct))
                expected = ChecksumFor(Encoding.UTF8.GetString(await ReadLimitedAsync(sums, MaxChecksumBytes, ct)), release.InstallerName);
            using var response = await GetAsync(release.InstallerUrl, HttpCompletionOption.ResponseHeadersRead, ct);
            var length = response.Content.Headers.ContentLength;
            if (length > MaxInstallerBytes) throw new UpdateException("Der Installer ist größer als erlaubt.");
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var source = await response.Content.ReadAsStreamAsync(ct))
            await using (var file = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                var buffer = new byte[81920];
                long total = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, ct)) > 0)
                {
                    total += read;
                    if (total > MaxInstallerBytes) throw new UpdateException("Der Installer ist größer als erlaubt.");
                    hash.AppendData(buffer, 0, read);
                    await file.WriteAsync(buffer.AsMemory(0, read), ct);
                    if (length is > 0) progress?.Report((double)total / length.Value);
                }
            }
            var actual = Convert.ToHexString(hash.GetHashAndReset());
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                throw new UpdateException("Die Prüfsumme stimmt nicht überein. Das Update wurde verworfen.");
            File.Move(partial, target, overwrite: true);
            progress?.Report(1);
            return new DownloadedUpdate(target, expected);
        }
        catch (HttpRequestException e) { throw new UpdateException("Der Download ist fehlgeschlagen.", e); }
        catch (TaskCanceledException e) when (!ct.IsCancellationRequested)
        { throw new UpdateException("Zeitüberschreitung beim Download.", e); }
        catch (IOException e) { throw new UpdateException("Der Installer konnte nicht gespeichert werden.", e); }
        finally
        {
            try { if (File.Exists(partial)) File.Delete(partial); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    // Prüft unmittelbar vor dem Start erneut, dass die Datei der geprüften Prüfsumme entspricht.
    public static bool Verify(DownloadedUpdate update)
    {
        using var stream = File.OpenRead(update.FilePath);
        return string.Equals(Convert.ToHexString(SHA256.HashData(stream)), update.Sha256, StringComparison.OrdinalIgnoreCase);
    }

    public static UpdateRelease? ParseRelease(string json, string repository)
    {
        JsonDocument document;
        try { document = JsonDocument.Parse(json); }
        catch (JsonException e) { throw new UpdateException("Die Antwort der Update-Quelle ist kein gültiges JSON.", e); }
        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) throw new UpdateException("Unerwartete Antwort der Update-Quelle.");
            if (Flag(root, "draft") || Flag(root, "prerelease")) return null;
            var tag = Text(root, "tag_name");
            if (!AppVersion.TryParse(tag, out var version))
                throw new UpdateException($"Die Release-Version '{Shorten(tag, 40)}' ist ungültig.");
            string? installerName = null;
            Uri? installerUrl = null, checksumsUrl = null;
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    var name = Text(asset, "name");
                    if (name is null) continue;
                    if (name == "SHA256SUMS") checksumsUrl = AssetUrl(asset, repository);
                    else if (IsInstallerName(name, version))
                    {
                        installerName = name;
                        installerUrl = AssetUrl(asset, repository);
                    }
                }
            }
            if (installerName is null || installerUrl is null) throw new UpdateException("Das Release enthält keinen passenden Installer.");
            if (checksumsUrl is null) throw new UpdateException("Das Release enthält keine Prüfsummendatei SHA256SUMS.");
            Uri? page = Uri.TryCreate(Text(root, "html_url"), UriKind.Absolute, out var htmlUrl) && IsAllowed(htmlUrl) ? htmlUrl : null;
            return new UpdateRelease(version, tag!, installerName, installerUrl, checksumsUrl, Shorten(Text(root, "body"), 1500), page);
        }
    }

    // Liest eine Datei im Format von sha256sum und sucht anhand des Dateinamens (ohne Verzeichnis).
    public static string ChecksumFor(string text, string fileName)
    {
        string? found = null;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length < 66 || line[64] != ' ') continue;
            var name = line[64..].TrimStart(' ');
            if (name.StartsWith('*')) name = name[1..];
            if (name[(name.LastIndexOfAny(['/', '\\']) + 1)..] != fileName) continue;
            var hash = line[..64];
            if (!hash.All(Uri.IsHexDigit)) throw new UpdateException("Die Prüfsummendatei enthält einen ungültigen Eintrag.");
            if (found is not null && !string.Equals(found, hash, StringComparison.OrdinalIgnoreCase))
                throw new UpdateException("Die Prüfsummendatei enthält widersprüchliche Einträge.");
            found = hash;
        }
        return found?.ToLowerInvariant() ?? throw new UpdateException($"Keine Prüfsumme für {fileName} gefunden.");
    }

    private static bool IsInstallerName(string name, AppVersion version)
    {
        const string prefix = "AMCore-", suffix = "-Setup-x64.exe";
        if (name.Length <= prefix.Length + suffix.Length || !name.StartsWith(prefix, StringComparison.Ordinal) ||
            !name.EndsWith(suffix, StringComparison.Ordinal)) return false;
        var middle = name[prefix.Length..^suffix.Length];
        return name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-') &&
            AppVersion.TryParse(middle, out var parsed) && parsed.CompareTo(version) == 0;
    }

    private static Uri AssetUrl(JsonElement asset, string repository)
    {
        if (!Uri.TryCreate(Text(asset, "browser_download_url"), UriKind.Absolute, out var url) || !IsAllowed(url) ||
            url.Host != "github.com" ||
            !url.AbsolutePath.StartsWith($"/{repository}/releases/download/", StringComparison.OrdinalIgnoreCase))
            throw new UpdateException("Eine Download-Adresse des Releases ist nicht vertrauenswürdig.");
        return url;
    }

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    private static bool Flag(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private static string Shorten(string? text, int max)
    {
        if (text is null) return "";
        var clean = new string(text.Select(c => char.IsControl(c) && c is not ('\n' or '\r') ? '?' : c).ToArray());
        return clean.Length > max ? clean[..max] + "…" : clean;
    }

    // Folgt Weiterleitungen einzeln und prüft jede Zieladresse vor der Anfrage.
    private async Task<HttpResponseMessage> GetAsync(Uri uri, HttpCompletionOption option, CancellationToken ct)
    {
        var current = uri;
        for (var hop = 0; hop <= MaxRedirects; hop++)
        {
            if (!IsAllowed(current)) throw new UpdateException("Die Adresse der Update-Quelle ist nicht zulässig.");
            using var request = new HttpRequestMessage(HttpMethod.Get, current);
            request.Headers.UserAgent.ParseAdd("AMCore-Updater");
            var response = await http.SendAsync(request, option, ct);
            if (response.StatusCode is HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.SeeOther
                or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
            {
                var location = response.Headers.Location;
                response.Dispose();
                if (location is null) throw new UpdateException("Die Update-Quelle lieferte eine ungültige Weiterleitung.");
                current = location.IsAbsoluteUri ? location : new Uri(current, location);
                continue;
            }
            if (!response.IsSuccessStatusCode)
            {
                var status = (int)response.StatusCode;
                response.Dispose();
                throw new UpdateException(status == 404
                    ? "Es ist noch kein Release veröffentlicht. Der Updater funktioniert erst, wenn unter https://github.com/GSquadJ3lly/AMCore/releases ein Release mit Installer und SHA256SUMS liegt."
                    : $"Die Update-Quelle antwortete mit Status {status}. Ist das Release öffentlich lesbar?");
            }
            return response;
        }
        throw new UpdateException("Zu viele Weiterleitungen.");
    }

    private static async Task<byte[]> ReadLimitedAsync(HttpResponseMessage response, int limit, CancellationToken ct)
    {
        if (response.Content.Headers.ContentLength > limit) throw new UpdateException("Die Antwort der Update-Quelle ist zu groß.");
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[16384];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > limit) throw new UpdateException("Die Antwort der Update-Quelle ist zu groß.");
            buffer.Write(chunk, 0, read);
        }
        return buffer.ToArray();
    }
}
