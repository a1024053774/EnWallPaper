using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using static EnWallPaper.Core.CollectionHelpers;
using static EnWallPaper.Core.TextCleaning;

namespace EnWallPaper.Core;

public sealed record SourceOptions
{
    public string BingMarket { get; init; } = "zh-CN";
    public string? BingMonth { get; init; }
    public IReadOnlyList<string> LocalFolders { get; init; } = [];
}

/// Loads the picture list for one source. Every network source is keyless.
public static class SourceCatalog
{
    public static async Task<IReadOnlyList<Artwork>> LoadAsync(SourceID id, SourceOptions options, CancellationToken cancellationToken = default)
    {
        var items = id switch
        {
            SourceID.Masterpieces => Masterpieces.Load(),
            SourceID.Met => await Met.LoadAsync(cancellationToken),
            SourceID.Chicago => await Chicago.LoadAsync(cancellationToken),
            SourceID.Cleveland => await Cleveland.LoadAsync(cancellationToken),
            SourceID.Rijks => await Rijks.LoadAsync(cancellationToken),
            SourceID.NatGeo => await NatGeo.LoadLatestAsync(cancellationToken),
            SourceID.Bing => options.BingMonth is { } month
                ? await Bing.ArchiveAsync(options.BingMarket, month, cancellationToken)
                : await Bing.LoadAsync(options.BingMarket, cancellationToken),
            SourceID.Wikimedia => await Wikimedia.LoadAsync(cancellationToken),
            SourceID.Local => Local.Load(options.LocalFolders),
            _ => throw new ArgumentOutOfRangeException(nameof(id)),
        };
        if (items.Count == 0) throw new SourceException($"No pictures from {id}.");
        return items.Select(a => a.ArtistZh == null && PainterNames.Zh(a.Artist) is { } zh ? a with { ArtistZh = zh } : a).ToArray();
    }
}

/// Chinese names of painters in the bundled catalogue.
public static class PainterNames
{
    private static readonly Lazy<IReadOnlyDictionary<string, string>> Table = new(() =>
    {
        var t = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var w in Masterpieces.Load())
            if (w.Artist is { } a && w.ArtistZh is { } z) t.TryAdd(Key(a), z);
        return t;
    });

    public static string Key(string name) => RemoveDiacritics(name).Trim().ToLowerInvariant();

    public static string? Zh(string? artist) => artist != null && Table.Value.TryGetValue(Key(artist), out var zh) ? zh : null;

    public static string RemoveDiacritics(string text)
    {
        var normalized = text.Normalize(System.Text.NormalizationForm.FormD);
        var chars = normalized.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray();
        return new string(chars).Normalize(System.Text.NormalizationForm.FormC);
    }
}

public static class Masterpieces
{
    public sealed class CatalogFile
    {
        public string Built { get; set; } = "";
        public List<Work> Works { get; set; } = [];
    }

