using System.Net;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace EnWallPaper.Core;

public enum UpdateCheckStatus { UpdateAvailable, UpToDate, NoRelease, NoWindowsAsset }

public sealed record UpdateReleaseInfo(
    string Tag,
    Version Version,
    string? Name,
    Uri PageUrl,
    Uri AssetUrl,
    long AssetSize,
    string? Digest = null);

public sealed record UpdateDownloadProgress(long ReceivedBytes, long TotalBytes);

public sealed record UpdateCheckResult(UpdateCheckStatus Status, UpdateReleaseInfo? Release = null)
{
    public bool HasUpdate => Status == UpdateCheckStatus.UpdateAvailable && Release != null;
}

/// Keyless GitHub Releases update metadata. It scans recent releases for the Windows x64 zip rather than
/// blindly using the repository's latest release, because macOS and Windows releases can share the repository.
public static partial class UpdateChecker
{
    public const string WindowsAssetName = "EnWallPaper-windows-x64.zip";
    public const long MaximumAssetBytes = 512L << 20;
    public const string RepositoryWebUrl = "https://github.com/a1024053774/EnWallPaper";
    public static readonly Uri ReleasesApiUri = new("https://api.github.com/repos/a1024053774/EnWallPaper/releases?per_page=20");
    public static readonly Uri ReleasesAtomUri = new(RepositoryWebUrl + "/releases.atom");

    private static readonly HttpClient NoRedirectClient = CreateNoRedirectClient();

