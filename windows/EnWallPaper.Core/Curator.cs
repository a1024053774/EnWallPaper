using System.Text.RegularExpressions;

namespace EnWallPaper.Core;

/// Picks the wall and light a curator would choose for a work: by painter first, then movement, then era, then source.
public static class Curator
{
    public sealed record Pick(GalleryStyle Style, Lighting Lighting, string Basis);

    private static readonly (string[] Keys, GalleryStyle Style, Lighting Light)[] Painters =
    [
        (["gogh"], GalleryStyle.Midnight, Lighting.Spot),
        (["klimt", "mucha", "whistler", "munch", "redon", "moreau", "böcklin", "bocklin", "kuindzhi", "aivazovsky"], GalleryStyle.Midnight, Lighting.Spot),
        (["monet", "renoir", "pissarro", "sisley", "morisot", "cassatt", "caillebotte", "sorolla", "zorn"], GalleryStyle.Floater, Lighting.Wash),
        (["degas", "manet", "sargent", "chase", "larsson", "hammershøi", "hammershoi"], GalleryStyle.Floater, Lighting.Wash),
        (["hokusai", "hiroshige", "utamaro", "kuniyoshi", "hasui", "jakuchu", "kōrin", "korin", "yoshida"], GalleryStyle.Washi, Lighting.Wash),
        (["qi baishi", "xu beihong", "zhang daqian", "齐白石", "徐悲鸿", "张大千"], GalleryStyle.Washi, Lighting.Wash),
        (["rembrandt", "vermeer", "caravaggio", "velázquez", "velazquez", "rubens", "hals", "titian", "raphael",
          "leonardo", "botticelli", "dürer", "durer", "cranach", "holbein", "van eyck", "bruegel", "bosch", "el greco",
          "goya", "tintoretto", "veronese", "van dyck", "gentileschi", "poussin", "giotto", "angelico", "piero"], GalleryStyle.Salon, Lighting.PictureLight),
        (["turner", "constable", "friedrich", "lorrain", "corot", "church", "bierstadt", "cole", "shishkin", "levitan"], GalleryStyle.Salon, Lighting.Spot),
        (["watteau", "boucher", "fragonard", "gainsborough", "reynolds", "vigée", "vigee", "canaletto", "tiepolo",
          "david", "ingres", "delacroix", "géricault", "gericault", "repin", "kramskoi"], GalleryStyle.Salon, Lighting.PictureLight),
        (["gauguin", "rousseau", "matisse", "derain", "chagall", "modigliani"], GalleryStyle.Slats, Lighting.PictureLight),
        (["cézanne", "cezanne", "seurat", "signac", "toulouse"], GalleryStyle.Floater, Lighting.Wash),
        (["mondrian", "kandinsky", "malevich", "klee", "miró", "miro", "rothko", "af klint", "léger", "leger", "marc"], GalleryStyle.WhiteCube, Lighting.Wash),
        (["picasso", "braque", "dalí", "dali", "magritte", "de chirico", "lempicka", "o'keeffe", "o’keeffe"], GalleryStyle.WhiteCube, Lighting.Spot),
        (["hopper", "wood", "sheeler", "wyeth", "homer"], GalleryStyle.Brick, Lighting.Spot),
        (["schiele", "rossetti", "millais", "waterhouse"], GalleryStyle.Darkroom, Lighting.Spot),
    ];

    private static readonly (string[] Keys, GalleryStyle Style, Lighting Light)[] Movements =
    [
        (["ukiyo", "japan", "nihonga", "shin-hanga", "chinese", "ink"], GalleryStyle.Washi, Lighting.Wash),
        (["renaissance", "baroque", "gothic", "mannerism", "golden age", "rococo", "caravagg", "flemish"], GalleryStyle.Salon, Lighting.PictureLight),
        (["romantic", "hudson", "academic", "neoclassic", "pre-raphael"], GalleryStyle.Salon, Lighting.Spot),
        (["impression", "realism", "barbizon", "naturalism", "luminism"], GalleryStyle.Floater, Lighting.Wash),
        (["post-impression", "pointill", "fauv", "nabis", "primitiv"], GalleryStyle.Slats, Lighting.PictureLight),
        (["symbolism", "art nouveau", "secession", "tonalism"], GalleryStyle.Midnight, Lighting.Spot),
        (["abstract", "cubis", "de stijl", "suprematism", "bauhaus", "constructiv", "minimal", "geometric"], GalleryStyle.WhiteCube, Lighting.Wash),
        (["expressionism", "surreal", "dada", "metaphysical"], GalleryStyle.WhiteCube, Lighting.Spot),
        (["american scene", "regionalism", "precisionism", "pop", "street", "urban"], GalleryStyle.Brick, Lighting.Spot),
        (["contemporary", "digital"], GalleryStyle.Concrete, Lighting.Skylight),
    ];

