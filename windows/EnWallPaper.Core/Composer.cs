using System.Collections.Concurrent;
using System.Security.Cryptography;
using SkiaSharp;

namespace EnWallPaper.Core;

public static class ImageStore
{
    private const long MaximumOriginalBytes = 1L << 30;
    private const int MaximumOriginalCount = 150;
    private static readonly ConcurrentDictionary<string, Lazy<Task<string>>> Inflight = new(StringComparer.Ordinal);

    public static string OriginalPath(Artwork art)
    {
        var bytes = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(art.ImageUrl.ToString()));
        return Path.Combine(AppPaths.Originals, Convert.ToHexString(bytes)[..16] + ".img");
    }

    public static bool IsReadableImage(string path)
    {
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length == 0) return false;
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var codec = SKCodec.Create(stream);
            return codec != null;
        }
        catch { return false; }
    }

    /// Returns the local file containing the original. Local pictures are used in place; remote pictures are
    /// downloaded once, validated before cache admission, shared between concurrent callers and bounded as an LRU cache.
    public static async Task<string> LocalFileAsync(Artwork art, CancellationToken cancellationToken = default)
    {
        if (art.ImageUrl.IsFile) return art.ImageUrl.LocalPath;
        Directory.CreateDirectory(AppPaths.Originals);
        var path = OriginalPath(art);
        if (File.Exists(path))
        {
            if (IsReadableImage(path))
            {
                try { File.SetLastWriteTimeUtc(path, DateTime.UtcNow); } catch { }
                return path;
            }
            try { File.Delete(path); } catch { }
        }

        var key = art.ImageUrl.ToString();
        var lazy = Inflight.GetOrAdd(key, _ => new Lazy<Task<string>>(() => PerformDownloadAsync(art.ImageUrl, path, cancellationToken), LazyThreadSafetyMode.ExecutionAndPublication));
        try
        {
            return await lazy.Value;
        }
        finally
        {
            Inflight.TryRemove(new KeyValuePair<string, Lazy<Task<string>>>(key, lazy));
        }
    }

    private static async Task<string> PerformDownloadAsync(Uri url, string path, CancellationToken cancellationToken)
    {
        var temp = AtomicFiles.TempPathFor(path);
        try
        {
            await Http.DownloadToFileAsync(url, temp, cancellationToken);
            if (!IsReadableImage(temp)) throw new SourceException("Image download was not a readable image");
            try
            {
                AtomicFiles.MoveIntoPlace(temp, path);
            }
            catch (IOException) when (File.Exists(path) && IsReadableImage(path))
            {
                // Another app instance completed the same URL first; both files name the same resource, so reuse it.
            }
            PruneOriginals();
            return path;
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
        }
    }

    /// Keeps the newest originals within 1 GiB/150 files. The newest ten are always kept because a very large scan is
    /// still a valid cache entry and another screen may be in the middle of decoding a recent file.
    public static void PruneOriginals()
    {
        try
        {
            if (!Directory.Exists(AppPaths.Originals)) return;
            var files = Directory.EnumerateFiles(AppPaths.Originals, "*.img")
                .Select(f => (File: f, Size: new FileInfo(f).Length, Modified: File.GetLastWriteTimeUtc(f)))
                .OrderByDescending(f => f.Modified)
                .ToArray();
            long total = 0;
            for (var i = 0; i < files.Length; i++)
            {
                var f = files[i];
                if (i >= 10 && (i >= MaximumOriginalCount || total + f.Size > MaximumOriginalBytes))
                {
                    try { File.Delete(f.File); } catch { }
                }
                else total += f.Size;
            }
        }
        catch { }
    }

    public static async Task<byte[]> BytesAsync(Artwork art, CancellationToken cancellationToken = default)
    {
        var path = await LocalFileAsync(art, cancellationToken);
        return await File.ReadAllBytesAsync(path, cancellationToken);
    }

    public static async Task<SKBitmap> BitmapAsync(Artwork art, CancellationToken cancellationToken = default, int? maxPixel = null)
    {
        var path = await LocalFileAsync(art, cancellationToken);
        try
        {
            return await Task.Run(() => ColorManagement.DecodeSrgb(path, maxPixel), cancellationToken);
        }
        catch when (!art.ImageUrl.IsFile && !cancellationToken.IsCancellationRequested)
        {
            // A cache entry can pass the cheap header probe yet still be truncated deeper in the JPEG. Treat the first
            // decode failure as cache corruption, refetch once, and let the second failure surface to the caller.
            try { if (File.Exists(path)) File.Delete(path); } catch { }
            path = await LocalFileAsync(art, cancellationToken);
            return await Task.Run(() => ColorManagement.DecodeSrgb(path, maxPixel), cancellationToken);
        }
    }
}