    public sealed class Work
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string? TitleZh { get; set; }
        public string? Artist { get; set; }
        public string? ArtistZh { get; set; }
        public int? Year { get; set; }
        public string Image { get; set; } = "";
        public string? Movement { get; set; }
        public string? Genre { get; set; }
        public string? Collection { get; set; }
    }

    public static string CatalogPath()
    {
        var output = Path.Combine(AppContext.BaseDirectory, "Assets", "Resources", "masterpieces.json");
        if (File.Exists(output)) return output;
        // `dotnet test`/interactive use may run from a project directory rather than a copied output.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var d = dir; d != null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "Sources", "WallCore", "Resources", "masterpieces.json");
            if (File.Exists(p)) return p;
        }
        throw new SourceException("Masterpieces catalogue missing");
    }

    private static IEnumerable<string> EnumerateFiles(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var dir = pending.Pop();
            IEnumerable<string> files;
            IEnumerable<string> dirs;
            try
            {
                files = Directory.EnumerateFiles(dir).ToArray();
                dirs = Directory.EnumerateDirectories(dir).ToArray();
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException) { continue; }
            foreach (var file in files) yield return file;
            foreach (var child in dirs) pending.Push(child);
        }
    }

    private static readonly JsonSerializerOptions ReadOptions = new() { PropertyNameCaseInsensitive = true };
    private static readonly object BundledGate = new();
    private static string? _bundledPath;
    private static DateTime _bundledWriteUtc;
    private static long _bundledLength;
    private static CatalogFile? _bundledFile;
    private static IReadOnlyList<Artwork>? _bundledArtworks;
    private static HashSet<string>? _bundledIds;

    private static CatalogFile DecodeCatalog(string path)
    {
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<CatalogFile>(json, ReadOptions) ?? throw new SourceException("Masterpieces catalogue unreadable");
    }

    /// The bundled catalogue is several megabytes and immutable during normal execution. Decode and convert it once,
    /// keyed by path/size/write time so tests or a replaced app resource still invalidate correctly.
    private static (CatalogFile File, IReadOnlyList<Artwork> Artworks, HashSet<string> Ids) BundledCatalog()
    {
        var path = CatalogPath();
        var info = new FileInfo(path);
        lock (BundledGate)
        {
            if (_bundledFile != null && _bundledArtworks != null && _bundledIds != null &&
                string.Equals(_bundledPath, path, StringComparison.OrdinalIgnoreCase) &&
                _bundledWriteUtc == info.LastWriteTimeUtc && _bundledLength == info.Length)
                return (_bundledFile, _bundledArtworks, _bundledIds);
            var file = DecodeCatalog(path);
            var artworks = ArtworksFrom(file.Works).ToArray();
            var ids = file.Works.Select(w => w.Id).ToHashSet();
            _bundledPath = path;
            _bundledWriteUtc = info.LastWriteTimeUtc;
            _bundledLength = info.Length;
            _bundledFile = file;
            _bundledArtworks = artworks;
            _bundledIds = ids;
            return (file, artworks, ids);
        }
    }

    private static IEnumerable<Artwork> ArtworksFrom(IEnumerable<Work> works)
    {
        var seen = new HashSet<string>();
        foreach (var w in works)
        {
            if (!seen.Add(w.Id) || string.IsNullOrWhiteSpace(w.Title)) continue;
            var baseUrl = w.Image.Replace("http://", "https://", StringComparison.OrdinalIgnoreCase);
            if (!Uri.TryCreate(baseUrl + "?width=3840", UriKind.Absolute, out var img)) continue;
            var page = w.Id.StartsWith("File:", StringComparison.Ordinal)
                ? new Uri("https://commons.wikimedia.org/wiki/" + Uri.EscapeDataString(w.Id))
                : new Uri("https://www.wikidata.org/wiki/" + w.Id);
            yield return new Artwork
            {
                Id = "wd:" + w.Id,
                Source = SourceID.Masterpieces,
                Title = w.Title,
                Artist = w.Artist,
                Date = w.Year?.ToString(),
                Credit = w.Collection,
                ImageUrl = img,
                ThumbUrl = new Uri(baseUrl + "?width=480"),
                PageUrl = page,
                Genre = Genre.Normalize(w.Genre),
                Movement = MovementNames.Normalize(w.Movement),
                TitleZh = w.TitleZh == null ? null : ChineseText.ToSimplified(w.TitleZh),
                ArtistZh = w.ArtistZh == null ? null : ChineseText.ToSimplified(w.ArtistZh),
            };
        }
    }

    public static IReadOnlyList<Work> BundledWorks() => BundledCatalog().File.Works;

    /// The bundled catalogue plus every readable user catalogue. The returned QIDs are only the works
    /// genuinely introduced by user files; a user entry repeating a bundled work neither shadows it nor is marked user-added.
    public static (IReadOnlyList<Artwork> Artworks, HashSet<string> UserQids) LoadWithUserQIDs(string? catalogDirectory = null)
    {
        var bundled = BundledCatalog();
        var userQids = new HashSet<string>();
        var userWorks = new List<Work>();
        foreach (var path in UserCatalog.Files(catalogDirectory))
        {
            CatalogFile file;
            try { file = UserCatalog.Decode(path); }
            catch { continue; }
            foreach (var w in file.Works)
            {
                if (string.IsNullOrWhiteSpace(w.Title) || bundled.Ids.Contains(w.Id)) continue;
                userQids.Add(w.Id);
                userWorks.Add(w);
            }
        }
        if (userWorks.Count == 0) return (bundled.Artworks, userQids);
        return (bundled.Artworks.Concat(ArtworksFrom(userWorks)).ToArray(), userQids);
    }

    public static IReadOnlyList<Artwork> Load() => LoadWithUserQIDs().Artworks;
}