    public static Pick Recommend(Artwork a)
    {
        var artist = (a.Artist ?? "").ToLowerInvariant();
        if (artist.Length != 0)
        {
            foreach (var (keys, style, light) in Painters)
                if (keys.Any(artist.Contains))
                    return new Pick(style, light, a.Artist!);
        }
        var movement = a.Movement?.ToLowerInvariant();
        if (movement != null)
        {
            foreach (var (keys, style, light) in Movements)
                if (keys.Any(movement.Contains))
                    return new Pick(style, light, a.Movement!);
        }
        if (a.Source is SourceID.Bing or SourceID.Wikimedia)
            return new Pick(GalleryStyle.Darkroom, Lighting.Spot, "photo");

        if (a.Year is { } y)
        {
            var basis = Era.Label(y);
            return y switch
            {
                < 1800 => new Pick(GalleryStyle.Salon, Lighting.PictureLight, basis),
                < 1870 => new Pick(GalleryStyle.Salon, Lighting.Spot, basis),
                < 1910 => new Pick(GalleryStyle.Floater, Lighting.Wash, basis),
                < 1960 => new Pick(GalleryStyle.WhiteCube, Lighting.Wash, basis),
                _ => new Pick(GalleryStyle.Concrete, Lighting.Skylight, basis),
            };
        }
        return new Pick(GalleryStyle.Floater, Lighting.Wash, "default");
    }

    internal sealed record Hanging(GalleryStyle Style, Lighting Lighting, string? Mural, double Opacity, LocalSection.Scene? Section = null);

    // Keep the catalogue editions in sync with WallCore/Themes.swift.
    internal static Hanging? Edition(Artwork art, WallTone tone)
    {
        var day = tone == WallTone.Light;
        if (LocalSection.For(art) is { } section)
        {
            var scene = day ? section.Day : section.Night;
            return new Hanging(scene.Style, scene.Light, null, scene.Opacity, scene);
        }
        if (SwiftAlbum.For(art) is { } album)
        {
            var coast = album.Id == "1989tv";
            return new Hanging(day ? album.Day : album.Night, day ? album.DayLight : album.NightLight,
                "ts-" + album.Id + (coast && !day ? "-night" : ""), coast ? 0.88 : day ? 0.62 : 0.48);
        }
        if (art.Source != SourceID.Masterpieces) return null;
        return art.Id switch
        {
            "wd:Q1189907" => new Hanging(day ? GalleryStyle.Sage : GalleryStyle.Forest, day ? Lighting.Vault : Lighting.Cove, "lilies", day ? 0.69 : 0.50),
            "wd:Q3231771" => new Hanging(day ? GalleryStyle.Linen : GalleryStyle.Walnut, day ? Lighting.SideWindow : Lighting.PictureLight, "poppies", day ? 0.68 : 0.40),
            "wd:Q1025704" => new Hanging(day ? GalleryStyle.Floater : GalleryStyle.Midnight, day ? Lighting.PictureLight : Lighting.Candle, "cafe", day ? 0.54 : 0.77),
            "wd:Q45585" => new Hanging(day ? GalleryStyle.Floater : GalleryStyle.Midnight, Lighting.Spot, "starry", day ? 0.13 : 0.38),
            "wd:Q252485" => new Hanging(day ? GalleryStyle.Washi : GalleryStyle.Darkroom, day ? Lighting.SideWindow : Lighting.Vault, "wave", day ? 0.72 : 0.19),
            "wd:Q328523" => new Hanging(day ? GalleryStyle.Sage : GalleryStyle.Slate, day ? Lighting.Hybrid : Lighting.PictureLight, "sunrise", day ? 0.66 : 0.38),
            "wd:Q185372" => new Hanging(day ? GalleryStyle.Dove : GalleryStyle.Forest, day ? Lighting.SideWindow : Lighting.DarkSpot, "pearl", day ? 0.18 : 0.74),
            "wd:Q1432536" => new Hanging(day ? GalleryStyle.WhiteCube : GalleryStyle.Forest, day ? Lighting.Vault : Lighting.Cove, "almond", day ? 0.68 : 0.24),
            "wd:Q311243" => new Hanging(day ? GalleryStyle.Stone : GalleryStyle.Rijks, day ? Lighting.Cove : Lighting.Skylight, "fog", day ? 0.69 : 0.33),
            "wd:Q698487" => new Hanging(day ? GalleryStyle.Linen : GalleryStyle.Walnut, day ? Lighting.PictureLight : Lighting.Candle, "kiss", day ? 0.23 : 0.66),
            _ => null,
        };
    }

