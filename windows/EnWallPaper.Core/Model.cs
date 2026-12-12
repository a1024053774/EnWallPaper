using System.Text.Json.Serialization;

namespace EnWallPaper.Core;

/// One picture that can become a wallpaper, from any source.
public sealed record Artwork
{
    public required string Id { get; init; }              // "<source>:<native id>", stable across launches
    public required SourceID Source { get; init; }
    public required string Title { get; init; }
    public string? Artist { get; init; }
    public string? Date { get; init; }
    public string? Summary { get; init; }
    public string? Credit { get; init; }
    public required Uri ImageUrl { get; init; }
    public Uri? ThumbUrl { get; init; }
    public Uri? PageUrl { get; init; }
    public string Language { get; init; } = "en";
    public string? Genre { get; init; }
    public string? Movement { get; init; }
    public string? TitleZh { get; init; }
    public string? ArtistZh { get; init; }

    public int? Year => Era.YearFrom(Date);
}

[JsonConverter(typeof(JsonStringEnumConverter<SourceGroup>))]
public enum SourceGroup { Art, Photo, Local }

[JsonConverter(typeof(JsonStringEnumConverter<SourceID>))]
public enum SourceID
{
    Masterpieces, Met, Chicago, Cleveland, Rijks,
    NatGeo, Bing, Wikimedia,
    Local
}


public static class MonitorMatcher
{

    public static (double Top, double Bottom) WorkAreaInsets(RectD frame, RectD work, double scale)
    {
        var top = Math.Max(28, (work.MinY - frame.MinY) / scale);
        var bottom = Math.Max(24, (frame.MaxY - work.MaxY) / scale);
        return (top, bottom);
    }

    public static double ScaleFor(RectD wallpaperRect, IReadOnlyList<(RectD Frame, double Scale)> monitors)
    {
        var bestScale = 1.0;
        var bestArea = 0.0;
        foreach (var monitor in monitors)
        {
            var width = Math.Max(0, Math.Min(wallpaperRect.MaxX, monitor.Frame.MaxX) - Math.Max(wallpaperRect.MinX, monitor.Frame.MinX));
            var height = Math.Max(0, Math.Min(wallpaperRect.MaxY, monitor.Frame.MaxY) - Math.Max(wallpaperRect.MinY, monitor.Frame.MinY));
            var area = width * height;
            if (area > bestArea) { bestArea = area; bestScale = monitor.Scale; }
        }
        return bestScale;
    }
}

public static class SourceIds
{
    public static readonly IReadOnlyList<SourceID> All = Enum.GetValues<SourceID>();

    public static SourceGroup Group(this SourceID id) => id switch
    {
        SourceID.Masterpieces or SourceID.Met or SourceID.Chicago or SourceID.Cleveland or SourceID.Rijks => SourceGroup.Art,
        SourceID.NatGeo or SourceID.Bing or SourceID.Wikimedia => SourceGroup.Photo,
        _ => SourceGroup.Local,
    };

    /// Sources that publish one picture per day; their list is "recent days", newest first.
    public static bool IsDaily(this SourceID id) => id is SourceID.Bing or SourceID.Wikimedia or SourceID.NatGeo;
}

/// Bing markets that publish their own daily image.
public sealed record BingMarket(string Id, string Zh, string En)
{
    public static readonly IReadOnlyList<BingMarket> All =
    [
        new("zh-CN", "中国", "China"),
        new("en-US", "美国", "United States"),
        new("en-GB", "英国", "United Kingdom"),
        new("en-CA", "加拿大（英）", "Canada (English)"),
        new("fr-CA", "加拿大（法）", "Canada (French)"),
        new("en-IN", "印度", "India"),
        new("ja-JP", "日本", "Japan"),
        new("de-DE", "德国", "Germany"),
        new("fr-FR", "法国", "France"),
        new("es-ES", "西班牙", "Spain"),
        new("it-IT", "意大利", "Italy"),
        new("pt-BR", "巴西", "Brazil"),
    ];

    /// File key in the Bing archive ("zh-CN" → "CN-zh").
    public string ArchiveKey
    {
        get
        {
            var p = Id.Split('-');
            return $"{p[1]}-{p[0]}";
        }
    }

    public (int Year, int Month) ArchiveStart => Id == "en-US" ? (2010, 1) : (2024, 4);

    /// Archived months, newest first, as "2026-11".
    public IReadOnlyList<string> ArchiveMonths()
    {
        var now = DateTime.Now;
        int y = now.Year, m = now.Month;
        var (sy, sm) = ArchiveStart;
        var outMonths = new List<string>();
        while ((y, m).CompareTo((sy, sm)) >= 0)
        {
            outMonths.Add($"{y:0000}-{m:00}");
            (y, m) = m == 1 ? (y - 1, 12) : (y, m - 1);
        }
        return outMonths;
    }

    public string Language => Id switch
    {
        "zh-CN" => "zh-Hans",
        "en-ROW" => "en",
        _ => Id[..2],
    };
}

[JsonConverter(typeof(JsonStringEnumConverter<CaptionPosition>))]
public enum CaptionPosition { Off, TopLeft, TopRight, BottomLeft, BottomRight, BottomCenter }

[JsonConverter(typeof(JsonStringEnumConverter<FitMode>))]
public enum FitMode { Fill, Matte }

/// macOS exposes offline translation targets. Windows currently displays original text except catalogue-provided Chinese.
[JsonConverter(typeof(JsonStringEnumConverter<CaptionLanguage>))]
public enum CaptionLanguage { Original, [JsonStringEnumMemberName("zh-Hans")] ZhHans, En, Ja, Fr, De }

/// Text shown on the wall label, already in the chosen language.
public sealed record Caption(string? Artist, string Title, string? Date, string? Summary, string? Credit)
{
    public Caption(Artwork a) : this(a.Artist, a.Title, a.Date, a.Summary, a.Credit) { }
}

/// Screen geometry in points plus its pixel scale; insets keep the label clear of system UI.
public sealed record CanvasSpec(SizeD Size, double Scale, double TopInset = 32, double BottomInset = 80);

public sealed record ApplyOptions
{
    internal WallFinish Finish { get; init; }
    internal Curator.Hanging? Hanging { get; init; }
    public FitMode Fit { get; init; } = FitMode.Fill;
    public GalleryStyle Style { get; init; } = GalleryStyle.Floater;
    public Lighting Lighting { get; init; } = Lighting.Auto;
    /// Size of the work on the wall relative to the style's own hanging (1 = as the style hangs it).
    public double Scale { get; init; } = 1;
    public CaptionPosition Position { get; init; } = CaptionPosition.BottomRight;
    public CaptionLanguage Language { get; init; } = CaptionLanguage.Original;
}

public sealed record HistoryEntry(Artwork Art, DateTimeOffset AppliedAt)
{
    public string Id => $"{Art.Id}@{AppliedAt.ToUnixTimeSeconds()}";
}