public static class Met
{
    public static async Task<IReadOnlyList<Artwork>> LoadAsync(CancellationToken cancellationToken = default)
    {
        var search = await Http.JsonAsync(Http.Url("https://collectionapi.metmuseum.org/public/collection/v1.1/search?departmentId=11&isHighlight=true&hasImages=true&limit=500"), cancellationToken: cancellationToken);
        var ids = search.A("objectIDs")?.Select(n => n!.GetValue<int>()).OrderBy(_ => Random.Shared.Next()).Take(24).ToArray() ?? [];
        return await ConcurrentMap(ids, 6, async id =>
        {
            try
            {
                var o = await Http.JsonAsync(Http.Url($"https://collectionapi.metmuseum.org/public/collection/v1/objects/{id}"), cancellationToken: cancellationToken);
                if (!Uri.TryCreate(o.S("primaryImage"), UriKind.Absolute, out var img)) return null;
                return new Artwork
                {
                    Id = $"met:{id}", Source = SourceID.Met, Title = o.S("title") ?? "Untitled",
                    Artist = o.S("artistDisplayName"), Date = o.S("objectDate"),
                    Summary = string.Join(" · ", new[] { o.S("medium"), o.S("dimensions") }.Where(x => !string.IsNullOrEmpty(x))).NilIfEmpty(),
                    Credit = "The Metropolitan Museum of Art, New York",
                    ImageUrl = img,
                    ThumbUrl = Uri.TryCreate(o.S("primaryImageSmall"), UriKind.Absolute, out var thumb) ? thumb : null,
                    PageUrl = Uri.TryCreate(o.S("objectURL"), UriKind.Absolute, out var page) ? page : null,
                };
            }
            catch { return null; }
        });
    }
}

public static class Chicago
{
    public static async Task<IReadOnlyList<Artwork>> LoadAsync(CancellationToken cancellationToken = default)
    {
        var url = Http.Url("https://api.artic.edu/api/v1/artworks/search", new Dictionary<string, string>
        {
            ["query[bool][must][0][term][is_public_domain]"] = "true",
            ["query[bool][must][1][term][is_boosted]"] = "true",
            ["query[bool][must][2][term][artwork_type_id]"] = "1",
            ["fields"] = "id,title,artist_title,artist_display,date_display,image_id,short_description,description,medium_display,style_title",
            ["limit"] = "100",
        });
        var root = await Http.JsonAsync(url, cancellationToken: cancellationToken);
        var iiif = root.O("config").S("iiif_url") ?? "https://www.artic.edu/iiif/2";
        return root.A("data").Objects().SelectMany(d =>
        {
            var imageID = d.S("image_id");
            var id = d.Int("id");
            if (imageID == null || id == null) return [];
            return new[]
            {
                new Artwork
                {
                    Id = $"aic:{id}", Source = SourceID.Chicago, Title = d.S("title") ?? "Untitled",
                    Artist = d.S("artist_title") ?? d.S("artist_display"), Date = d.S("date_display"),
                    Summary = PlainText(d.S("short_description")) ?? PlainText(d.S("description")),
                    Credit = "Art Institute of Chicago",
                    ImageUrl = new Uri($"{iiif}/{imageID}/full/3000,/0/default.jpg"),
                    ThumbUrl = new Uri($"{iiif}/{imageID}/full/600,/0/default.jpg"),
                    PageUrl = new Uri($"https://www.artic.edu/artworks/{id}"),
                    Movement = d.S("style_title"),
                }
            };
        }).ToArray();
    }
}

public static class Cleveland
{
    public static async Task<IReadOnlyList<Artwork>> LoadAsync(CancellationToken cancellationToken = default)
    {
        var url = Http.Url("https://openaccess-api.clevelandart.org/api/artworks/", new Dictionary<string, string>
        { ["type"] = "Painting", ["has_image"] = "1", ["cc0"] = "1", ["highlight"] = "1", ["limit"] = "200" });
        var root = await Http.JsonAsync(url, cancellationToken: cancellationToken);
        return root.A("data").Objects().SelectMany(d =>
        {
            var images = d.O("images");
            var id = d.Int("id");
            if (id == null || !Uri.TryCreate((images?.O("print") ?? images?.O("web")).S("url"), UriKind.Absolute, out var img)) return [];
            var creator = d.A("creators").Objects().FirstOrDefault().S("description");
            return new[]
            {
                new Artwork
                {
                    Id = $"cma:{id}", Source = SourceID.Cleveland, Title = d.S("title") ?? "Untitled",
                    Artist = creator == null ? null : Regex.Replace(creator, @"\s*\(.*\)$", ""),
                    Date = d.S("creation_date"),
                    Summary = PlainText(d.S("wall_description")) ?? PlainText(d.S("description")),
                    Credit = "Cleveland Museum of Art",
                    ImageUrl = img,
                    ThumbUrl = Uri.TryCreate(images?.O("web").S("url"), UriKind.Absolute, out var thumb) ? thumb : null,
                    PageUrl = Uri.TryCreate(d.S("url"), UriKind.Absolute, out var page) ? page : null,
                }
            };
        }).ToArray();
    }
}

