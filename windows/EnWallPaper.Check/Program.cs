using EnWallPaper.Core;
using SkiaSharp;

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
        var (art, bitmap) = await PickAsync(args.Length > 2 ? args[2] : "Starry");
        foreach (var style in Enum.GetValues<GalleryStyle>())
        {
            var rendered = Composer.Render(bitmap, canvas, new ApplyOptions { Fit = FitMode.Matte, Style = style, Lighting = style.DefaultLighting(), Position = CaptionPosition.BottomRight }, CaptionFor(art));
            Console.WriteLine(Save(rendered, outDir, $"wall-{style}.jpg"));
        }
        break;
    }
    case "lights":
    {
        var (art, bitmap) = await PickAsync(args.Length > 2 ? args[2] : "Starry");
        foreach (var light in Enum.GetValues<Lighting>().Where(l => l != Lighting.Auto))
        {
            var rendered = Composer.Render(bitmap, canvas, new ApplyOptions { Fit = FitMode.Matte, Style = GalleryStyle.Floater, Lighting = light, Position = CaptionPosition.BottomRight }, CaptionFor(art));
            Console.WriteLine(Save(rendered, outDir, $"light-{light}.jpg"));
        }
        break;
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
        Console.Error.WriteLine("usage: EnWallPaper.Check [once|walls|lights|sources] [outDir] [artwork id/title]");
        return 2;
}
return 0;
