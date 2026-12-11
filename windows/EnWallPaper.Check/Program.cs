using System.Net;
using System.Net.Sockets;
using System.Text;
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



static string SyntheticLargeJpeg(string directory, int width = 6000, int height = 4000)
{
    Directory.CreateDirectory(directory);
    var path = Path.Combine(directory, $"synthetic-{width}x{height}.jpg");
    if (File.Exists(path)) return path;
    using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
    using var canvas = new SKCanvas(bitmap);
    canvas.Clear(new SKColor(42, 58, 76));
    var random = new Random(123);
    for (var i = 0; i < 180; i++)
    {
        using var paint = new SKPaint { Color = new SKColor((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256), 220), IsAntialias = true };
        canvas.DrawOval((float)random.NextDouble() * width, (float)random.NextDouble() * height, (float)(30 + random.NextDouble() * 180), (float)(20 + random.NextDouble() * 120), paint);
    }
    using var image = SKImage.FromBitmap(bitmap);
    using var data = image.Encode(SKEncodedImageFormat.Jpeg, 88);
    using var stream = File.Create(path);
    data.SaveTo(stream);
    return path;
}

static double TimeMs(Action action, int iterations = 1)
{
    var sw = System.Diagnostics.Stopwatch.StartNew();
    for (var i = 0; i < iterations; i++) action();
    sw.Stop();
    return sw.Elapsed.TotalMilliseconds / iterations;
}

