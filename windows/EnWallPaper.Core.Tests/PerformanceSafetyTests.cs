using EnWallPaper.Core;
using SkiaSharp;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace EnWallPaper.Core.Tests;

public class PerformanceSafetyTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enwallpaper-tests-" + Guid.NewGuid().ToString("N"));

    public PerformanceSafetyTests() => Directory.CreateDirectory(_root);
    public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

    private string WriteJpeg(int width, int height)
    {
        var path = Path.Combine(_root, $"image-{width}x{height}.jpg");
        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor(60, 80, 120));
            using var paint = new SKPaint { Color = new SKColor(180, 80, 50) };
            canvas.DrawRect(width / 4f, height / 4f, width / 2f, height / 2f, paint);
        }
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 90);
        using var output = File.Create(path);
        data.SaveTo(output);
        return path;
    }

    [Fact]
    public void BoundedDecodeKeepsAspectRatioAndAvoidsFullSizePixels()
    {
        var path = WriteJpeg(1600, 1200);
        using var bounded = ColorManagement.DecodeSrgb(path, 400);
        Assert.True(Math.Max(bounded.Width, bounded.Height) <= 400, $"bounded decode was {bounded.Width}x{bounded.Height}");
        Assert.InRange((double)bounded.Width / bounded.Height, 1.29, 1.37);
        using var full = ColorManagement.DecodeSrgb(path);
        Assert.Equal(1600, full.Width);
        Assert.Equal(1200, full.Height);
    }

    [Fact]
    public void UndecodableImageIsRejected()
    {
        var path = Path.Combine(_root, "not-an-image.img");
        File.WriteAllText(path, "this is not a jpeg");
        Assert.False(ImageStore.IsReadableImage(path));
        Assert.Throws<SourceException>(() => ColorManagement.DecodeSrgb(path));
    }

    [Fact]
    public void AtomicTextWriteLeavesNoSharedTempFileBehind()
    {
        var path = Path.Combine(_root, "state.json");
        AtomicFiles.WriteAllText(path, "{\"ok\":true}");
        AtomicFiles.WriteAllText(path, "{\"ok\":false}");
        Assert.Equal("{\"ok\":false}", File.ReadAllText(path));
        Assert.Empty(Directory.EnumerateFiles(_root, "*.tmp"));
    }

    [Fact]
    public async Task ThumbnailDownloadIsValidatedDownsampledAndReused()
    {
        var source = WriteJpeg(1600, 1200);
        var payload = await File.ReadAllBytesAsync(source);
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var requests = 0;
        var server = Task.Run(async () =>
        {
            while (true)
            {
                var client = await listener.AcceptTcpClientAsync();
                Interlocked.Increment(ref requests);
                _ = Task.Run(async () =>
                {
                    using (client)
                    await using (var stream = client.GetStream())
                    {
                        var buffer = new byte[4096];
                        var read = new MemoryStream();
                        while (!Encoding.ASCII.GetString(read.GetBuffer(), 0, (int)read.Length).Contains("\r\n\r\n"))
                        {
                            var n = await stream.ReadAsync(buffer);
                            if (n == 0) return;
                            read.Write(buffer, 0, n);
                            if (read.Length > 16384) return;
                        }
                        var head = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: image/jpeg\r\nContent-Length: " + payload.Length + "\r\nConnection: close\r\n\r\n");
                        await stream.WriteAsync(head);
                        await stream.WriteAsync(payload);
                    }
                });
            }
        });

        var cache = Path.Combine(_root, "cache");
        var previous = Environment.GetEnvironmentVariable("ENWALLPAPER_CACHE_DIR");
        Environment.SetEnvironmentVariable("ENWALLPAPER_CACHE_DIR", cache);
        try
        {
            var url = new Uri($"http://127.0.0.1:{port}/large.jpg");
            var firstTask = ThumbStore.EnsureAsync(url);
            var secondTask = ThumbStore.EnsureAsync(url);
            var first = await firstTask;
            var second = await secondTask;
            Assert.NotNull(first);
            Assert.EndsWith(".jpg", first);
            Assert.Equal(first, second);
            using var thumb = SKBitmap.Decode(first!);
            Assert.True(Math.Max(thumb.Width, thumb.Height) <= ThumbStore.DiskPixel);
            Assert.Equal(1, Volatile.Read(ref requests));

            File.WriteAllText(first!, "not a jpeg");
            Assert.False(ThumbStore.HasCached(url));
            var redownloadedThumb = await ThumbStore.EnsureAsync(url);
            Assert.Equal(first, redownloadedThumb);
            Assert.Equal(2, Volatile.Read(ref requests));

            var art = new Artwork { Id = "test", Source = SourceID.Local, Title = "test", ImageUrl = url };
            var originalA = ImageStore.LocalFileAsync(art);
            var originalB = ImageStore.LocalFileAsync(art);
            var original = await originalA;
            Assert.Equal(original, await originalB);
            Assert.Equal(3, Volatile.Read(ref requests));
            File.WriteAllText(original, "truncated");
            using var recovered = await ImageStore.BitmapAsync(art, maxPixel: 256);
            Assert.True(recovered.Width > 0);
            Assert.Equal(4, Volatile.Read(ref requests));
        }
        finally
        {
            Environment.SetEnvironmentVariable("ENWALLPAPER_CACHE_DIR", previous);
            listener.Stop();
        }
    }




    [Fact]
    public void OriginalCachePruneKeepsNewestTenWithinByteBudget()
    {
        Environment.SetEnvironmentVariable("ENWALLPAPER_CACHE_DIR", Path.Combine(_root, "cache-prune"));
        try
        {
            Directory.CreateDirectory(AppPaths.Originals);
            var files = new List<string>();
            for (var i = 0; i < 12; i++)
            {
                var file = Path.Combine(AppPaths.Originals, $"o{i}.img");
                using (var stream = new FileStream(file, FileMode.Create, FileAccess.Write)) stream.SetLength(100L << 20);
                File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(i));
                files.Add(file);
            }
            ImageStore.PruneOriginals();
            Assert.Equal(10, Directory.GetFiles(AppPaths.Originals, "*.img").Length);
            Assert.True(File.Exists(files[^1]));
            Assert.True(File.Exists(files[^2]));
            Assert.False(File.Exists(files[0]));
            Assert.False(File.Exists(files[1]));
        }
        finally { Environment.SetEnvironmentVariable("ENWALLPAPER_CACHE_DIR", null); }
    }

    [Fact]
    public async Task LegacyThumbnailIsConvertedToBoundedJpegAndRemoved()
    {
        Environment.SetEnvironmentVariable("ENWALLPAPER_CACHE_DIR", Path.Combine(_root, "cache-legacy"));
        try
        {
            var url = new Uri("https://example.invalid/legacy.jpg");
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(url.ToString())))[..16];
            var legacy = Path.Combine(AppPaths.Thumbs, hash + ".img");
            Directory.CreateDirectory(AppPaths.Thumbs);
            using (var bitmap = new SKBitmap(2000, 1000, SKColorType.Rgba8888, SKAlphaType.Opaque))
            {
                using var canvas = new SKCanvas(bitmap);
                canvas.Clear(SKColors.DarkGreen);
                using var image = SKImage.FromBitmap(bitmap);
                using var data = image.Encode(SKEncodedImageFormat.Jpeg, 90);
                File.WriteAllBytes(legacy, data.ToArray());
            }
            Assert.False(ThumbStore.HasCached(url));
            Assert.Equal(new Uri(legacy), ThumbStore.Cached(url));
            var converted = await ThumbStore.EnsureAsync(url);
            Assert.NotNull(converted);
            Assert.EndsWith(".jpg", converted);
            Assert.False(File.Exists(legacy));
            using var thumb = SKBitmap.Decode(converted!);
            Assert.True(Math.Max(thumb.Width, thumb.Height) <= ThumbStore.DiskPixel);
            Assert.True(ThumbStore.HasCached(url));
        }
        finally { Environment.SetEnvironmentVariable("ENWALLPAPER_CACHE_DIR", null); }
    }

    [Fact]
    public void SyntheticWindowsUpdateBundleIsAcceptedAndIncompleteBundleRejected()
    {
        var zip = Path.Combine(_root, "update.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            foreach (var name in new[] { "EnWallPaper.App.exe", "wallart.exe" })
            {
                var entry = archive.CreateEntry(name);
                using var writer = new StreamWriter(entry.Open());
                writer.Write("synthetic");
            }
        }
        var dest = Path.Combine(_root, "update-out");
        Directory.CreateDirectory(dest);
        UpdatePackage.ExtractWindowsPortable(zip, dest);
        Assert.True(File.Exists(Path.Combine(dest, "EnWallPaper.App.exe")));
        Assert.True(File.Exists(Path.Combine(dest, "wallart.exe")));

        var incomplete = Path.Combine(_root, "incomplete-update.zip");
        using (var archive = ZipFile.Open(incomplete, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("EnWallPaper.App.exe");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("synthetic");
        }
        var incompleteDest = Path.Combine(_root, "incomplete-out");
        Directory.CreateDirectory(incompleteDest);
        Assert.Throws<IncompleteUpdateArchiveException>(() => UpdatePackage.ExtractWindowsPortable(incomplete, incompleteDest));
    }

    [Fact]
    public void SafeZipRejectsTraversalEntries()
    {
        var zip = Path.Combine(_root, "unsafe.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("../evil.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("bad");
        }
        var dest = Path.Combine(_root, "out");
        Directory.CreateDirectory(dest);
        Assert.Throws<UnsafeArchiveException>(() => SafeZip.ExtractToDirectory(zip, dest));
        Assert.False(File.Exists(Path.Combine(_root, "evil.txt")));
    }

    [Fact]
    public void SafeZipExtractsOrdinaryFiles()
    {
        var zip = Path.Combine(_root, "safe.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("folder/ok.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("ok");
        }
        var dest = Path.Combine(_root, "safe-out");
        Directory.CreateDirectory(dest);
        SafeZip.ExtractToDirectory(zip, dest);
        Assert.Equal("ok", File.ReadAllText(Path.Combine(dest, "folder", "ok.txt")));
    }
}
