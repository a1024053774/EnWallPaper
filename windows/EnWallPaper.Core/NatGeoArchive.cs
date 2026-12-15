using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace EnWallPaper.Core;

/// Local catalogue, separate from the disposable cache of today's selections.
internal sealed class NatGeoArchive
{
    internal static readonly NatGeoArchive Shared = new(Path.Combine(AppPaths.RoamingData, "natgeo-archive.json"));
    private const int PageLimit = 400, PhotoLimit = 4000;
    private const string Photos = NatGeo.Base + "/photo-of-the-day/photo/";
    private const string Maps = NatGeo.Base + "/sitemaps/";
    private readonly string _path;
    private sealed record Snapshot(string[] PendingMaps, string[] Pages, int Next, Artwork[] Works);
    private volatile Snapshot _state = new([Maps + "sitemap.xml"], [], 0, []);
    private CancellationTokenSource? _run;
    internal bool Running => _run != null;
    internal string? Error { get; private set; }
    internal event Action? Changed;
    internal int Read => _state.Next;
    internal bool Complete => Read >= PageLimit || Saved.Count >= PhotoLimit ||
        (_state.PendingMaps.Length == 0 && Read >= _state.Pages.Length);
    internal IReadOnlyList<Artwork> Saved => _state.Works;

    internal NatGeoArchive(string path)
    {
        _path = path;
        if (!File.Exists(path)) return;
        try
        {
            if (JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(path), AppPaths.JsonOptions)
                is { PendingMaps: not null, Pages: not null, Works: not null, Next: >= 0 } loaded &&
                loaded.Next <= loaded.Pages.Length && loaded.Works.All(a => a?.ImageUrl?.Scheme == "https"))
                _state = loaded;
            else Error = "Invalid archive";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            Error = e.Message;
        }
        // Preserve unreadable catalogues until the owner moves them aside.
        _unreadable = Error != null;
    }

    private readonly bool _unreadable;
    internal void Pause() => _run?.Cancel();

    internal IReadOnlyList<Artwork> Include(IEnumerable<Artwork> latest) =>
        latest.Concat(Saved).DistinctBy(a => a.ImageUrl.GetLeftPart(UriPartial.Path)).ToArray();

    internal async Task GrowAsync()
    {
        if (Running || Complete || _unreadable) return;
        using var run = new CancellationTokenSource();
        _run = run;
        Error = null;
        Changed?.Invoke();
        try
        {
            await Task.Run(() => CollectAsync(Http.TextAsync, TimeSpan.FromSeconds(1), run.Token));
        }
        catch (OperationCanceledException) when (run.IsCancellationRequested) { }
        catch (Exception ex) when (ex is HttpRequestException or SourceException or OperationCanceledException
            or IOException or UnauthorizedAccessException or JsonException or System.Xml.XmlException)
        {
            Error = ex.Message;
        }
        finally
        {
            _run = null;
            Changed?.Invoke();
        }
    }

    internal async Task CollectAsync(Func<Uri, CancellationToken, Task<string>> read, TimeSpan pause, CancellationToken token)
    {
        async Task<string?> ReadEntry(Uri uri)
        {
            try { return await read(uri, token); }
            catch (SourceException ex) when (ex.Message.StartsWith("HTTP 404 ") || ex.Message.StartsWith("HTTP 410 "))
            {
                // A removed child must not strand later pages. Transient errors keep the cursor in place.
                return null;
            }
        }

        var stop = Math.Min(Read + 40, PageLimit);
        while (!Complete && Read < stop)
        {
            token.ThrowIfCancellationRequested();
            var state = _state;
            Snapshot next;
            if (Read == state.Pages.Length)
            {
                var url = state.PendingMaps[0];
                if (!url.StartsWith(Maps, StringComparison.Ordinal)) throw new SourceException("Invalid sitemap");
                var root = url == Maps + "sitemap.xml";
                var xml = root ? await read(new Uri(url), token) : await ReadEntry(new Uri(url));
                var document = xml == null ? null : XDocument.Parse(WithoutInvalidXmlControlCharacters(xml));
                if (document != null && document.Root?.Name.LocalName is not ("urlset" or "sitemapindex"))
                    throw new SourceException("Invalid sitemap");
                var links = document?.Descendants().Where(e => e.Name.LocalName == "loc")
                    .Select(e => e.Value.Trim()).Distinct().ToArray() ?? [];
                if (root && links.Length == 0) throw new SourceException("Empty sitemap");
                var pages = links.Where(l => l.StartsWith(Photos, StringComparison.Ordinal)).ToArray();
                Random.Shared.Shuffle(pages);
                var maps = state.PendingMaps.Skip(1);
                if (root)
                    maps = links.Where(l => l.StartsWith(Maps, StringComparison.Ordinal) && l != url);
                next = state with { PendingMaps = maps.ToArray(), Pages = state.Pages.Concat(pages).Distinct().Take(PageLimit).ToArray() };
            }
            else
            {
                var url = state.Pages[Read];
                if (!url.StartsWith(Photos, StringComparison.Ordinal)) throw new SourceException("Invalid photo page");
                var page = new Uri(url);
                var html = await ReadEntry(page);
                var found = html == null ? Enumerable.Empty<Artwork>() : Parse(html, page);
                next = state with { Next = Read + 1, Works = state.Works.Concat(found).DistinctBy(a => a.ImageUrl).Take(PhotoLimit).ToArray() };
            }
            AtomicFiles.WriteAllText(_path, JsonSerializer.Serialize(next, AppPaths.JsonOptions));
            _state = next;
            Changed?.Invoke();
            await Task.Delay(pause, token);
        }
    }

    private static string WithoutInvalidXmlControlCharacters(string xml)
    {
        static bool Invalid(char c) => c < 0x20 && c is not '\t' and not '\r' and not '\n';
        return xml.Any(Invalid) ? new string(xml.Where(c => !Invalid(c)).ToArray()) : xml;
    }

    private static IEnumerable<Artwork> Parse(string html, Uri page)
    {
        var spot = NatGeo.ParseState(html).O("page").O("content")?["mediaspotlight"];
        if (spot == null) throw new SourceException("Missing photo strip");
        foreach (var item in Pictures(spot))
        {
            if (item.S("src")?.Split('?')[0] is not { } src || !Uri.TryCreate(src, UriKind.Absolute, out var image)
                || image.Scheme != "https" || item.S("ttl") is not { } title || item.S("crdt") is not { } credit
                || TextCleaning.PlainText(item.S("dsc")) is not { Length: > 30 } summary) continue;
            yield return new Artwork
            {
                Source = SourceID.NatGeo, Id = $"natgeo:{image.AbsolutePath}", Title = title, Summary = summary,
                Artist = Regex.Replace(credit, @"^Photograph by\s+", ""), Credit = "National Geographic",
                ImageUrl = image, ThumbUrl = new Uri(src + "?w=600"), PageUrl = page,
                Genre = PhotoKinds.Classify(title + " " + summary)
            };
        }
    }

    private static IEnumerable<JsonObject> Pictures(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            if (obj["src"] != null) yield return obj;
            foreach (var field in obj)
                foreach (var child in Pictures(field.Value)) yield return child;
        }
        else if (node is JsonArray array)
            foreach (var item in array)
                foreach (var child in Pictures(item)) yield return child;
    }
}