async Task<int> Bench(string outDir)
{
    Directory.CreateDirectory(outDir);
    Console.WriteLine("benchmark: repeatable synthetic/offline measurements; milliseconds per operation");

    var firstSw = System.Diagnostics.Stopwatch.StartNew();
    var catalogue = Masterpieces.Load();
    firstSw.Stop();
    Console.WriteLine($"catalogue decode cold: {firstSw.Elapsed.TotalMilliseconds:F1} ms ({catalogue.Count} works)");
    Console.WriteLine($"catalogue decode warm: {TimeMs(() => Masterpieces.Load(), 5):F1} ms");

    Console.WriteLine($"curator recommend x{catalogue.Count}: {TimeMs(() => { foreach (var art in catalogue) _ = Curator.Recommend(art); }, 5):F1} ms per pass");

    var normalizedQuery = PainterNames.RemoveDiacritics("van gogh").ToLowerInvariant();
    Console.WriteLine($"browse search scan x{catalogue.Count}: {TimeMs(() =>
    {
        var count = catalogue.Count(a => PainterNames.RemoveDiacritics(string.Join(' ', a.Title, a.TitleZh, a.Artist, a.ArtistZh, a.Movement, a.Date)).ToLowerInvariant().Contains(normalizedQuery));
        if (count < 0) throw new Exception("unreachable");
    }, 10):F1} ms per unindexed keystroke scan");
    var searchIndex = new Dictionary<Artwork, string>(catalogue.Count);
    var indexMs = TimeMs(() =>
    {
        searchIndex.Clear();
        foreach (var art in catalogue)
            searchIndex[art] = PainterNames.RemoveDiacritics(string.Join(' ', art.Title, art.TitleZh, art.Artist, art.ArtistZh, art.Movement, art.Date)).ToLowerInvariant();
    }, 3);
    Console.WriteLine($"browse search index build: {indexMs:F1} ms once in background");
    Console.WriteLine($"browse indexed search scan x{catalogue.Count}: {TimeMs(() =>
    {
        var count = catalogue.Count(a => searchIndex[a].Contains(normalizedQuery));
        if (count < 0) throw new Exception("unreachable");
    }, 10):F1} ms per keystroke scan");

    // Redirect all cache writes into the benchmark output directory. Each run therefore starts cold and never
    // writes to the real user profile; hit measurements happen after the first miss in the same run.
    var cacheRoot = Path.Combine(outDir, "cache");
    if (Directory.Exists(cacheRoot)) Directory.Delete(cacheRoot, true);
    Directory.CreateDirectory(cacheRoot);
    Environment.SetEnvironmentVariable("ENWALLPAPER_CACHE_DIR", cacheRoot);
    Environment.SetEnvironmentVariable("ENWALLPAPER_DATA_DIR", Path.Combine(outDir, "data"));

    var largePath = SyntheticLargeJpeg(outDir);
    Console.WriteLine($"synthetic image: {widthHeight(largePath)}, {new FileInfo(largePath).Length / 1024.0 / 1024.0:F1} MiB");
    static string widthHeight(string path) { using var b = SKBitmap.Decode(path); return $"{b.Width}x{b.Height}"; }

    using var server = new StaticImageServer(File.ReadAllBytes(largePath));
    server.Start();
    var remoteArt = Sample("bench-large", SourceID.Local, "Synthetic large", "Benchmark", "2026", "", "", $"http://127.0.0.1:{server.Port}/large.jpg");
    var missSw = System.Diagnostics.Stopwatch.StartNew();
    var cachedOriginal = await ImageStore.LocalFileAsync(remoteArt);
    missSw.Stop();
    Console.WriteLine($"original cache miss download+validate+store: {missSw.Elapsed.TotalMilliseconds:F1} ms");
    Console.WriteLine($"original cache hit path: {TimeMs(() => ImageStore.LocalFileAsync(remoteArt).GetAwaiter().GetResult(), 3):F1} ms");
    Console.WriteLine($"original cache hit bytes: {TimeMs(() => ImageStore.BytesAsync(remoteArt).GetAwaiter().GetResult(), 3):F1} ms");
    Console.WriteLine($"original full decode: {TimeMs(() => { using var bitmap = ImageStore.BitmapAsync(remoteArt).GetAwaiter().GetResult(); }, 3):F1} ms");
    Console.WriteLine($"original bounded decode max 1920: {TimeMs(() => { using var bitmap = ImageStore.BitmapAsync(remoteArt, maxPixel: 1920).GetAwaiter().GetResult(); }, 3):F1} ms");

    using var full = await ImageStore.BitmapAsync(remoteArt);
    using var bounded = await ImageStore.BitmapAsync(remoteArt, maxPixel: 1920);
    Console.WriteLine($"bounded image dimensions: {bounded.Width}x{bounded.Height}");
    var canvas1080 = new CanvasSpec(new SizeD(1920, 1080), 1, 0, 0);
    var apply = new ApplyOptions { Fit = FitMode.Fill };
    Console.WriteLine($"wallpaper render fill 1920x1080 from full decode: {TimeMs(() => { using var rendered = Composer.Render(full, canvas1080, apply); }, 3):F1} ms");
    Console.WriteLine($"wallpaper render fill 1920x1080 from bounded decode: {TimeMs(() => { using var rendered = Composer.Render(bounded, canvas1080, apply); }, 3):F1} ms");
    Console.WriteLine($"wallpaper encode jpeg 1920x1080: {TimeMs(() => { using var rendered = Composer.Render(bounded, canvas1080, apply); using var image = SKImage.FromBitmap(rendered); using var data = image.Encode(SKEncodedImageFormat.Jpeg, 92); }, 3):F1} ms including render");

    var thumbSw = System.Diagnostics.Stopwatch.StartNew();
    var thumbPath = await ThumbStore.EnsureAsync(new Uri($"http://127.0.0.1:{server.Port}/large.jpg"));
    thumbSw.Stop();
    Console.WriteLine($"thumbnail cache miss download+downsample+store: {thumbSw.Elapsed.TotalMilliseconds:F1} ms");
    Console.WriteLine($"cached thumbnail decode: {TimeMs(() => { using var thumb = SKBitmap.Decode(thumbPath!); }, 10):F1} ms");
    Console.WriteLine($"loopback image requests: {server.Requests} (one original batch, one thumbnail batch)");

    const string listKey = "bench-cold-list";
    ListCache.Save(catalogue, listKey);
    IReadOnlyList<Artwork>? loaded = null;
    Console.WriteLine($"cold start cached list load: {TimeMs(() => loaded = ListCache.Load(listKey), 5):F1} ms ({catalogue.Count} works)");
    Console.WriteLine($"cold start first-page materialization x300: {TimeMs(() =>
    {
        var rows = loaded!.Take(300).Select(a => (a.Id, Title: a.Title, Artist: a.Artist ?? "", HasThumb: a.ThumbUrl != null)).ToArray();
        if (rows.Length == 0) throw new Exception("empty first page");
    }, 10):F1} ms");
    return 0;
}

