using System.Security.Cryptography;

namespace EnWallPaper.Core;

public static class ThumbStore
{
    public static string PathFor(Uri url)
    {
        var hash = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(url.ToString())))[..16];
        return Path.Combine(AppPaths.Thumbs, hash + ".img");
    }

    public static Uri? Cached(Uri? url)
    {
        if (url == null) return null;
        if (url.IsFile) return url;
        var path = PathFor(url);
        return File.Exists(path) ? new Uri(path) : null;
    }

    public static async Task PrefetchAsync(Uri url, CancellationToken cancellationToken)
    {
        if (url.IsFile) return;
        var path = PathFor(url);
        if (File.Exists(path)) return;
        var bytes = await Http.BytesAsync(url, cancellationToken);
        Directory.CreateDirectory(AppPaths.Thumbs);
        var temp = path + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(temp, bytes, cancellationToken);
            File.Move(temp, path, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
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
    public event Action? Changed;

    private static Uri[] Urls()
    {
        var seen = new HashSet<string>();
        return Masterpieces.Load().Select(a => a.ThumbUrl ?? a.ImageUrl)
            .Where(u => u != null && seen.Add(u!.ToString())).Cast<Uri>().ToArray();
    }

    public void Refresh()
    {
        var urls = Urls();
        Total = urls.Length;
        Done = urls.Count(u => u.IsFile || File.Exists(ThumbStore.PathFor(u)));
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
        }
        Changed?.Invoke();
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        var urls = Urls();
        Total = urls.Length;
        Done = urls.Count(u => u.IsFile || File.Exists(ThumbStore.PathFor(u)));
        Changed?.Invoke();
        using var semaphore = new SemaphoreSlim(3);
        var workers = urls.Select(async url =>
        {
            await semaphore.WaitAsync(cancellationToken);
            try
            {
                if (!url.IsFile && !File.Exists(ThumbStore.PathFor(url)))
                {
                    await ThumbStore.PrefetchAsync(url, cancellationToken);
                    lock (_gate) Done++;
                    await Task.Delay(250, cancellationToken);
                }
            }
            catch (OperationCanceledException) { }
            catch { lock (_gate) Failed++; }
            finally
            {
                semaphore.Release();
                Changed?.Invoke();
            }
        }).ToArray();
        try { await Task.WhenAll(workers); }
        catch (OperationCanceledException) { }
        lock (_gate)
        {
            Running = false;
            SettingsStore.Save(SettingsStore.Load() with { OfflinePackWanted = false });
        }
        Refresh();
    }
}
