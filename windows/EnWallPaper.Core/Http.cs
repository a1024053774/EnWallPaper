using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace EnWallPaper.Core;

public sealed class SourceException(string message) : Exception(message);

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

    public static async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken = default)
    {
        while (true)
        {
            using var clone = await CloneAsync(request);
            var response = await Client.SendAsync(clone, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if ((int)response.StatusCode != 429) return response;

            var wait = RetryAfter(response.Headers.RetryAfter) ?? TimeSpan.FromSeconds(5);
            response.Dispose();
            await Task.Delay(wait, cancellationToken);
        }
    }

    private static TimeSpan? RetryAfter(RetryConditionHeaderValue? value)
    {
        if (value?.Delta is { } d) return d;
        if (value?.Date is { } date) return date - DateTimeOffset.UtcNow;
        return null;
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
        await using var s = await resp.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonNode.ParseAsync(s, cancellationToken: cancellationToken) ?? throw new SourceException("Empty JSON");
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
        return await resp.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    public static async Task<string> TextAsync(Uri url, CancellationToken cancellationToken = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        using var resp = await SendAsync(req, cancellationToken);
        if ((int)resp.StatusCode is < 200 or >= 300)
            throw new SourceException($"HTTP {(int)resp.StatusCode} for {url.Host}");
        return await resp.Content.ReadAsStringAsync(cancellationToken);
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