static bool ContainsRect(RectD outer, RectD inner) =>
    inner.MinX >= outer.MinX - .5 && inner.MaxX <= outer.MaxX + .5 && inner.MinY >= outer.MinY - .5 && inner.MaxY <= outer.MaxY + .5;

static int LayoutCheck()
{
    var screens = new[] { ("16:10", 1512.0, 982.0), ("16:9", 1920.0, 1080.0), ("21:9", 3440.0, 1440.0), ("9:16", 1080.0, 1920.0), ("4:3", 1024.0, 768.0) };
    var aspects = new[] { .5, .62, .75, 1.0, 1.33, 1.6, 2.0, 3.0 };
    var surrounds = new[] { Surround.None, Surround.Uniform(.06), new Surround(.16, .16, .2, .16) };
    var label = new Hanger.LabelMetrics(250, 230, 64);
    var failures = 0; var cases = 0; var compact = 0;
    foreach (var (name, width, height) in screens)
    {
        var wall = new RectD(0, 70, width, height - 70 - 33);
        foreach (var aspect in aspects)
        foreach (var surround in surrounds)
        foreach (var (mw, mh) in new[] { (.86, .84), (.96, .96), (.5, .5) })
        foreach (var position in Enum.GetValues<CaptionPosition>())
        {
            cases++;
            var h = Hanger.Hang(wall, aspect, surround, mw, mh, label, position);
            var problems = new List<string>();
            if (h.Label is { } l && l.Inset(.5, .5).Intersects(h.Outer)) problems.Add("label overlaps frame");
            if (!ContainsRect(wall, h.Outer)) problems.Add("frame off wall");
            if (h.Label is { } ll && !ContainsRect(wall, ll)) problems.Add("label off wall");
            var floor = .35 * Math.Min(1, mh / .84);
            if (h.Picture.Height < wall.Height * floor && h.Picture.Width < wall.Width * floor) problems.Add($"picture too small {(int)h.Picture.Width}x{(int)h.Picture.Height}");
            if ((position == CaptionPosition.Off) != (h.Label == null)) problems.Add("label presence wrong");
            if (h.CompactLabel) compact++;
            if (problems.Count != 0)
            {
                failures++;
                if (failures <= 12) Console.WriteLine($"   ✗ {name} aspect={aspect} max={mw} pos={position} surround={surround.Top}: {string.Join(", ", problems)}");
            }
        }
    }
    Console.WriteLine($"layout: {cases} cases, {failures} failed, {compact} used compact label");
    return failures;
}