public static class ColorManagement
{
    private static readonly SKColorSpace Srgb = SKColorSpace.CreateSrgb();

    public static SKImageInfo SrgbImageInfo(int width, int height) =>
        new(width, height, SKColorType.Rgba8888, SKAlphaType.Premul, Srgb);

    public static SKBitmap DecodeSrgb(byte[] bytes)
    {
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data) ?? throw new SourceException("Could not decode image");
        return DecodeSrgb(codec);
    }

    /// Decodes from disk, asking the codec for a bounded size when the caller only needs a screen-sized image.
    /// This avoids materialising a multi-hundred-megapixel scan before drawing it onto a few-megapixel wallpaper.
    public static SKBitmap DecodeSrgb(string path, int? maxPixel = null)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var codec = SKCodec.Create(stream) ?? throw new SourceException("Could not decode image");
        return DecodeSrgb(codec, maxPixel);
    }

    private static SKBitmap DecodeSrgb(SKCodec codec, int? maxPixel = null)
    {
        var size = codec.Info.Size;
        var bound = maxPixel;
        if (bound is { } requested && Math.Max(size.Width, size.Height) > requested)
        {
            var scale = (float)requested / Math.Max(size.Width, size.Height);
            size = codec.GetScaledDimensions(scale);
        }
        var info = new SKImageInfo(size.Width, size.Height, codec.Info.ColorType, codec.Info.AlphaType, codec.Info.ColorSpace);
        var decoded = new SKBitmap(info);
        var result = codec.GetPixels(info, decoded.GetPixels());
        if (result != SKCodecResult.Success)
        {
            decoded.Dispose();
            throw new SourceException($"Could not decode image ({result})");
        }
        // Some codecs only support a coarse set of decode scales. If the nearest supported decode is still larger
        // than requested, do the small final scale in pixels rather than decoding the full scan.
        if (bound is { } limit && Math.Max(decoded.Width, decoded.Height) > limit)
        {
            var factor = (double)limit / Math.Max(decoded.Width, decoded.Height);
            var exact = new SKBitmap(new SKImageInfo(Math.Max(1, (int)Math.Round(decoded.Width * factor)), Math.Max(1, (int)Math.Round(decoded.Height * factor)), decoded.Info.ColorType, decoded.Info.AlphaType, decoded.Info.ColorSpace));
            using (decoded)
            using (var canvas = new SKCanvas(exact))
                canvas.DrawBitmap(decoded, new SKRect(0, 0, exact.Width, exact.Height), new SKSamplingOptions(SKCubicResampler.Mitchell));
            decoded = exact;
        }
        return EnsureSrgb(decoded);
    }

    private static SKBitmap EnsureSrgb(SKBitmap decoded)
    {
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
            GalleryRenderer.Render(skCanvas, art, canvas, options.Style, options.Lighting, caption, options.Position, options.Scale, options.Hanging, options.Finish);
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
        var temp = AtomicFiles.TempPathFor(file);
        try
        {
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(SKEncodedImageFormat.Jpeg, 92);
            using (var stream = File.Create(temp)) data.SaveTo(stream);
            AtomicFiles.MoveIntoPlace(temp, file);
            return file;
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
        }
    }
}