public static class Rijks
{
    private static readonly string[] Painters =
    [
        "Rembrandt van Rijn", "Johannes Vermeer", "Frans Hals", "Jan Havicksz. Steen",
        "Hendrick Avercamp", "Jacob Isaacksz. van Ruisdael", "Pieter de Hooch", "Aelbert Cuyp",
        "Willem Claesz. Heda", "Jan van Huysum", "Rachel Ruysch", "Vincent van Gogh",
        "Paulus Potter", "Meindert Hobbema", "Gerard ter Borch (II)", "Isaac Israëls",
    ];
    private const string English = "http://vocab.getty.edu/aat/300388277";
    private const string DescriptionType = "http://vocab.getty.edu/aat/300435452";

    public static async Task<IReadOnlyList<Artwork>> LoadAsync(CancellationToken cancellationToken = default)
    {
        var picks = Painters.OrderBy(_ => Random.Shared.Next()).Take(4);
        var ids = new List<string>();
        foreach (var p in picks)
        {
            try
            {
                var page = await Http.JsonAsync(Http.Url("https://data.rijksmuseum.nl/search/collection",
                    new Dictionary<string, string> { ["type"] = "painting", ["imageAvailable"] = "true", ["creator"] = p }), cancellationToken: cancellationToken);
                ids.AddRange(page.A("orderedItems").Objects().Select(o => o.S("id")).Where(s => s != null)!.Cast<string>().OrderBy(_ => Random.Shared.Next()).Take(6));
            }
            catch { }
        }
        return await ConcurrentMap(ids, 6, id => ResolveAsync(id, cancellationToken));
    }

    private static async Task<JsonObject> LinkedDataAsync(string url, CancellationToken cancellationToken)
        => (await Http.JsonAsync(new Uri(url), "application/ld+json", cancellationToken)) as JsonObject ?? throw new SourceException("Rijks");

    private static bool IsEnglish(JsonObject j) => j.A("language").Objects().Any(x => x.S("id") == English);

    private static async Task<Artwork?> ResolveAsync(string objectID, CancellationToken cancellationToken)
    {
        try
        {
            var o = await LinkedDataAsync(objectID, cancellationToken);
            var visual = o.A("shows").Objects().FirstOrDefault().S("id");
            if (visual == null) return null;
            var v = await LinkedDataAsync(visual, cancellationToken);
            var digital = v.A("digitally_shown_by").Objects().FirstOrDefault().S("id");
            if (digital == null) return null;
            var d = await LinkedDataAsync(digital, cancellationToken);
            var full = d.A("access_point").Objects().FirstOrDefault().S("id");
            if (full == null) return null;
            var baseUrl = full.Replace("/full/max/0/default.jpg", "");

            var names = o.A("identified_by").Objects().Where(x => x.S("type") == "Name").ToArray();
            var title = (names.FirstOrDefault(IsEnglish) ?? names.FirstOrDefault()).S("content") ?? "Untitled";
            var texts = o.A("referred_to_by").Objects().Where(t => t.A("classified_as").Objects().Any(x => x.S("id") == DescriptionType)).ToArray();
            var summaryJSON = texts.FirstOrDefault(IsEnglish) ?? texts.FirstOrDefault();
            var prod = o.O("produced_by");
            var artist = (prod?.A("referred_to_by").Objects().FirstOrDefault(IsEnglish) ?? prod?.A("referred_to_by").Objects().FirstOrDefault()).S("content");
            var dates = prod?.O("timespan")?.A("identified_by").Objects().ToArray() ?? [];
            var objectNumber = o.A("identified_by").Objects().FirstOrDefault(x => x.S("type") == "Identifier").S("content");
            return new Artwork
            {
                Id = "rijks:" + objectID.Split('/').Last(), Source = SourceID.Rijks, Title = title,
                Artist = artist, Date = (dates.FirstOrDefault(IsEnglish) ?? dates.FirstOrDefault()).S("content"),
                Summary = summaryJSON.S("content"), Credit = "Rijksmuseum, Amsterdam",
                ImageUrl = new Uri($"{baseUrl}/full/max/0/default.jpg"),
                ThumbUrl = new Uri($"{baseUrl}/full/600,/0/default.jpg"),
                PageUrl = objectNumber == null ? null : new Uri($"https://www.rijksmuseum.nl/en/collection/{objectNumber}"),
                Language = summaryJSON != null && IsEnglish(summaryJSON) ? "en" : "nl",
            };
        }
        catch { return null; }
    }
}

