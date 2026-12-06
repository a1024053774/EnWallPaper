using EnWallPaper.Core;
using SkiaSharp;

static Artwork Sample(string id, SourceID source, string title, string artist, string date, string summary, string credit, string imageUrl) =>
    new() { Id = id, Source = source, Title = title, Artist = artist, Date = date, Summary = summary, Credit = credit, ImageUrl = new Uri(imageUrl) };

var monet = Sample("s1", SourceID.Masterpieces, "Impression, Sunrise", "Claude Monet", "1872",
    "The port of Le Havre in morning mist; the critic who mocked its title gave Impressionism its name.",
    "Musée Marmottan Monet, Paris", "https://commons.wikimedia.org/wiki/Special:FilePath/Monet%20-%20Impression%2C%20Sunrise.jpg?width=2560");
var cranach = Sample("s2", SourceID.Met, "The Judgment of Paris", "Lucas Cranach the Elder", "ca. 1528",
    "Oil on beech · 101.9 × 71.1 cm", "The Metropolitan Museum of Art, New York", "https://images.metmuseum.org/CRDImages/ep/original/DP280358.jpg");
var starry = Sample("s3", SourceID.Masterpieces, "The Starry Night", "Vincent van Gogh", "1889",
    "Painted from the window of his room at Saint-Rémy, just before sunrise, with a village added from memory.",
    "Museum of Modern Art, New York", "https://commons.wikimedia.org/wiki/Special:FilePath/VanGogh-starry_night_ballance1.jpg?width=2560");
var wave = Sample("s4", SourceID.Masterpieces, "The Great Wave off Kanagawa", "Katsushika Hokusai", "c. 1831",
    "Woodblock print, from Thirty-six Views of Mount Fuji.", "Public domain", "https://commons.wikimedia.org/wiki/Special:FilePath/Tsunami_by_hokusai_19th_century.jpg?width=2560");

static async Task<SKBitmap> BitmapForAsync(Artwork art) => await ImageStore.BitmapAsync(art);

static Caption CaptionFor(Artwork a)
{
    var zh = a.TitleZh != null;
    return new Caption(zh ? a.ArtistZh ?? a.Artist : a.Artist, zh ? a.TitleZh! : a.Title, a.Date, a.Summary, a.Credit);
}

static async Task<(Artwork Art, SKBitmap Bitmap)> PickAsync(string? id)
{
    var all = Masterpieces.Load();
    var art = id == null ? all[Random.Shared.Next(all.Count)] : all.FirstOrDefault(a => a.Id.Contains(id, StringComparison.OrdinalIgnoreCase) || a.Title.Contains(id, StringComparison.OrdinalIgnoreCase))
        ?? throw new Exception($"No masterpiece matches {id}");
    Console.WriteLine($"{art.Id} — {art.Title} / {art.Artist}");
    return (art, await ImageStore.BitmapAsync(art));
}

static string Save(SKBitmap bitmap, string directory, string name)
{
    Directory.CreateDirectory(directory);
    var path = Path.Combine(directory, name);
    using var image = SKImage.FromBitmap(bitmap);
    using var data = image.Encode(SKEncodedImageFormat.Jpeg, 92);
    using var stream = File.Create(path);
    data.SaveTo(stream);
    return path;
}

static void CompareSheets(string windowsDir, string referenceDir, string outFile, string prefix, IEnumerable<string> names)
{
    const int w = 756, h = 491, pad = 18, label = 24;
    var rows = names.Count();
    using var sheet = new SKBitmap(w * 2 + pad * 3, (h + label + pad) * rows + pad, SKColorType.Rgba8888, SKAlphaType.Premul);
    using var canvas = new SKCanvas(sheet);
    canvas.Clear(new SKColor(28, 28, 28));
    using var font = new SKFont { Size = 15 };
    using var textPaint = new SKPaint { Color = SKColors.White, IsAntialias = true };
    var y = pad;
    foreach (var name in names)
    {
        var refPath = Path.Combine(referenceDir, $"{prefix}-{name.ToLowerInvariant()}.jpg");
        var winPath = Path.Combine(windowsDir, $"{prefix}-{name}.jpg");
        using var reference = File.Exists(refPath) ? SKBitmap.Decode(refPath) : null;
        using var windows = File.Exists(winPath) ? SKBitmap.Decode(winPath) : null;
        if (reference != null) canvas.DrawBitmap(reference, new SKRect(pad, y + label, pad + w, y + label + h), new SKSamplingOptions(SKCubicResampler.Mitchell));
        if (windows != null) canvas.DrawBitmap(windows, new SKRect(pad * 2 + w, y + label, pad * 2 + w * 2, y + label + h), new SKSamplingOptions(SKCubicResampler.Mitchell));
        canvas.DrawText($"{name}: macOS reference | Windows", pad, y + 17, font, textPaint);
        y += h + label + pad;
    }
    Directory.CreateDirectory(Path.GetDirectoryName(outFile)!);
    using var image = SKImage.FromBitmap(sheet);
    using var data = image.Encode(SKEncodedImageFormat.Jpeg, 90);
    using var stream = File.Create(outFile);
    data.SaveTo(stream);
}

var command = args.Length > 0 ? args[0] : "once";
var outDir = args.Length > 1 ? args[1] : Path.Combine(Environment.CurrentDirectory, "artifacts");
var canvas = new CanvasSpec(new SizeD(1512, 982), 1, 33, 70);