    /// Prefer the work's own edition, then adapt the general recommendation to the wall tone.
    public static Pick Recommend(Artwork a, WallTone tone)
    {
        if (Edition(a, tone) is { } scene) return new Pick(scene.Style, scene.Lighting, a.Title);
        var p = Recommend(a);
        return p with { Style = p.Style.AdaptedTo(tone) };
    }
}

/// Centuries for browsing; years come from free-text museum dates.
public static class Era
{
    private static readonly Regex FourDigits = new(@"\d{4}", RegexOptions.Compiled);
    private static readonly Regex Century = new(@"(\d{1,2})(st|nd|rd|th) century", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex ChineseCentury = new(@"(\d{1,2})\s*世纪", RegexOptions.Compiled);

    /// First year in a date string: "ca. 1528" → 1528, "1882–83" → 1882, "16th century" → 1550.
    public static int? YearFrom(string? text)
    {
        if (text == null) return null;
        var m = FourDigits.Match(text);
        if (m.Success && int.TryParse(m.Value, out var y) && y > 1000 && y < 2100) return y;
        m = Century.Match(text);
        if (m.Success && int.TryParse(m.Groups[1].Value, out var c)) return (c - 1) * 100 + 50;
        m = ChineseCentury.Match(text);
        if (m.Success && int.TryParse(m.Groups[1].Value, out c)) return (c - 1) * 100 + 50;
        return null;
    }

    /// The century bucket a year belongs to, as its first year: 1889 → 1800. Everything before 1400 is one bucket.
    public static int Bucket(int year) => year < 1400 ? 1300 : (year - 1) / 100 * 100;
    public static string Label(int year) => $"{Bucket(year) / 100 + 1}th c.";
}

public static class Genre
{
    public const string Landscape = "landscape";
    public const string Cityscape = "cityscape";
    public const string Seascape = "seascape";
    public const string GenreScene = "genre";
    public const string Portrait = "portrait";
    public const string StillLife = "stillLife";
    public const string Interior = "interior";
    public const string Animal = "animal";
    public const string Story = "story";
    public const string Other = "other";

    public static string Normalize(string? raw)
    {
        var g = raw?.ToLowerInvariant();
        if (g == null) return Other;
        (string Key, string Value)[] rules =
        [
            ("urban", Cityscape), ("city", Cityscape), ("industrial", Cityscape),
            ("sea", Seascape), ("marine", Seascape), ("coast", Seascape),
            ("landscape", Landscape), ("genre", GenreScene), ("portrait", Portrait),
            ("still life", StillLife), ("interior", Interior), ("animal", Animal),
            ("religio", Story), ("myth", Story), ("allegor", Story), ("history", Story),
            ("symbol", Story), ("fantasy", Story),
        ];
        return rules.FirstOrDefault(r => g.Contains(r.Key)).Value ?? Other;
    }
}

public static class MovementNames
{
    public static string? Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return string.Join(' ', raw.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(w => char.ToUpperInvariant(w[0]) + w[1..]));
    }
}