public static class Bing
{
    public static async Task<IReadOnlyList<Artwork>> LoadAsync(string market, CancellationToken cancellationToken = default)
    {
        var root = await Http.JsonAsync(Http.Url("https://www.bing.com/HPImageArchive.aspx",
            new Dictionary<string, string> { ["format"] = "js", ["idx"] = "0", ["n"] = "8", ["mkt"] = market }), cancellationToken: cancellationToken);
        var lang = BingMarket.All.FirstOrDefault(m => m.Id == market)?.Language ?? "en";
        return root.A("images").Objects().SelectMany(i =>
        {
            var baseUrl = i.S("urlbase"); var day = i.S("startdate");
            if (baseUrl == null || day == null) return [];
            var copyright = i.S("copyright") ?? "";
            var summary = copyright; string? credit = null;
            var m = Regex.Match(copyright, @"\s*[\(（]©.*[\)）]\s*$");
            if (m.Success)
            {
                summary = copyright[..m.Index];
                credit = m.Value.Trim().Trim(' ', '(', ')', '（', '）');
            }
            var title = i.S("title") is { } t && t != "Info" ? t : summary;
            return new[]
            {
                new Artwork
                {
                    Id = $"bing:{market}:{day}", Source = SourceID.Bing, Title = title,
                    Date = $"{day[..4]}-{day.Substring(4, 2)}-{day.Substring(6, 2)}",
                    Summary = title == summary ? null : summary, Credit = credit,
                    ImageUrl = new Uri($"https://www.bing.com{baseUrl}_UHD.jpg"),
                    ThumbUrl = new Uri($"https://www.bing.com{baseUrl}_800x480.jpg"),
                    PageUrl = Uri.TryCreate(i.S("copyrightlink"), UriKind.Absolute, out var page) ? page : null,
                    Language = lang,
                }
            };
        }).ToArray();
    }

    public static async Task<IReadOnlyList<Artwork>> ArchiveAsync(string market, string month, CancellationToken cancellationToken = default)
    {
        var mkt = BingMarket.All.FirstOrDefault(m => m.Id == market) ?? throw new SourceException("Bing");
        var url = new Uri($"https://bing.npanuhin.me/{mkt.ArchiveKey}.{month.Replace("-", ".")}.min.json");
        var rows = (await Http.JsonAsync(url, cancellationToken: cancellationToken)) as JsonArray ?? throw new SourceException("Bing archive");
        return rows.Reverse().OfType<JsonObject>().SelectMany(r =>
        {
            var day = r.S("date");
            if (day == null || !Uri.TryCreate(r.S("url"), UriKind.Absolute, out var image)) return [];
            var title = r.S("caption") ?? r.S("title") ?? day;
            var thumb = r.S("bing_url")?.Replace("_UHD.jpg", "_800x480.jpg");
            return new[]
            {
                new Artwork
                {
                    Id = $"bing:{market}:{day.Replace("-", "")}", Source = SourceID.Bing, Title = title,
                    Date = day, Summary = r.S("description") ?? (r.S("title") == title ? null : r.S("title")),
                    Credit = r.S("copyright")?.Trim('©', ' '), ImageUrl = image,
                    ThumbUrl = Uri.TryCreate(thumb, UriKind.Absolute, out var t) ? t : image,
                    Language = mkt.Language,
                }
            };
        }).ToArray();
    }
}

public static class Wikimedia
{
    public static async Task<IReadOnlyList<Artwork>> LoadAsync(CancellationToken cancellationToken = default)
    {
        var days = Enumerable.Range(0, 8).Select(i => DateTime.UtcNow.Date.AddDays(-i).ToString("yyyy-MM-dd")).ToArray();
        var items = await ConcurrentMap(days, 4, day => OneAsync(day, cancellationToken));
        return items.OrderByDescending(a => a.Date).ToArray();
    }

    private static async Task<Artwork?> OneAsync(string day, CancellationToken cancellationToken)
    {
        try
        {
            var root = await Http.JsonAsync(Http.Url("https://commons.wikimedia.org/w/api.php", new Dictionary<string, string>
            {
                ["action"] = "query", ["format"] = "json", ["formatversion"] = "2", ["generator"] = "images",
                ["titles"] = $"Template:Potd/{day}", ["prop"] = "imageinfo", ["iiprop"] = "url|size|extmetadata",
                ["iiurlwidth"] = "3840", ["iiextmetadatafilter"] = "Artist|LicenseShortName|ImageDescription|ObjectName",
            }), cancellationToken: cancellationToken);
            var page = root.O("query")?.A("pages").Objects().FirstOrDefault();
            var info = page?.A("imageinfo").Objects().FirstOrDefault();
            if (info == null || !Uri.TryCreate(info.S("thumburl") ?? info.S("url"), UriKind.Absolute, out var img)) return null;
            var meta = info.O("extmetadata");
            string? M(string k) => PlainText(meta?.O(k).S("value"));
            var fileTitle = Regex.Replace((page!.S("title") ?? "").Replace("File:", ""), @"\.[A-Za-z]{3,4}$", "");
            var thumbText = info.S("thumburl")?.Replace("3840px-", "800px-");
            return new Artwork
            {
                Id = $"potd:{day}", Source = SourceID.Wikimedia, Title = M("ObjectName") ?? fileTitle,
                Artist = M("Artist"), Date = day, Summary = M("ImageDescription"),
                Credit = string.Join(" · ", new[] { "Wikimedia Commons", M("LicenseShortName") }.Where(x => !string.IsNullOrEmpty(x))),
                ImageUrl = img,
                ThumbUrl = Uri.TryCreate(thumbText, UriKind.Absolute, out var thumb) ? thumb : null,
                PageUrl = Uri.TryCreate(info.S("descriptionurl"), UriKind.Absolute, out var pageUrl) ? pageUrl : null,
            };
        }
        catch { return null; }
    }
}

