using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace EnWallPaper.Core;

public class SourceException : Exception
{
    public SourceException(string message) : base(message) { }
    public SourceException(string message, Exception inner) : base(message, inner) { }
}

/// A server asked us to stop for a longer period. Offline downloads surface this as a pause instead of treating it
/// as an ordinary permanent failure.
public sealed class HttpRateLimitedException(string host, int retryAfterSeconds)
    : SourceException($"HTTP 429 from {host}; retry after {retryAfterSeconds}s")
{
    public string Host { get; } = host;
    public int RetryAfterSeconds { get; } = retryAfterSeconds;
}

/// Shared keyless HTTP access. Every request identifies the app honestly and honours Retry-After on HTTP 429.
public static class Http
{
    public const string UserAgent = "EnWallPaper/0.1 (personal Windows wallpaper app)";

    public static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var handler = new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All };
        var c = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        return c;
    }

    public static Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken = default) =>
        SendAsync(Client, request, cancellationToken);

    public static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpRequestMessage request, CancellationToken cancellationToken = default)
    {
        const int maxAttempts = 6;
        for (var attempt = 1; ; attempt++)
        {
            using var clone = await CloneAsync(request);
            var response = await client.SendAsync(clone, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if ((int)response.StatusCode != 429) return response;

            var retryAfter = response.Headers.RetryAfter;
            var wait = RetryAfter(retryAfter) ?? TimeSpan.FromSeconds(5);
            var reportedSeconds = ReportedRetryAfterSeconds(retryAfter) ?? Math.Max(1, (int)Math.Ceiling(wait.TotalSeconds));
            response.Dispose();
            if (attempt == maxAttempts) throw new HttpRateLimitedException(request.RequestUri?.Host ?? "server", reportedSeconds);
            await Task.Delay(wait, cancellationToken);
        }
    }

    private static TimeSpan? RetryAfter(RetryConditionHeaderValue? value)
    {
        if (value?.Delta is { } d) return Cap(d);
        if (value?.Date is { } date) return Cap(date - DateTimeOffset.UtcNow);
        return null;

        static TimeSpan Cap(TimeSpan value) => value < TimeSpan.Zero ? TimeSpan.Zero : value > TimeSpan.FromSeconds(10) ? TimeSpan.FromSeconds(10) : value;
    }


    private static int? ReportedRetryAfterSeconds(RetryConditionHeaderValue? value)
    {
        if (value?.Delta is { } delta) return Bounded(delta);
        if (value?.Date is { } date) return Bounded(date - DateTimeOffset.UtcNow);
        return null;

        static int Bounded(TimeSpan value) => Math.Clamp((int)Math.Ceiling(value.TotalSeconds), 1, 3600);
    }

    private static async Task<HttpRequestMessage> CloneAsync(HttpRequestMessage request)
    {
        var clone = new HttpRequestMessage(request.Method, request.RequestUri);
        foreach (var h in request.Headers) clone.Headers.TryAddWithoutValidation(h.Key, h.Value);
        if (request.Content != null)
        {
            var bytes = await request.Content.ReadAsByteArrayAsync();
            clone.Content = new ByteArrayContent(bytes);
            foreach (var h in request.Content.Headers) clone.Content.Headers.TryAddWithoutValidation(h.Key, h.Value);
        }
        return clone;
    }

    public static async Task<JsonNode> JsonAsync(Uri url, string accept = "application/json", CancellationToken cancellationToken = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Accept.ParseAdd(accept);
        using var resp = await SendAsync(req, cancellationToken);
        if ((int)resp.StatusCode is < 200 or >= 300)
            throw new SourceException($"HTTP {(int)resp.StatusCode} for {url.Host}");
        using var timeout = BodyTimeout(cancellationToken);
        await using var s = await resp.Content.ReadAsStreamAsync(timeout.Token);
        return await JsonNode.ParseAsync(s, cancellationToken: timeout.Token) ?? throw new SourceException("Empty JSON");
    }

    public static Uri Url(string baseUrl, IReadOnlyDictionary<string, string>? query = null)
    {
        if (query == null || query.Count == 0) return new Uri(baseUrl);
        var sep = baseUrl.Contains('?') ? '&' : '?';
        return new Uri(baseUrl + sep + string.Join('&', query.OrderBy(kv => kv.Key).Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}")));
    }

    public static async Task<byte[]> BytesAsync(Uri url, CancellationToken cancellationToken = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        using var resp = await SendAsync(req, cancellationToken);
        if ((int)resp.StatusCode is < 200 or >= 300)
            throw new SourceException($"Image HTTP {(int)resp.StatusCode}");
        using var timeout = BodyTimeout(cancellationToken);
        return await resp.Content.ReadAsByteArrayAsync(timeout.Token);
    }

    /// Downloads a body straight into an already-chosen temporary file. The caller validates the complete file and
    /// then moves it into its cache atomically; large images never need a second copy in memory.
    public static async Task DownloadToFileAsync(Uri url, string path, CancellationToken cancellationToken = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        using var resp = await SendAsync(req, cancellationToken);
        if ((int)resp.StatusCode is < 200 or >= 300)
            throw new SourceException($"Image HTTP {(int)resp.StatusCode}");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var timeout = BodyTimeout(cancellationToken);
        await using var input = await resp.Content.ReadAsStreamAsync(timeout.Token);
        await using var output = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);
        await input.CopyToAsync(output, timeout.Token);
    }

    public static async Task<string> TextAsync(Uri url, CancellationToken cancellationToken = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        using var resp = await SendAsync(req, cancellationToken);
        if ((int)resp.StatusCode is < 200 or >= 300)
            throw new SourceException($"HTTP {(int)resp.StatusCode} for {url.Host}");
        using var timeout = BodyTimeout(cancellationToken);
        return await resp.Content.ReadAsStringAsync(timeout.Token);
    }
    private static CancellationTokenSource BodyTimeout(CancellationToken cancellationToken)
    {
        var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(TimeSpan.FromSeconds(30));
        return linked;
    }

    private static async Task<T> WithBodyTimeout<T>(Func<CancellationToken, Task<T>> read, CancellationToken cancellationToken)
    {
        using var timeout = BodyTimeout(cancellationToken);
        return await read(timeout.Token);
    }
}

public static class JsonHelpers
{
    public static string? S(this JsonNode? node, string key)
    {
        var v = (node as JsonObject)?[key];
        if (v is not JsonValue value) return null;
        if (value.TryGetValue<string>(out var s))
        {
            s = s.Trim();
            return s.Length == 0 ? null : s;
        }
        return null;
    }

    public static JsonObject? O(this JsonNode? node, string key) => (node as JsonObject)?[key] as JsonObject;
    public static JsonArray? A(this JsonNode? node, string key) => (node as JsonObject)?[key] as JsonArray;
    public static IEnumerable<JsonObject> Objects(this JsonArray? array) => array?.OfType<JsonObject>() ?? [];

    public static int? Int(this JsonObject obj, string key)
    {
        var v = obj[key];
        if (v is JsonValue value)
        {
            if (value.TryGetValue<int>(out var i)) return i;
            if (value.TryGetValue<long>(out var l)) return checked((int)l);
        }
        return null;
    }

    public static string? NilIfEmpty(this string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