static int CuratorCheck()
{
    static Artwork Art(string? artist, string? date = null, string? movement = null, SourceID source = SourceID.Masterpieces) =>
        new() { Id = "t", Source = source, Title = "t", Artist = artist, Date = date, ImageUrl = new Uri("https://x/y.jpg"), Movement = movement };
    var cases = new[]
    {
        ("Van Gogh → midnight + spot", Art("Vincent van Gogh", "1889"), GalleryStyle.Midnight, Lighting.Spot),
        ("Rembrandt → salon + lamp", Art("Rembrandt", "1642"), GalleryStyle.Salon, Lighting.PictureLight),
        ("Hokusai → washi", Art("Katsushika Hokusai", "c. 1831"), GalleryStyle.Washi, Lighting.Wash),
        ("Mondrian → white cube", Art("Piet Mondrian", "1930"), GalleryStyle.WhiteCube, Lighting.Wash),
        ("Monet → floater", Art("Claude Monet", "1899"), GalleryStyle.Floater, Lighting.Wash),
        ("unknown baroque → salon", Art("Anonymous", "1650", movement: "Baroque"), GalleryStyle.Salon, Lighting.PictureLight),
        ("unknown 16th c. → salon (era)", Art(null, "16th century"), GalleryStyle.Salon, Lighting.PictureLight),
        ("unknown 1925 → white cube (era)", Art(null, "ca. 1925"), GalleryStyle.WhiteCube, Lighting.Wash),
        ("Bing photo → darkroom", Art(null, "2026-12-01", source: SourceID.Bing), GalleryStyle.Darkroom, Lighting.Spot),
    };
    var failed = 0;
    foreach (var (name, art, style, light) in cases)
    {
        var pick = Curator.Recommend(art);
        if (pick.Style != style || pick.Lighting != light) { failed++; Console.WriteLine($"   ✗ {name}: got {pick.Style}/{pick.Lighting}"); }
    }
    var years = new (string? Text, int? Want)[] { ("ca. 1528", 1528), ("1882–83", 1882), ("16th century", 1550), ("c. 1831", 1831), ("十七世纪", null), ("17 世纪", 1650), (null, null), ("undated", null) };
    foreach (var (text, want) in years)
        if (Era.YearFrom(text) != want) { failed++; Console.WriteLine($"   ✗ year({text ?? "nil"}) = {Era.YearFrom(text)}, want {want}"); }
    var toneCases = 0;
    foreach (var st in Enum.GetValues<GalleryStyle>())
    {
        foreach (var tone in Enum.GetValues<WallTone>())
        {
            toneCases++;
            if (st.AdaptedTo(tone).Tone() != tone) { failed++; Console.WriteLine($"   ✗ {st}.AdaptedTo({tone}) = {st.AdaptedTo(tone)}"); }
        }
        toneCases++;
        if (st.Counterpart().Tone() == st.Tone()) { failed++; Console.WriteLine($"   ✗ counterpart of {st} is {st.Counterpart()}, same tone"); }
    }
    foreach (var (a, tone, want) in new[] { (GalleryStyle.Salon, WallTone.Light, GalleryStyle.Linen), (GalleryStyle.Darkroom, WallTone.Light, GalleryStyle.WhiteCube), (GalleryStyle.Washi, WallTone.Dark, GalleryStyle.Slats), (GalleryStyle.Midnight, WallTone.Dark, GalleryStyle.Midnight) })
    {
        toneCases++;
        if (a.AdaptedTo(tone) != want) { failed++; Console.WriteLine($"   ✗ {a} in {tone} = {a.AdaptedTo(tone)}, want {want}"); }
    }
    Console.WriteLine($"curator: {cases.Length + years.Length + toneCases} cases, {failed} failed");
    return failed;
}


static bool LabelMasked(int x, int y, int width, int height)
{
    // The wallcheck samples use CaptionPosition.bottomRight on a 1512×982 canvas. Hanger places the print
    // label at x ≈ .762–.779 of the canvas and y ≈ .528–.540 through .763–.774, depending on lamp headroom.
    // Text shaping legitimately differs between CoreText and Skia, so exclude the full envelope on both sides.
    return x >= width * .75 && y >= height * .515 && y <= height * .79;
}

// Lighting comparison is insensitive to renderer-dependent plaster grain and JPEG noise: both sides are
// reduced and lightly blurred before SSIM. Broad lamp shape, position, exposure and colour still affect the score.
static SKBitmap ComparisonBitmap(SKBitmap source)
{
    var output = new SKBitmap(Math.Max(1, source.Width / 8), Math.Max(1, source.Height / 8), SKColorType.Rgba8888, SKAlphaType.Premul);
    using var canvas = new SKCanvas(output);
    using var paint = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(1.5f, 1.5f, SKShaderTileMode.Clamp) };
    canvas.DrawBitmap(source, new SKRect(0, 0, output.Width, output.Height), new SKSamplingOptions(SKCubicResampler.Mitchell), paint);
    return output;
}