public static class NatGeo
{
    public const string Base = "https://www.nationalgeographic.com";

    public static async Task<IReadOnlyList<Artwork>> LoadLatestAsync(CancellationToken cancellationToken = default)
    {
        var front = await StateAsync("/photo-of-the-day", cancellationToken);
        var raw = new List<JsonObject>();
        PhotosIn(front, raw);
        var queue = LinksIn(front).ToList();
        var done = new HashSet<string>();
        while (queue.Count > 0 && done.Count < 5)
        {
            var next = queue[0]; queue.RemoveAt(0);
            if (!done.Add(next)) continue;
            try
            {
                var page = await StateAsync(next, cancellationToken);
                PhotosIn(page, raw);
                queue.AddRange(LinksIn(page).Where(l => !done.Contains(l)));
            }
            catch { }
        }
        var seen = new HashSet<string>();
        return raw.SelectMany(o =>
        {
            var crops = o.A("crps").Objects().ToArray();
            var src = crops.FirstOrDefault(c => c.S("nm") == "raw").S("url") ?? o.S("src");
            if (src == null || !seen.Add(src) || !Uri.TryCreate(src, UriKind.Absolute, out var url)) return [];
            var thumb = crops.FirstOrDefault(c => c.S("nm") == "3x2").S("url") ?? src;
            var summary = PlainText(o.S("dsc"));
            return new[]
            {
                new Artwork
                {
                    Id = $"natgeo:{url.Segments.Last()}", Source = SourceID.NatGeo, Title = o.S("ttl") ?? "Photo of the Day", Artist = o.S("crdt"),
                    Summary = summary, Credit = "National Geographic", ImageUrl = url,
                    ThumbUrl = new Uri(thumb + "?w=600"), PageUrl = new Uri(Base + "/photo-of-the-day"),
                    Genre = PhotoKinds.Classify(string.Join(' ', new[] { o.S("ttl"), summary, o.S("altText") }.Where(x => x != null))),
                }
            };
        }).ToArray();
    }

    private static async Task<JsonNode> StateAsync(string path, CancellationToken cancellationToken)
    {
        var html = await Http.TextAsync(new Uri(Base + path), cancellationToken);
        return ParseState(html);
    }

    internal static JsonNode ParseState(string html)
    {
        var start = html.IndexOf("window['__natgeo__']=", StringComparison.Ordinal);
        if (start < 0) throw new SourceException("National Geographic");
        start += "window['__natgeo__']=".Length;
        var end = html.IndexOf(";</script>", start, StringComparison.Ordinal);
        if (end < 0) throw new SourceException("National Geographic");
        return JsonNode.Parse(html[start..end]) ?? throw new SourceException("National Geographic");
    }

    private static void PhotosIn(JsonNode? node, List<JsonObject> output)
    {
        if (node is JsonObject o)
        {
            if (o["crps"] != null && o.S("crdt") != null && (o.S("dsc")?.Length ?? 0) > 40 && o.S("ttl") != null)
            {
                output.Add(o); return;
            }
            foreach (var v in o) PhotosIn(v.Value, output);
        }
        else if (node is JsonArray a) foreach (var v in a) PhotosIn(v, output);
    }

    private static IReadOnlyList<string> LinksIn(JsonNode html)
    {
        var s = html.ToJsonString();
        return Regex.Matches(s, @"/photography/article/photo-of-the-day-[a-z]+-20\d\d[a-z0-9-]*")
            .Select(m => m.Value).Distinct().ToArray();
    }
}

public enum PhotoKind { Wildlife, Ocean, Landscape, Sky, Culture, Places }

