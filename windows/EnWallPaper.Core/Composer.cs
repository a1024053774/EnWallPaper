using System.Security.Cryptography;
using SkiaSharp;

namespace EnWallPaper.Core;

public static class ImageStore
{
    public static string OriginalPath(Artwork art)
    {
        var bytes = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(art.ImageUrl.ToString()));
        return Path.Combine(AppPaths.Originals, Convert.ToHexString(bytes)[..16] + ".img");
    }

    public static async Task<byte[]> BytesAsync(Artwork art, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(AppPaths.Originals);
        var path = OriginalPath(art);
        if (File.Exists(path)) return await File.ReadAllBytesAsync(path, cancellationToken);
        byte[] bytes;
        if (art.ImageUrl.IsFile) bytes = await File.ReadAllBytesAsync(art.ImageUrl.LocalPath, cancellationToken);
        else bytes = await Http.BytesAsync(art.ImageUrl, cancellationToken);
        await File.WriteAllBytesAsync(path, bytes, cancellationToken);
        return bytes;
    }

    public static async Task<SKBitmap> BitmapAsync(Artwork art, CancellationToken cancellationToken = default)
    {
        var bytes = await BytesAsync(art, cancellationToken);
        return ColorManagement.DecodeSrgb(bytes);
    }
}


public static class ColorManagement
{
    private static readonly SKColorSpace Srgb = SKColorSpace.CreateSrgb();

    public static SKImageInfo SrgbImageInfo(int width, int height) =>
        new(width, height, SKColorType.Rgba8888, SKAlphaType.Premul, Srgb);

    public static SKBitmap DecodeSrgb(byte[] bytes)
    {
        var decoded = SKBitmap.Decode(bytes) ?? throw new SourceException("Could not decode image");
        if (decoded.Info.ColorSpace is not { } sourceSpace || sourceSpace.IsSrgb) return decoded;
        using (decoded)
        {
            var converted = new SKBitmap(SrgbImageInfo(decoded.Width, decoded.Height));
            using var canvas = new SKCanvas(converted);
            canvas.DrawBitmap(decoded, new SKRect(0, 0, decoded.Width, decoded.Height), new SKSamplingOptions(SKCubicResampler.Mitchell));
            return converted;
        }
    }
}

public static class Composer
{
    public static SKBitmap Render(SKBitmap art, CanvasSpec canvas, ApplyOptions options)
        => Render(art, canvas, options, new Caption(null, "", null, null, null));

    public static SKBitmap Render(SKBitmap art, CanvasSpec canvas, ApplyOptions options, Caption caption)
    {
        var width = Math.Max(1, (int)Math.Round(canvas.Size.Width * canvas.Scale));
        var height = Math.Max(1, (int)Math.Round(canvas.Size.Height * canvas.Scale));
        var bitmap = new SKBitmap(ColorManagement.SrgbImageInfo(width, height));
        using var skCanvas = new SKCanvas(bitmap);
        skCanvas.Clear(SKColors.Black);
        if (options.Fit == FitMode.Fill)
        {
            DrawFill(skCanvas, art, width, height);
        }
        else
        {
            skCanvas.Scale((float)canvas.Scale);
            GalleryRenderer.Render(skCanvas, art, canvas, options.Style, options.Lighting, caption, options.Position, options.Scale);
        }
        return bitmap;
    }

    private static void DrawFill(SKCanvas canvas, SKBitmap art, int width, int height)
    {
        var scale = Math.Max((double)width / art.Width, (double)height / art.Height);
        var w = (float)(art.Width * scale); var h = (float)(art.Height * scale);
        var rect = new SKRect((width - w) / 2, (height - h) / 2, (width + w) / 2, (height + h) / 2);
        canvas.DrawBitmap(art, rect, new SKSamplingOptions(SKCubicResampler.Mitchell));
    }

    public static void PruneRendered(string directory, IReadOnlyCollection<string> current)
    {
        if (!Directory.Exists(directory)) return;
        var keep = current.Select(Path.GetFullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var old = Directory.EnumerateFiles(directory, "wall-*.jpg")
            .Where(f => !keep.Contains(Path.GetFullPath(f)))
            .Select(f => (File: f, Modified: File.GetLastWriteTimeUtc(f)))
            .OrderByDescending(x => x.Modified)
            .Skip(4);
        foreach (var file in old) File.Delete(file.File);
    }

    public static string SaveJpeg(SKBitmap bitmap, string directory)
    {
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, $"wall-{DateTimeOffset.Now.ToUnixTimeMilliseconds()}-{bitmap.Width}x{bitmap.Height}.jpg");
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 92);
        using var stream = File.Create(file);
        data.SaveTo(stream);
        return file;
    }
}