// SSIM is defined on luminance, as in the original image-quality metric; MAD remains mean RGB error.
static double Luma(SKColor c) => 0.2126 * c.Red + 0.7152 * c.Green + 0.0722 * c.Blue;

static (double Ssim, double Mad) LightingMetrics(SKBitmap mac, SKBitmap win)
{
    if (mac.Width != win.Width || mac.Height != win.Height) throw new Exception($"size mismatch {mac.Width}x{mac.Height} vs {win.Width}x{win.Height}");
    const double c1 = 6.5025, c2 = 58.5225;
    double ssimSum = 0; var ssimCount = 0;
    double absSum = 0; var absCount = 0;
    const int block = 8;
    for (var by = 0; by + block <= mac.Height; by += block)
    for (var bx = 0; bx + block <= mac.Width; bx += block)
    {
        var count = 0;
        double mx = 0, my = 0;
        for (var y = by; y < by + block; y++)
        for (var x = bx; x < bx + block; x++)
        {
            if (LabelMasked(x, y, mac.Width, mac.Height)) continue;
            var a = mac.GetPixel(x, y); var b = win.GetPixel(x, y);
            var av = Luma(a); var bv = Luma(b);
            mx += av; my += bv;
            absSum += (Math.Abs(a.Red - b.Red) + Math.Abs(a.Green - b.Green) + Math.Abs(a.Blue - b.Blue)) / 3.0;
            absCount++;
            count++;
        }
        if (count < block * block / 2) continue;
        mx /= count; my /= count;
        double vx = 0, vy = 0, cov = 0;
        for (var y = by; y < by + block; y++)
        for (var x = bx; x < bx + block; x++)
        {
            if (LabelMasked(x, y, mac.Width, mac.Height)) continue;
            var dx = Luma(mac.GetPixel(x, y)) - mx;
            var dy = Luma(win.GetPixel(x, y)) - my;
            vx += dx * dx; vy += dy * dy; cov += dx * dy;
        }
        vx /= count; vy /= count; cov /= count;
        ssimSum += ((2 * mx * my + c1) * (2 * cov + c2)) / ((mx * mx + my * my + c1) * (vx + vy + c2));
        ssimCount++;
    }
    return (ssimSum / Math.Max(1, ssimCount), absSum / Math.Max(1, absCount));
}

