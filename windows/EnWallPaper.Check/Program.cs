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

static void WriteIco(SKBitmap source, string path, int[] sizes, bool tray, bool darkGlyph = false)
{
    using var output = new BinaryWriter(File.Create(path));
    output.Write((short)0); output.Write((short)1); output.Write((short)sizes.Length);
    var offset = 6 + sizes.Length * 16;
    var images = new List<byte[]>();
    foreach (var size in sizes)
    {
        using var bitmap = new SKBitmap(size, size, SKColorType.Rgba8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            if (tray)
            {
                var color = darkGlyph ? new SKColor(20, 20, 20) : SKColors.White;
                using var paint = new SKPaint { Color = color, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = Math.Max(1.5f, size / 13f) };
                var m = size * .18f;
                canvas.DrawRect(m, m * 1.25f, size - m * 2, size - m * 2.5f, paint);
                using var fill = new SKPaint { Color = color, IsAntialias = true, Style = SKPaintStyle.Fill };
                using var mountain = new SKPath();
                mountain.MoveTo(m + paint.StrokeWidth, size - m * 2.2f);
                mountain.LineTo(size * .42f, size * .52f);
                mountain.LineTo(size * .56f, size * .68f);
                mountain.LineTo(size * .68f, size * .55f);
                mountain.LineTo(size - m - paint.StrokeWidth, size - m * 2.2f);
                mountain.Close();
                canvas.DrawPath(mountain, fill);
                canvas.DrawCircle(size * .38f, size * .38f, size * .045f, fill);
            }
            else
            {
                canvas.DrawBitmap(source, new SKRect(0, 0, size, size), new SKSamplingOptions(SKCubicResampler.Mitchell));
            }
        }
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        var bytes = data.ToArray();
        images.Add(bytes);
        output.Write((byte)(size >= 256 ? 0 : size)); output.Write((byte)(size >= 256 ? 0 : size));
        output.Write((byte)0); output.Write((byte)0);
        output.Write((short)1); output.Write((short)32);
        output.Write(bytes.Length); output.Write(offset);
        offset += bytes.Length;
    }
    foreach (var bytes in images) output.Write(bytes);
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

static string LowerCamel(string name) => char.ToLowerInvariant(name[0]) + name[1..];

static void CompareSheet(string windowsDir, string referenceDir, string outFile, IEnumerable<string> fileNames)
{
    const int pad = 18, label = 24;
    var rows = new List<(string Name, SKBitmap? Reference, SKBitmap? Windows, int CellW, int CellH)>();
    foreach (var name in fileNames)
    {
        var referencePath = Path.Combine(referenceDir, name + ".jpg");
        var windowsPath = Path.Combine(windowsDir, name + ".jpg");
        var reference = File.Exists(referencePath) ? SKBitmap.Decode(referencePath) : null;
        if (!File.Exists(windowsPath) && name.StartsWith("light-")) windowsPath = Path.Combine(windowsDir, "lamp-" + name[6..] + "-starry.jpg");
        var windows = File.Exists(windowsPath) ? SKBitmap.Decode(windowsPath) : null;
        var source = reference ?? windows;
        if (source == null) continue;
        rows.Add((name, reference, windows, source.Width / 2, source.Height / 2));
    }
    if (rows.Count == 0) rows.Add(("no macOS wall reference; wall comparison skipped", null, null, 420, 40));
    var width = rows.Max(r => r.CellW) * 2 + pad * 3;
    var height = rows.Sum(r => r.CellH + label + pad) + pad;
    using var sheet = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
    using var canvas = new SKCanvas(sheet);
    canvas.Clear(new SKColor(28, 28, 28));
    using var font = new SKFont { Size = 15 };
    using var textPaint = new SKPaint { Color = SKColors.White, IsAntialias = true };
    var y = pad;
    foreach (var row in rows)
    {
        if (row.Reference != null) canvas.DrawBitmap(row.Reference, new SKRect(pad, y + label, pad + row.CellW, y + label + row.CellH), new SKSamplingOptions(SKCubicResampler.Mitchell));
        if (row.Windows != null) canvas.DrawBitmap(row.Windows, new SKRect(pad * 2 + row.CellW, y + label, pad * 2 + row.CellW * 2, y + label + row.CellH), new SKSamplingOptions(SKCubicResampler.Mitchell));
        canvas.DrawText($"{row.Name}: macOS reference | Windows", pad, y + 17, font, textPaint);
        y += row.CellH + label + pad;
        row.Reference?.Dispose(); row.Windows?.Dispose();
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
        var names = new Dictionary<Artwork, string> { [monet] = "monet", [cranach] = "cranach", [starry] = "starry", [wave] = "wave" };
        foreach (var tone in Enum.GetValues<WallTone>())
        foreach (var style in GalleryStyles.Styles(tone))
        {
            var art = byStyle[style];
            using var bitmap = await BitmapForAsync(art);
            var rendered = Composer.Render(bitmap, canvas, new ApplyOptions { Fit = FitMode.Matte, Style = style, Lighting = Lighting.Auto, Position = CaptionPosition.BottomRight, Scale = 1 }, CaptionFor(art));
            Console.WriteLine(Save(rendered, outDir, $"{tone.ToString().ToLowerInvariant()}-{LowerCamel(style.ToString())}-{names[art]}.jpg"));
        }
        break;
    }
    case "lights":
    {
        using var bitmap = await BitmapForAsync(starry);
        var art = starry;
        foreach (var light in Enum.GetValues<Lighting>().Where(l => l != Lighting.Auto))
        {
            var rendered = Composer.Render(bitmap, canvas, new ApplyOptions { Fit = FitMode.Matte, Style = GalleryStyle.Slate, Lighting = light, Position = CaptionPosition.BottomRight, Scale = 1 }, CaptionFor(art));
            Console.WriteLine(Save(rendered, outDir, $"lamp-{LowerCamel(light.ToString())}-starry.jpg"));
        }
        break;
    }
    case "compare":
    {
        var refs = args.Length > 2 ? args[2] : Path.Combine(Environment.CurrentDirectory, "Resources", "Previews");
        var referenceFiles = Directory.Exists(refs) ? Directory.GetFiles(refs, "*.jpg").Select(Path.GetFileNameWithoutExtension).Where(n => n != "_sheet").Cast<string>().OrderBy(n => n).ToArray() : [];
        var hasMacReferences = referenceFiles.Any(n => n.StartsWith("light-") && n.Count(c => c == '-') >= 2);
        CompareSheet(outDir, refs, Path.Combine(outDir, "compare-walls.jpg"), hasMacReferences ? referenceFiles.Where(n => n.StartsWith("light-") || n.StartsWith("dark-")) : Enumerable.Empty<string>());
        var lampNames = referenceFiles.Any(n => n.StartsWith("lamp-")) ? referenceFiles.Where(n => n.StartsWith("lamp-")) : referenceFiles.Where(n => n.StartsWith("light-"));
        CompareSheet(outDir, refs, Path.Combine(outDir, "compare-lights.jpg"), lampNames);
        CompareSheet(outDir, refs, Path.Combine(outDir, "compare-extra.jpg"), referenceFiles.Where(n => !n.StartsWith("light-") && !n.StartsWith("dark-") && !n.StartsWith("lamp-")));
        Console.WriteLine(Path.Combine(outDir, "compare-walls.jpg"));
        Console.WriteLine(Path.Combine(outDir, "compare-lights.jpg"));
        Console.WriteLine(Path.Combine(outDir, "compare-extra.jpg"));
        break;
    }
    case "extras":
    {
        async Task RenderExtra(string name, Artwork art, CanvasSpec spec, GalleryStyle style, CaptionPosition pos, double scale)
        {
            using var bitmap = await BitmapForAsync(art);
            var rendered = Composer.Render(bitmap, spec, new ApplyOptions { Fit = FitMode.Matte, Style = style, Lighting = Lighting.Auto, Position = pos, Scale = scale }, CaptionFor(art));
            Console.WriteLine(Save(rendered, outDir, name + ".jpg"));
        }
        await RenderExtra("scale-60-cranach", cranach, canvas, GalleryStyle.Linen, CaptionPosition.BottomRight, .6);
        await RenderExtra("scale-125-cranach", cranach, canvas, GalleryStyle.Linen, CaptionPosition.BottomRight, 1.25);
        await RenderExtra("portrait-screen", monet, new CanvasSpec(new SizeD(1080, 1920), 1, 33, 70), GalleryStyle.WhiteCube, CaptionPosition.BottomRight, 1);
        await RenderExtra("ultrawide", cranach, new CanvasSpec(new SizeD(3440, 1440), 1, 33, 70), GalleryStyle.Salon, CaptionPosition.TopLeft, 1);
        await RenderExtra("below-label", cranach, canvas, GalleryStyle.Darkroom, CaptionPosition.BottomCenter, 1);
        break;
    }
    case "icon":
    {
        var sourcePath = args.Length > 2 ? args[2] : Path.Combine(Environment.CurrentDirectory, "Resources", "AppIcon-1024.png");
        using var source = SKBitmap.Decode(sourcePath) ?? throw new Exception("missing app icon");
        WriteIco(source, Path.Combine(outDir, "app.ico"), [16, 24, 32, 48, 64, 128, 256], tray: false);
        WriteIco(source, Path.Combine(outDir, "tray-light.ico"), [16, 20, 24, 32, 40, 48], tray: true, darkGlyph: true);
        WriteIco(source, Path.Combine(outDir, "tray-dark.ico"), [16, 20, 24, 32, 40, 48], tray: true, darkGlyph: false);
        Console.WriteLine(Path.Combine(outDir, "app.ico"));
        break;
    }
    case "measure":
    {
        foreach (var file in args.Skip(2))
        {
            using var bitmap = SKBitmap.Decode(file);
            long r = 0, g = 0, b = 0, n = 0;
            for (var y = 180; y < Math.Min(700, bitmap.Height); y++)
            for (var x = 410; x < Math.Min(1110, bitmap.Width); x++)
            {
                var p = bitmap.GetPixel(x, y); r += p.Red; g += p.Green; b += p.Blue; n++;
            }
            Console.WriteLine($"{Path.GetFileName(file)} {(double)r / n:F1},{(double)g / n:F1},{(double)b / n:F1}");
        }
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