    public static async Task<UpdateCheckResult> CheckAsync(Version currentVersion, CancellationToken cancellationToken = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, ReleasesApiUri);
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var resp = await Http.SendAsync(req, cancellationToken);
        if (resp.StatusCode == HttpStatusCode.Forbidden) return await CheckAtomAsync(currentVersion, cancellationToken);
        if (resp.StatusCode == HttpStatusCode.NotFound) return new UpdateCheckResult(UpdateCheckStatus.NoRelease);
        if ((int)resp.StatusCode is < 200 or >= 300) throw new SourceException($"Update feed HTTP {(int)resp.StatusCode}");
        await using var stream = await resp.Content.ReadAsStreamAsync(cancellationToken);
        var json = await JsonNode.ParseAsync(stream, cancellationToken: cancellationToken) ?? throw new SourceException("Empty release JSON");
        return ParseReleases(json, currentVersion);
    }

    public static UpdateCheckResult ParseReleases(string json, Version currentVersion) =>
        ParseReleases(JsonNode.Parse(json) ?? throw new SourceException("Empty release JSON"), currentVersion);

    public static UpdateCheckResult ParseReleases(JsonNode json, Version currentVersion)
    {
        if (json is not JsonArray releases) return new UpdateCheckResult(UpdateCheckStatus.NoRelease);
        var sawStableRelease = false;
        UpdateReleaseInfo? best = null;
        foreach (var item in releases)
        {
            if (item is not JsonObject release || Bool(release, "draft") || Bool(release, "prerelease")) continue;
            sawStableRelease = true;
            var result = ParseReleaseObject(release, currentVersion);
            if (result.Release != null && (best == null || result.Release.Version > best.Version)) best = result.Release;
        }
        if (best != null) return new UpdateCheckResult(best.Version > currentVersion ? UpdateCheckStatus.UpdateAvailable : UpdateCheckStatus.UpToDate, best);
        return new UpdateCheckResult(sawStableRelease ? UpdateCheckStatus.NoWindowsAsset : UpdateCheckStatus.NoRelease);
    }

    public static UpdateCheckResult ParseLatestRelease(string json, Version currentVersion) =>
        ParseLatestRelease(JsonNode.Parse(json) ?? throw new SourceException("Empty release JSON"), currentVersion);

    public static UpdateCheckResult ParseLatestRelease(JsonNode json, Version currentVersion)
    {
        if (json is not JsonObject release) return new UpdateCheckResult(UpdateCheckStatus.NoRelease);
        if (Bool(release, "draft") || Bool(release, "prerelease")) return new UpdateCheckResult(UpdateCheckStatus.NoRelease);
        return ParseReleaseObject(release, currentVersion);
    }

    private static UpdateCheckResult ParseReleaseObject(JsonObject release, Version currentVersion)
    {
        var tag = release.S("tag_name");
        if (!TryParseVersion(tag, out var version)) return new UpdateCheckResult(UpdateCheckStatus.NoRelease);

        UpdateReleaseInfo? info = null;
        if (Uri.TryCreate(release.S("html_url"), UriKind.Absolute, out var pageUrl))
        {
            foreach (var asset in release.A("assets").Objects())
            {
                if (!string.Equals(asset.S("name"), WindowsAssetName, StringComparison.OrdinalIgnoreCase)) continue;
                var download = asset.S("browser_download_url");
                var size = asset.Int("size") ?? 0;
                if (!Uri.TryCreate(download, UriKind.Absolute, out var assetUrl) || size <= 0 || size > MaximumAssetBytes) continue;
                info = new UpdateReleaseInfo(tag!, version, release.S("name"), pageUrl, assetUrl, size, asset.S("digest"));
                break;
            }
        }

        if (info == null) return new UpdateCheckResult(UpdateCheckStatus.NoWindowsAsset);
        return new UpdateCheckResult(version > currentVersion ? UpdateCheckStatus.UpdateAvailable : UpdateCheckStatus.UpToDate, info);
    }

    public static IReadOnlyList<string> ReleaseTagsFromAtom(string xml)
    {
        var document = XDocument.Parse(xml);
        XNamespace atom = "http://www.w3.org/2005/Atom";
        var tags = new List<string>();
        foreach (var entry in document.Descendants(atom + "entry"))
        {
            var href = entry.Elements(atom + "link").Select(e => (string?)e.Attribute("href")).FirstOrDefault(h => h?.Contains("/releases/tag/", StringComparison.Ordinal) == true);
            if (href == null) continue;
            var tag = Uri.UnescapeDataString(href[(href.IndexOf("/releases/tag/", StringComparison.Ordinal) + "/releases/tag/".Length)..].Trim('/'));
            if (!string.IsNullOrWhiteSpace(tag) && !tags.Contains(tag)) tags.Add(tag);
        }
        return tags;
    }

    private static async Task<UpdateCheckResult> CheckAtomAsync(Version currentVersion, CancellationToken cancellationToken)
    {
        var xml = await Http.TextAsync(ReleasesAtomUri, cancellationToken);
        var sawVersionedRelease = false;
        UpdateReleaseInfo? best = null;
        foreach (var tag in ReleaseTagsFromAtom(xml).Take(10))
        {
            if (!TryParseVersion(tag, out var version)) continue;
            sawVersionedRelease = true;
            var info = await ResolveWebReleaseAsync(tag, version, cancellationToken);
            if (info != null && (best == null || info.Version > best.Version)) best = info;
        }
        if (best != null) return new UpdateCheckResult(best.Version > currentVersion ? UpdateCheckStatus.UpdateAvailable : UpdateCheckStatus.UpToDate, best);
        return new UpdateCheckResult(sawVersionedRelease ? UpdateCheckStatus.NoWindowsAsset : UpdateCheckStatus.NoRelease);
    }

    private static async Task<UpdateReleaseInfo?> ResolveWebReleaseAsync(string tag, Version version, CancellationToken cancellationToken)
    {
        var encodedTag = Uri.EscapeDataString(tag);
        var pageUrl = new Uri($"{RepositoryWebUrl}/releases/tag/{encodedTag}");
        var downloadPageUrl = new Uri($"{RepositoryWebUrl}/releases/download/{encodedTag}/{WindowsAssetName}");
        var current = downloadPageUrl;
        for (var redirect = 0; redirect < 4; redirect++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Head, current);
            using var resp = await Http.SendAsync(NoRedirectClient, req, cancellationToken);
            if (resp.StatusCode == HttpStatusCode.NotFound) return null;
            if ((int)resp.StatusCode is >= 300 and < 400 && resp.Headers.Location is { } location)
            {
                current = location.IsAbsoluteUri ? location : new Uri(current, location);
                continue;
            }
            if ((int)resp.StatusCode is < 200 or >= 300) throw new SourceException($"Update asset HTTP {(int)resp.StatusCode}");
            var size = resp.Content.Headers.ContentLength ?? 0;
            var pageHtml = await Http.TextAsync(pageUrl, cancellationToken);
            if (HtmlIndicatesPrerelease(pageHtml)) return null;
            return new UpdateReleaseInfo(tag, version, null, pageUrl, downloadPageUrl, size);
        }
        throw new SourceException("Update asset redirected too many times");
    }

    public static bool HtmlIndicatesPrerelease(string html) => html.Contains(">Pre-release<", StringComparison.Ordinal);

    public static bool TryParseVersion(string? text, out Version version)
    {
        version = new Version(0, 0, 0, 0);
        if (string.IsNullOrWhiteSpace(text)) return false;
        var match = VersionRegex().Match(text);
        if (!match.Success) return false;
        static int Part(GroupCollection groups, int index)
        {
            if (!groups[index].Success) return 0;
            return int.TryParse(groups[index].Value, out var part) ? part : -1;
        }
        var major = Part(match.Groups, 1);
        var minor = Part(match.Groups, 2);
        var build = Part(match.Groups, 3);
        var revision = Part(match.Groups, 4);
        if (major < 0 || minor < 0 || build < 0 || revision < 0) return false;
        version = new Version(major, minor, build, revision);
        return true;
    }

    public static async Task DownloadAssetAsync(UpdateReleaseInfo release, string destinationPath, IProgress<UpdateDownloadProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
        var tempPath = destinationPath + ".download";
        try
        {
            if (release.AssetSize <= 0 || release.AssetSize > MaximumAssetBytes) throw new SourceException($"Update size is invalid: {release.AssetSize} bytes");
            using var req = new HttpRequestMessage(HttpMethod.Get, release.AssetUrl);
            using var resp = await Http.SendAsync(req, cancellationToken);
            if ((int)resp.StatusCode is < 200 or >= 300) throw new SourceException($"Update download HTTP {(int)resp.StatusCode}");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(20));
            await using var input = await resp.Content.ReadAsStreamAsync(timeout.Token);
            await using var output = File.Create(tempPath);
            var buffer = new byte[1024 * 1024];
            long received = 0;
            while (true)
            {
                var read = await input.ReadAsync(buffer, timeout.Token);
                if (read == 0) break;
                await output.WriteAsync(buffer.AsMemory(0, read), timeout.Token);
                received += read;
                if (received > MaximumAssetBytes || received > release.AssetSize) throw new SourceException($"Update download exceeded the expected size: {received} bytes");
                progress?.Report(new UpdateDownloadProgress(received, release.AssetSize));
            }
            await output.FlushAsync(timeout.Token);
            output.Close();
            var actualSize = new FileInfo(tempPath).Length;
            if (release.AssetSize > 0 && actualSize != release.AssetSize) throw new SourceException($"Update size mismatch: {actualSize} bytes, expected {release.AssetSize}");
            if (release.Digest is { } digest && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
            {
                using var hashInput = File.OpenRead(tempPath);
                using var sha256 = SHA256.Create();
                var hash = Convert.ToHexString(sha256.ComputeHash(hashInput)).ToLowerInvariant();
                if (!string.Equals(hash, digest["sha256:".Length..], StringComparison.OrdinalIgnoreCase)) throw new SourceException("Update SHA-256 mismatch");
            }
            File.Move(tempPath, destinationPath, true);
        }
        catch
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            throw;
        }
    }

    private static bool Bool(JsonObject obj, string key)
    {
        var node = obj[key];
        return node is JsonValue value && value.TryGetValue<bool>(out var b) && b;
    }

    private static HttpClient CreateNoRedirectClient()
    {
        var handler = new HttpClientHandler { AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(Http.UserAgent);
        return client;
    }

    [GeneratedRegex(@"(?<!\d)(\d+)\.(\d+)(?:\.(\d+))?(?:\.(\d+))?", RegexOptions.Compiled)]
    private static partial Regex VersionRegex();
}