static int LampReport(string macDir, string winDir, string outDir)
{
    var pairs = Path.Combine(outDir, "pairs");
    Directory.CreateDirectory(pairs);
    var rows = new List<string> { "lamp,ssim,mean_absolute_difference" };
    var failures = 0;
    foreach (var macPath in Directory.GetFiles(macDir, "lamp-*-starry.jpg").OrderBy(x => x))
    {
        var name = Path.GetFileName(macPath);
        var winPath = Path.Combine(winDir, name);
        if (!File.Exists(winPath)) { Console.WriteLine($"missing Windows sample {name}"); failures++; continue; }
        using var macFull = SKBitmap.Decode(macPath);
        using var winFull = SKBitmap.Decode(winPath);
        using var mac = ComparisonBitmap(macFull);
        using var win = ComparisonBitmap(winFull);
        var (ssim, mad) = LightingMetrics(mac, win);
        rows.Add($"{Path.GetFileNameWithoutExtension(name)},{ssim:F4},{mad:F2}");
        Console.WriteLine($"{name}: SSIM {ssim:F4}, MAD {mad:F2}");
        using var pair = new SKBitmap(macFull.Width * 2 + 24, macFull.Height + 28, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(pair);
        canvas.Clear(new SKColor(24, 24, 24));
        canvas.DrawBitmap(macFull, 0, 28);
        canvas.DrawBitmap(winFull, 24 + macFull.Width, 28);
        using var font = new SKFont { Size = 15 };
        using var text = new SKPaint { Color = SKColors.White, IsAntialias = true };
        canvas.DrawText(name + "  macOS | Windows", 6, 18, font, text);
        using var image = SKImage.FromBitmap(pair);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 92);
        using var stream = File.Create(Path.Combine(pairs, name));
        data.SaveTo(stream);
    }
    File.WriteAllLines(Path.Combine(outDir, "lighting-metrics.csv"), rows);
    return failures;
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
    case "lamp-report":
    {
        if (args.Length < 4) { Console.Error.WriteLine("usage: lamp-report <macos styles dir> <windows styles dir> <out dir>"); return 2; }
        return LampReport(args[1], args[2], args[3]);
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
    case "bench":
        return await Bench(outDir);
    case "layout":
    {
        var failures = LayoutCheck() + CuratorCheck();
        return failures == 0 ? 0 : 1;
    }
    case "countries":
    {
        var items = Masterpieces.Load();
        var artists = items.Where(a => a.Artist != null).Select(a => a.Artist!).ToHashSet();
        var missing = items.Where(a => Countries.Of(a).Length == 0 && a.Artist != null).Select(a => a.Artist!).ToHashSet().OrderBy(x => x).ToArray();
        var unknown = items.SelectMany(Countries.Of).Where(c => Countries.CountryById(c) == null).ToHashSet();
        var byCountry = items.SelectMany(a => Countries.Of(a).Select(c => (Country: c, Art: a))).GroupBy(x => x.Country).ToDictionary(g => g.Key, g => g.Count());
        Console.WriteLine($"countries: {byCountry.Count}, painters: {artists.Count}, without country: {missing.Length}, unknown codes: {unknown.Count}");
        foreach (var row in byCountry.OrderByDescending(x => x.Value)) Console.WriteLine($"   {row.Key} {Countries.Label(row.Key, true)} {row.Value}");
        foreach (var artist in missing) Console.WriteLine($"   ✗ no country: {artist}");
        return missing.Length == 0 && unknown.Count == 0 ? 0 : 1;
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
        Console.Error.WriteLine("usage: EnWallPaper.Check [once|walls|lights|compare|bench|layout|countries|sources|archive] [outDir] [artwork id/title]");
        return 2;
}
return 0;


sealed class StaticImageServer(byte[] payload) : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _cancel = new();
    private Task? _loop;
    public int Requests;

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public void Start()
    {
        _listener.Start();
        _loop = Task.Run(async () =>
        {
            while (!_cancel.IsCancellationRequested)
            {
                TcpClient? client = null;
                try
                {
                    client = await _listener.AcceptTcpClientAsync(_cancel.Token);
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            using (client)
                            {
                                var stream = client.GetStream();
                                var buffer = new byte[4096];
                                var header = new List<byte>();
                                while (!header.EndsWith((byte)13, (byte)10, (byte)13, (byte)10))
                                {
                                    var read = await stream.ReadAsync(buffer, _cancel.Token);
                                    if (read == 0) return;
                                    header.AddRange(buffer.Take(read));
                                    if (header.Count > 16384) return;
                                }
                                Interlocked.Increment(ref Requests);
                                var crlf = string.Concat((char)13, (char)10);
                                var head = Encoding.ASCII.GetBytes(string.Join(crlf,
                                    "HTTP/1.1 200 OK",
                                    "Content-Type: image/jpeg",
                                    "Content-Length: " + payload.Length,
                                    "Connection: close") + crlf + crlf);
                                await stream.WriteAsync(head, _cancel.Token);
                                await stream.WriteAsync(payload, _cancel.Token);
                            }
                        }
                        catch { }
                    }, _cancel.Token);
                }
                catch (OperationCanceledException) { break; }
                catch { try { client?.Dispose(); } catch { } }
            }
        }, _cancel.Token);
    }

    public void Dispose()
    {
        _cancel.Cancel();
        _listener.Stop();
        try { _loop?.Wait(500); } catch { }
        _cancel.Dispose();
    }
}

static class ByteListSuffix
{
    public static bool EndsWith(this List<byte> list, params byte[] suffix)
    {
        if (list.Count < suffix.Length) return false;
        for (var i = 0; i < suffix.Length; i++) if (list[list.Count - suffix.Length + i] != suffix[i]) return false;
        return true;
    }
}