switch (command)
{
    case "once":
    {
        var pick = args.Length > 2 ? args[2] : null;
        var (art, bitmap) = await PickAsync(pick);
        var rendered = Composer.Render(bitmap, canvas, new ApplyOptions { Fit = FitMode.Matte, Style = GalleryStyle.Floater, Lighting = Lighting.Wash, Position = CaptionPosition.BottomRight }, CaptionFor(art));
        var path = Save(rendered, outDir, "once.jpg");
        Console.WriteLine(path);
        break;
    }
    case "walls":
    {
        var byStyle = new Dictionary<GalleryStyle, Artwork>
        {
            [GalleryStyle.Floater] = monet, [GalleryStyle.WhiteCube] = wave, [GalleryStyle.Salon] = cranach,
            [GalleryStyle.Darkroom] = monet, [GalleryStyle.Concrete] = wave, [GalleryStyle.Washi] = wave,
            [GalleryStyle.Brick] = starry, [GalleryStyle.Slats] = cranach, [GalleryStyle.Midnight] = starry,
            [GalleryStyle.Gallery] = wave, [GalleryStyle.Linen] = cranach, [GalleryStyle.Sage] = monet,
            [GalleryStyle.Stone] = starry, [GalleryStyle.Slate] = cranach, [GalleryStyle.Oxblood] = cranach,
            [GalleryStyle.Forest] = monet, [GalleryStyle.Dove] = cranach, [GalleryStyle.Oak] = wave,
            [GalleryStyle.Brinjal] = starry, [GalleryStyle.Rijks] = cranach, [GalleryStyle.Walnut] = cranach,
        };
        foreach (var tone in Enum.GetValues<WallTone>())
        foreach (var style in GalleryStyles.Styles(tone))
        {
            var art = byStyle[style];
            using var bitmap = await BitmapForAsync(art);
            var rendered = Composer.Render(bitmap, canvas, new ApplyOptions { Fit = FitMode.Matte, Style = style, Lighting = Lighting.Auto, Position = CaptionPosition.BottomRight, Scale = 0.8 }, CaptionFor(art));
            Console.WriteLine(Save(rendered, outDir, $"wall-{style}.jpg"));
        }
        break;
    }
    case "lights":
    {
        using var bitmap = await BitmapForAsync(starry);
        var art = starry;
        foreach (var light in Enum.GetValues<Lighting>().Where(l => l != Lighting.Auto))
        {
            var rendered = Composer.Render(bitmap, canvas, new ApplyOptions { Fit = FitMode.Matte, Style = GalleryStyle.Slate, Lighting = light, Position = CaptionPosition.BottomRight, Scale = 0.8 }, CaptionFor(art));
            Console.WriteLine(Save(rendered, outDir, $"light-{light}.jpg"));
        }
        break;
    }
    case "compare":
    {
        var refs = new[]
        {
            Path.Combine(Environment.CurrentDirectory, "Resources", "Previews"),
            Path.Combine(Environment.CurrentDirectory, "..", "Resources", "Previews"),
            Path.Combine(Environment.CurrentDirectory, "..", "..", "Resources", "Previews"),
        }.FirstOrDefault(Directory.Exists) ?? Path.Combine(Environment.CurrentDirectory, "Resources", "Previews");
        CompareSheets(outDir, refs, Path.Combine(outDir, "compare-walls.jpg"), "wall", Enum.GetNames<GalleryStyle>());
        CompareSheets(outDir, refs, Path.Combine(outDir, "compare-lights.jpg"), "light", Enum.GetNames<Lighting>().Where(n => n != "Auto"));
        Console.WriteLine(Path.Combine(outDir, "compare-walls.jpg"));
        Console.WriteLine(Path.Combine(outDir, "compare-lights.jpg"));
        break;
    }
    case "countries":
    {
        var missing = Masterpieces.Load().Where(a => a.Artist != null && Countries.Of(a).Length == 0)
            .GroupBy(a => a.Artist!).Select(g => g.Key).OrderBy(x => x).ToArray();
        Console.WriteLine($"painters missing country: {missing.Length}");
        foreach (var artist in missing.Take(200)) Console.WriteLine(artist);
        return missing.Length == 0 ? 0 : 1;
    }
    case "archive":
    {
        var market = args.Length > 1 ? args[1] : "en-US";
        var month = args.Length > 2 ? args[2] : "2024-05";
        var list = await SourceCatalog.LoadAsync(SourceID.Bing, new SourceOptions { BingMarket = market, BingMonth = month });
        Console.WriteLine($"Bing {market} {month}: {list.Count}; first {(list.FirstOrDefault()?.Date)} {(list.FirstOrDefault()?.Title)}");
        return list.Count == 0 ? 1 : 0;
    }
    case "sources":
    {
        foreach (var source in Enum.GetValues<SourceID>().Where(s => s != SourceID.Local))
        {
            try
            {
                var list = await SourceCatalog.LoadAsync(source, new SourceOptions());
                Console.WriteLine($"{source}: {list.Count}");
            }
            catch (Exception ex) { Console.WriteLine($"{source}: ERROR {ex.Message}"); }
        }
        break;
    }
    default:
        Console.Error.WriteLine("usage: EnWallPaper.Check [once|walls|lights|compare|countries|sources|archive] [outDir] [artwork id/title]");
        return 2;
}
return 0;