public static class PhotoKinds
{
    private static readonly Dictionary<PhotoKind, string[]> Words = new()
    {
        [PhotoKind.Wildlife] = ["animal", "bird", "bear", "lion", "tiger", "elephant", "wolf", "fox", "deer", "monkey", "ape", "gorilla", "penguin", "owl", "eagle", "insect", "butterfly", "bee", "frog", "snake", "crocodile", "cattle", "horse", "cow", "seal", "leopard", "giraffe", "zebra", "flamingo", "meerkat", "toucan", "wildlife", "zoo", "species", "nest", "fungi", "flower"],
        [PhotoKind.Ocean] = ["underwater", "ocean", "sea ", "reef", "coral", "diver", "whale", "dolphin", "shark", "jellyfish", "clownfish", "fish", "coast", "wave", "beach", "tide", "marine", "bubbles"],
        [PhotoKind.Landscape] = ["mountain", "desert", "forest", "glacier", "ice", "volcano", "lake", "river", "canyon", "waterfall", "snow", "valley", "dune", "landscape", "island", "cave", "tree", "field", "countryside", "storm", "lightning"],
        [PhotoKind.Sky] = ["night sky", "star", "milky way", "moon", "aurora", "northern lights", "eclipse", "astronom", "galaxy", "comet", "sunset", "sunrise"],
        [PhotoKind.Culture] = ["festival", "dance", "tradition", "community", "children", "woman", "women", "girl", "boy", "family", "fisher", "farmer", "ritual", "celebrat", "ceremony", "people", "portrait", "father", "mother", "royal", "worship", "pilgrim", "village"],
        [PhotoKind.Places] = ["city", "temple", "church", "mosque", "building", "architecture", "ruins", "ancient", "market", "street", "bridge", "tunnel", "mine", "castle", "palace", "atrium", "station"],
    };

    private static readonly Dictionary<PhotoKind, Regex> Patterns = Words.ToDictionary(kv => kv.Key, kv =>
    {
        var alts = kv.Value.Select(key =>
        {
            var w = Regex.Escape(key.Trim());
            return key is "celebrat" or "astronom" ? w + @"\w*" : w + "(?:s|es)?";
        });
        return new Regex(@"\b(?:" + string.Join('|', alts) + @")\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    });

    public static string Classify(string text)
    {
        var best = Patterns.Select(kv => (kv.Key, Count: kv.Value.Matches(text).Select(m => m.Value.ToLowerInvariant()).Distinct().Count()))
            .OrderByDescending(x => x.Count).First();
        return best.Count == 0 ? "other" : best.Key.ToString().ToLowerInvariant();
    }
}

public static class Local
{
    private static readonly HashSet<string> Exts = new(StringComparer.OrdinalIgnoreCase) { "jpg", "jpeg", "png", "heic", "tif", "tiff", "webp" };

    private static IEnumerable<string> EnumerateFiles(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var dir = pending.Pop();
            IEnumerable<string> files;
            IEnumerable<string> dirs;
            try
            {
                files = Directory.EnumerateFiles(dir).ToArray();
                dirs = Directory.EnumerateDirectories(dir).ToArray();
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException) { continue; }
            foreach (var file in files) yield return file;
            foreach (var child in dirs) pending.Push(child);
        }
    }

    public static IReadOnlyList<Artwork> Load(IEnumerable<string> configuredFolders)
    {
        var folders = configuredFolders.ToArray();
        if (folders.Length == 0)
        {
            folders = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Web", "Wallpaper"),
            }.Where(Directory.Exists).ToArray();
        }
        var output = new List<Artwork>();
        var notes = LocalNotes.All();
        foreach (var folder in folders)
        {
            var files = EnumerateFiles(folder);
            foreach (var file in files)
            {
                if (!Exts.Contains(Path.GetExtension(file).TrimStart('.')) || file.Contains($"{Path.DirectorySeparatorChar}Solid Colors{Path.DirectorySeparatorChar}")) continue;
                var art = new Artwork
                {
                    Id = "local:" + file, Source = SourceID.Local, Title = Path.GetFileNameWithoutExtension(file),
                    Credit = new DirectoryInfo(folder).Name, ImageUrl = new Uri(file), ThumbUrl = new Uri(file), PageUrl = new Uri(file),
                };
                if (notes.TryGetValue(file, out var note)) art = note.Apply(art);
                output.Add(art);
                if (output.Count >= 2000) return output;
            }
        }
        return output.OrderBy(a => a.Title, StringComparer.CurrentCulture).ToArray();
    }
}

public sealed record LocalNote
{
    public string Title { get; init; } = "";
    public string Artist { get; init; } = "";
    public string Date { get; init; } = "";
    public string Summary { get; init; } = "";
    public string Credit { get; init; } = "";

    public Artwork Apply(Artwork art)
    {
        static string? V(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        var updated = art with
        {
            Title = V(Title) ?? art.Title,
            Artist = V(Artist),
            Date = V(Date),
            Summary = V(Summary),
            Credit = V(Credit) ?? art.Credit,
        };
        if (new[] { Title, Artist, Summary }.Any(s => s.Any(c => c is >= '\u4e00' and <= '\u9fff')))
            updated = updated with { Language = "zh-Hans", TitleZh = updated.Title, ArtistZh = updated.Artist };
        return updated;
    }
}

public static class LocalNotes
{
    public static string FilePath => Path.Combine(AppPaths.RoamingData, "local-notes.json");

