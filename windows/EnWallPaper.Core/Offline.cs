using System.Collections.Concurrent;
using System.Security.Cryptography;
using SkiaSharp;

namespace EnWallPaper.Core;

public static class ThumbStore
{
    public const int DiskPixel = 900;
    private static readonly ConcurrentDictionary<string, Lazy<Task<string?>>> Inflight = new(StringComparer.Ordinal);
    private static readonly SemaphoreSlim DownloadGate = new(4, 4);
    private static int _sincePrune;

    public static string PathFor(Uri url)
    {
        var hash = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(url.ToString())))[..16];
        return Path.Combine(AppPaths.Thumbs, hash + ".jpg");
    }

    private static string LegacyPathFor(Uri url)
    {
        var hash = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(url.ToString())))[..16];
        return Path.Combine(AppPaths.Thumbs, hash + ".img");
    }

    public static bool HasCached(Uri url)
    {
        if (url.IsFile) return true;
        // Legacy .img entries are usable immediately but are not counted as a finished offline download. The first
        // ensure converts them to the bounded JPEG form and then removes the unbounded original copy. Validate cached
        // headers so an interrupted write is fetched again instead of becoming a permanent blank thumbnail.
        var path = PathFor(url);
        if (!File.Exists(path)) return false;
        if (ImageStore.IsReadableImage(path)) return true;
        try { File.Delete(path); } catch { }
        return false;
    }

    public static Uri? Cached(Uri? url)
    {
        if (url == null) return null;
        if (url.IsFile) return url;
        var path = PathFor(url);
        if (File.Exists(path))
        {
            if (ImageStore.IsReadableImage(path)) return new Uri(path);
            try { File.Delete(path); } catch { }
        }
        var legacy = LegacyPathFor(url);
        return File.Exists(legacy) ? new Uri(legacy) : null;
    }

    /// Ensures the bounded JPEG thumbnail exists on disk. Concurrent callers share one download; downloads are
    /// streamed to a temporary file, decoded at thumbnail size, and atomically moved into the cache only when complete.
    public static Task<string?> EnsureAsync(Uri url, CancellationToken cancellationToken = default)
    {
        if (url.IsFile) return Task.FromResult<string?>(url.LocalPath);
        var path = PathFor(url);
        if (File.Exists(path))
        {
            if (ImageStore.IsReadableImage(path)) return Task.FromResult<string?>(path);
            try { File.Delete(path); } catch { }
        }
        var legacy = LegacyPathFor(url);
        var key = url.ToString();
        var lazy = File.Exists(legacy)
            ? Inflight.GetOrAdd(key, _ => new Lazy<Task<string?>>(() => MigrateLegacyThenDownloadAsync(url, legacy, path, cancellationToken), LazyThreadSafetyMode.ExecutionAndPublication))
            : Inflight.GetOrAdd(key, _ => new Lazy<Task<string?>>(() => DownloadAndStoreAsync(url, path, cancellationToken), LazyThreadSafetyMode.ExecutionAndPublication));
        return AwaitAndRemove(key, lazy);
    }


    /// Thumbnails are small but user catalogues can grow without a natural end. Keep the cache bounded; the most
    /// recent entries survive so active browsing and a partially completed offline pack are not pulled out underfoot.
    internal static string OfflineIndex => Path.Combine(AppPaths.Thumbs, "offline.txt");

    private static void PruneIfDue()
    {
        if (Interlocked.Increment(ref _sincePrune) < 25) return;
        Interlocked.Exchange(ref _sincePrune, 0);
        try
        {
            if (!Directory.Exists(AppPaths.Thumbs)) return;
            const long maximumBytes = 512L << 20;
            const int maximumCount = 3000;
            // Explicit downloads survive routine browsing. Clearing thumbnails removes the index too.
            var saved = File.Exists(OfflineIndex) ? File.ReadAllLines(OfflineIndex).ToHashSet() : [];
            var files = Directory.EnumerateFiles(AppPaths.Thumbs, "*.jpg")
                .Where(file => !saved.Contains(Path.GetFileName(file)))
                .Select(f => (File: f, Size: new FileInfo(f).Length, Modified: File.GetLastWriteTimeUtc(f)))
                .OrderByDescending(f => f.Modified)
                .ToArray();
            long total = 0;
            for (var i = 0; i < files.Length; i++)
            {
                var f = files[i];
                if (i >= 10 && (i >= maximumCount || total + f.Size > maximumBytes))
                {
                    try { File.Delete(f.File); } catch { }
                }
                else total += f.Size;
            }
        }
        catch { }
    }

    private static async Task<string?> AwaitAndRemove(string key, Lazy<Task<string?>> lazy)
    {
        try { return await lazy.Value; }
        finally { Inflight.TryRemove(new KeyValuePair<string, Lazy<Task<string?>>>(key, lazy)); }
    }


    private static async Task<string?> MigrateLegacyThenDownloadAsync(Uri url, string legacy, string path, CancellationToken cancellationToken)
    {
        try
        {
            if (!File.Exists(path) && File.Exists(legacy))
            {
                using var bitmap = ColorManagement.DecodeSrgb(legacy, DiskPixel);
                using var image = SKImage.FromBitmap(bitmap);
                using var data = image.Encode(SKEncodedImageFormat.Jpeg, 80);
                var jpegTemp = AtomicFiles.TempPathFor(path);
                try
                {
                    await using (var output = new FileStream(jpegTemp, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
                        data.SaveTo(output);
                    AtomicFiles.MoveIntoPlace(jpegTemp, path);
                    try { File.Delete(legacy); } catch { }
                    PruneIfDue();
                    return path;
                }
                finally
                {
                    try { if (File.Exists(jpegTemp)) File.Delete(jpegTemp); } catch { }
                }
            }
        }
        catch (OperationCanceledException) { throw; }
        catch
        {
            try { if (File.Exists(legacy)) File.Delete(legacy); } catch { }
        }
        return await DownloadAndStoreAsync(url, path, cancellationToken);
    }

    private static async Task<string?> DownloadAndStoreAsync(Uri url, string path, CancellationToken cancellationToken)
    {
        await DownloadGate.WaitAsync(cancellationToken);
        var downloadTemp = AtomicFiles.TempPathFor(path);
        var jpegTemp = AtomicFiles.TempPathFor(path);
        try
        {
            if (File.Exists(path)) return path;
            await Http.DownloadToFileAsync(url, downloadTemp, cancellationToken);
            using var bitmap = ColorManagement.DecodeSrgb(downloadTemp, DiskPixel);
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(SKEncodedImageFormat.Jpeg, 80);
            await using (var output = new FileStream(jpegTemp, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
                data.SaveTo(output);
            AtomicFiles.MoveIntoPlace(jpegTemp, path);
            PruneIfDue();
            return path;
        }
        catch (OperationCanceledException) { throw; }
        catch (HttpRateLimitedException) { throw; }
        catch (Exception ex) { throw new SourceException("Thumbnail unavailable: " + ex.Message, ex); }
        finally
        {
            DownloadGate.Release();
            try { if (File.Exists(downloadTemp)) File.Delete(downloadTemp); } catch { }
            try { if (File.Exists(jpegTemp)) File.Delete(jpegTemp); } catch { }
        }
    }

    public static async Task PrefetchAsync(Uri url, CancellationToken cancellationToken)
    {
        if (await EnsureAsync(url, cancellationToken) == null && !url.IsFile) throw new SourceException("Thumbnail unavailable");
    }
}

/// Downloads the bundled masterpiece thumbnails so browsing works without a network connection.
/// Progress is derived from files on disk, so interrupted runs resume where they stopped.
public sealed class OfflinePack
{
    public static OfflinePack Shared { get; } = new();

    private readonly object _gate = new();
    private CancellationTokenSource? _cancel;

    public bool Running { get; private set; }
    public int Done { get; private set; }
    public int Failed { get; private set; }
    public int Total { get; private set; }
    public DateTimeOffset? PausedUntil { get; private set; }
    public event Action? Changed;

    private static Uri[] Urls()
    {
        var seen = new HashSet<string>();
        return Masterpieces.Load().Concat(NatGeoArchive.Shared.Saved).Select(a => a.ThumbUrl ?? a.ImageUrl)
            .Where(u => u != null && seen.Add(u!.ToString())).Cast<Uri>().ToArray();
    }

    public void Refresh() => _ = RefreshAsync();

    private async Task RefreshAsync()
    {
        var (total, done) = await Task.Run(() =>
        {
            var urls = Urls();
            return (urls.Length, urls.Count(ThumbStore.HasCached));
        });
        lock (_gate)
        {
            Total = total;
            Done = done;
        }
        Changed?.Invoke();
    }

    public void Start()
    {
        lock (_gate)
        {
            if (Running) return;
            Running = true;
            Failed = 0;
            _cancel = new CancellationTokenSource();
            _ = RunAsync(_cancel.Token);
        }
        Changed?.Invoke();
    }

    public void Stop()
    {
        lock (_gate)
        {
            _cancel?.Cancel();
            Running = false;
            PausedUntil = null;
        }
        try { SettingsStore.Save(SettingsStore.Load() with { OfflinePackWanted = false }); } catch { }
        Changed?.Invoke();
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        var urls = Urls();
        try
        {
            AtomicFiles.WriteAllText(ThumbStore.OfflineIndex,
                string.Join("\n", urls.Select(u => Path.GetFileName(ThumbStore.PathFor(u)))));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            lock (_gate) { Running = false; Failed = urls.Length; }
            Changed?.Invoke();
            return;
        }
        lock (_gate)
        {
            Total = urls.Length;
            Done = urls.Count(ThumbStore.HasCached);
        }
        Changed?.Invoke();
        var next = 0;
        async Task Worker()
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                int index;
                lock (_gate)
                {
                    if (next >= urls.Length) return;
                    index = next++;
                }
                var url = urls[index];
                var failed = false;
                try
                {
                    if (!ThumbStore.HasCached(url))
                    {
                        while (true)
                        {
                            try
                            {
                                await ThumbStore.PrefetchAsync(url, cancellationToken);
                                break;
                            }
                            catch (HttpRateLimitedException limited)
                            {
                                var until = DateTimeOffset.Now.AddSeconds(limited.RetryAfterSeconds);
                                lock (_gate) PausedUntil = PausedUntil is { } old && old > until ? old : until;
                                Changed?.Invoke();
                                await Task.Delay(TimeSpan.FromSeconds(limited.RetryAfterSeconds), cancellationToken);
                            }
                        }
                        lock (_gate)
                        {
                            Done++;
                            PausedUntil = null;
                        }
                        await Task.Delay(250, cancellationToken);
                    }
                }
                catch (OperationCanceledException) { }
                catch { failed = true; }
                if (failed) lock (_gate) Failed++;
                Changed?.Invoke();
            }
        }

        try { await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => Worker())); }
        catch (OperationCanceledException) { }
        lock (_gate) Running = false;
        // A user stop (or process exit) leaves OfflinePackWanted as the user chose. A run that reaches the end of the
        // list is finished and clears it; an interrupted run keeps it, so the next launch resumes instead of stalling.
        if (!cancellationToken.IsCancellationRequested)
        {
            try { SettingsStore.Save(SettingsStore.Load() with { OfflinePackWanted = false }); } catch { }
        }
        Refresh();
    }
}