    public static LocalNote For(Artwork art)
    {
        var key = art.ImageUrl.IsFile ? art.ImageUrl.LocalPath : art.ImageUrl.ToString();
        return All().TryGetValue(key, out var note) ? note : new LocalNote
        {
            Title = art.Title,
            Artist = art.Artist ?? "",
            Date = art.Date ?? "",
            Summary = art.Summary ?? "",
            Credit = art.Credit ?? "",
        };
    }

    public static Dictionary<string, LocalNote> All()
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, LocalNote>>(File.ReadAllText(FilePath), AppPaths.JsonOptions) ?? [];
        }
        catch { return []; }
    }

    public static void Save(LocalNote note, Artwork art)
    {
        var notes = All();
        var key = art.ImageUrl.IsFile ? art.ImageUrl.LocalPath : art.ImageUrl.ToString();
        if (note == new LocalNote()) notes.Remove(key); else notes[key] = note;
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        AtomicFiles.WriteAllText(FilePath, JsonSerializer.Serialize(notes, AppPaths.JsonOptions));
    }
}

/// The last list fetched for each source, on disk, so opening a source can show it while the network refreshes it.
public static class ListCache
{
    public static string DirectoryPath => Path.Combine(AppPaths.LocalCache, "lists");

    public static string? Key(SourceID id, SourceOptions options) => id switch
    {
        SourceID.Masterpieces or SourceID.Local => null,
        SourceID.Bing => $"bing-{options.BingMarket}-{options.BingMonth ?? "latest"}",
        _ => id.ToString().ToLowerInvariant(),
    };

    public static IReadOnlyList<Artwork>? Load(string? key)
    {
        if (key == null) return null;
        try { return JsonSerializer.Deserialize<List<Artwork>>(File.ReadAllText(Path.Combine(DirectoryPath, key + ".json")), AppPaths.JsonOptions); }
        catch { return null; }
    }

    public static void Save(IReadOnlyList<Artwork> list, string? key)
    {
        if (key == null) return;
        Directory.CreateDirectory(DirectoryPath);
        AtomicFiles.WriteAllText(Path.Combine(DirectoryPath, key + ".json"), JsonSerializer.Serialize(list, AppPaths.JsonOptions));
    }
}

public static class OfflineCatalog
{
    public static IReadOnlyList<Artwork> Artworks() => Masterpieces.Load();
}

public static class AppPaths
{
    // Tests and isolated validation installs can redirect every writable path without touching a real user profile.
    public static string LocalCache => Environment.GetEnvironmentVariable("ENWALLPAPER_CACHE_DIR") is { Length: > 0 } custom
        ? custom
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EnWallPaper");
    public static string RoamingData => Environment.GetEnvironmentVariable("ENWALLPAPER_DATA_DIR") is { Length: > 0 } custom
        ? custom
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EnWallPaper");
    public static string Originals => Path.Combine(LocalCache, "originals");
    public static string Rendered => Path.Combine(LocalCache, "rendered");
    public static string Thumbs => Path.Combine(LocalCache, "thumbs");
    public static string DefaultSaveFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "EnWallPaper");

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };
}

public static class TextCleaning
{
    public static string? PlainText(string? html)
    {
        if (string.IsNullOrEmpty(html)) return null;
        var s = Regex.Replace(html, "<[^>]+>", "");
        foreach (var (k, v) in new[] { ("&amp;", "&"), ("&quot;", "\""), ("&#39;", "'"), ("&nbsp;", " "), ("&lt;", "<"), ("&gt;", ">"), ("&#8217;", "’") })
            s = s.Replace(k, v);
        s = Regex.Replace(s, @"\s+", " ").Trim();
        return s.Length == 0 ? null : s;
    }
}

internal static class CollectionHelpers
{
    /// Runs transform over items with at most limit in flight, keeping input order and dropping nulls.
    internal static async Task<IReadOnlyList<TOut>> ConcurrentMap<TIn, TOut>(IReadOnlyList<TIn> items, int limit, Func<TIn, Task<TOut?>> transform)
    {
        using var semaphore = new SemaphoreSlim(limit);
        var tasks = items.Select(async item =>
        {
            await semaphore.WaitAsync();
            try { return await transform(item); }
            finally { semaphore.Release(); }
        });
        return (await Task.WhenAll(tasks)).Where(x => x != null).Cast<TOut>().ToArray();
    }
}
