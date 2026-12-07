using System.Runtime.InteropServices;
using EnWallPaper.Core;

namespace EnWallPaper.App;

/// Stateful wallpaper pipeline used by both the tray panel and the main window.
public sealed class WallpaperController
{
    public AppSettings Settings { get; private set; } = SettingsStore.Load();
    public IReadOnlyList<Artwork> Artworks { get; private set; } = [];
    private Artwork? _current;
    public Artwork? Current => _current ?? _history.FirstOrDefault()?.Art;
    private readonly List<HistoryEntry> _history = HistoryStore.Load();
    private DateTime _artworksLoadedDate = DateTime.MinValue;
    private bool _refreshingArtworks;

    public IReadOnlyList<HistoryEntry> History => _history;
    public event Action? ArtworksChanged;

    public async Task<IReadOnlyList<Artwork>> EnsureArtworksAsync(bool refresh = false)
    {
        var dailyExpired = Settings.Source.IsDaily() && _artworksLoadedDate.Date != DateTime.Today;
        var key = ListCache.Key(Settings.Source, SourceRuntime.Options(Settings));
        if (!refresh && Artworks.Count == 0 && key != null && ListCache.Load(key) is { Count: > 0 } cached)
        {
            Artworks = cached;
            _artworksLoadedDate = DateTime.Now;
            _ = RefreshArtworksInBackgroundAsync();
            return Artworks;
        }
        if (Artworks.Count == 0 || refresh || dailyExpired)
        {
            Artworks = await SourceRuntime.LoadCachedThenRefreshAsync(Settings);
            _artworksLoadedDate = DateTime.Now;
            ArtworksChanged?.Invoke();
        }
        return Artworks;
    }

    private async Task RefreshArtworksInBackgroundAsync()
    {
        if (_refreshingArtworks) return;
        _refreshingArtworks = true;
        var settings = Settings;
        try
        {
            var fresh = await SourceRuntime.LoadCachedThenRefreshAsync(settings);
            if (Settings.Source == settings.Source)
            {
                Artworks = fresh;
                _artworksLoadedDate = DateTime.Now;
                ArtworksChanged?.Invoke();
            }
        }
        catch
        {
            // The cached list remains usable when the network or a source is unavailable.
        }
        finally { _refreshingArtworks = false; }
    }

    public async Task<IReadOnlyList<string>> ApplyAsync(Artwork? artwork = null, bool recordHistory = true)
    {
        var daily = Settings.Source.IsDaily() && !(Settings.Source == SourceID.Bing && Settings.BingMonth != null);
        var art = artwork ?? ArtworkPicker.Pick(await EnsureArtworksAsync(refresh: daily), _history, daily);
        using var bitmap = await ImageStore.BitmapAsync(art);
        var pick = Curator.Recommend(art);
        var tone = WindowsIntegration.IsLightTheme() ? WallTone.Light : WallTone.Dark;
        var fixedWall = tone == WallTone.Light ? Settings.LightWall : Settings.DarkWall;
        var style = fixedWall ?? pick.Style.AdaptedTo(tone);
        var light = Settings.Lighting == Lighting.Auto ? pick.Lighting : Settings.Lighting;
        using var wallpaper = new DesktopWallpaper();
        var applied = new List<string>();
        var monitors = MonitorInfo.All();
        var count = wallpaper.GetMonitorDevicePathCount();
        var jobs = new List<(string Monitor, int Width, int Height, double Scale)>();
        for (uint i = 0; i < count; i++)
        {
            var monitor = wallpaper.GetMonitorDevicePathAt(i);
            RECT rect;
            try { rect = wallpaper.GetMonitorRect(monitor); }
            catch (COMException) { continue; }
            if (rect.Right <= rect.Left || rect.Bottom <= rect.Top) continue;
            var width = rect.Right - rect.Left;
            var height = rect.Bottom - rect.Top;
            var scale = MonitorMatcher.ScaleFor(new RectD(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top), monitors.Select(m => (m.Frame, m.Scale)).ToArray());
            jobs.Add((monitor, width, height, scale));
        }
        var options = new ApplyOptions
        {
            Fit = Settings.Fit,
            Style = style,
            Lighting = light,
            Position = Settings.CaptionPosition,
            Language = Settings.CaptionLanguage,
            Scale = Settings.Scale,
        };
        var caption = ArtworkPicker.CaptionFor(art, Settings.CaptionLanguage == CaptionLanguage.Original && art.TitleZh != null ? CaptionLanguage.ZhHans : Settings.CaptionLanguage);
        var renderedFiles = await Task.Run(() =>
        {
            var files = new List<(string Monitor, string File)>();
            foreach (var job in jobs)
            {
                using var rendered = Composer.Render(bitmap, new CanvasSpec(new SizeD(job.Width / job.Scale, job.Height / job.Scale), job.Scale), options, caption);
                files.Add((job.Monitor, Composer.SaveJpeg(rendered, AppPaths.Rendered)));
            }
            return files;
        });
        foreach (var rendered in renderedFiles)
        {
            wallpaper.SetWallpaper(rendered.Monitor, rendered.File);
            applied.Add(rendered.File);
        }
        Composer.PruneRendered(AppPaths.Rendered, applied);
        _current = art;
        if (recordHistory)
        {
            HistoryStore.Add(art);
            _history.Clear();
            _history.AddRange(HistoryStore.Load());
        }
        return applied;
    }


    private static int IndexOf(IReadOnlyList<Artwork> list, string id)
    {
        for (var i = 0; i < list.Count; i++) if (list[i].Id == id) return i;
        return -1;
    }

    public IReadOnlyList<Artwork> UpNext(int count)
    {
        var list = Artworks;
        if (list.Count <= 1) return [];
        var baseIndex = Current is { } current ? IndexOf(list, current.Id) : -1;
        if (baseIndex < -1) baseIndex = -1;
        return Enumerable.Range(1, Math.Min(count, list.Count - 1)).Select(i => list[(baseIndex + i + list.Count) % list.Count]).ToArray();
    }

    public async Task<IReadOnlyList<string>> StepAsync(int delta)
    {
        var list = await EnsureArtworksAsync();
        if (list.Count == 0) return [];
        var baseIndex = Current is { } current ? IndexOf(list, current.Id) : (delta > 0 ? -1 : 0);
        if (baseIndex < 0 && Current != null) baseIndex = delta > 0 ? -1 : 0;
        var index = (baseIndex + delta + list.Count) % list.Count;
        return await ApplyAsync(list[index]);
    }

    public async Task DeleteHistoryAsync(HistoryEntry entry)
    {
        var disk = HistoryStore.Load();
        disk.RemoveAll(h => h.Art.Id == entry.Art.Id && h.AppliedAt == entry.AppliedAt);
        HistoryStore.Save(disk);
        _history.Clear();
        _history.AddRange(disk);
    }

    public Task<IReadOnlyList<string>> ApplyCurrentAsync() => ApplyAsync(Current, recordHistory: false);

    public async Task<IReadOnlyList<string>> PreviousAsync()
    {
        var previous = _history.FirstOrDefault(h => h.Art.Id != Current?.Id)?.Art;
        return await ApplyAsync(previous, recordHistory: previous == null);
    }

    public async Task<string?> SaveOriginalAsync()
    {
        if (Current == null) return null;
        Directory.CreateDirectory(Settings.SaveFolder);
        var bytes = await ImageStore.BytesAsync(Current);
        var name = string.Join("_", (Current.Title + " - " + (Current.Artist ?? Current.Source.ToString())).Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries)).Trim();
        if (name.Length > 100) name = name[..100];
        var ext = Current.ImageUrl.IsFile ? Path.GetExtension(Current.ImageUrl.LocalPath) : ".jpg";
        var path = Path.Combine(Settings.SaveFolder, name + ext);
        for (var n = 2; File.Exists(path); n++) path = Path.Combine(Settings.SaveFolder, $"{name} ({n}){ext}");
        await File.WriteAllBytesAsync(path, bytes);
        return path;
    }

    public async Task ChangeSettingsAsync(AppSettings settings, bool reloadSource = false)
    {
        Settings = settings;
        SettingsStore.Save(settings);
        if (reloadSource) Artworks = [];
        await Task.CompletedTask;
    }
}

internal static class MonitorInfo
{
    public static IReadOnlyList<(string Device, RectD Frame, double Scale)> All()
    {
        var result = new List<(string, RectD, double)>();
        bool Callback(nint hMonitor, nint hdc, nint rect, nint data)
        {
            GetDpiForMonitor(hMonitor, 0, out var x, out _);
            var frame = rect == 0 ? new RectD(0, 0, 0, 0) : Marshal.PtrToStructure<RECT>(rect) is { } r ? new RectD(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top) : new RectD(0, 0, 0, 0);
            result.Add(("", frame, Math.Max(1.0, x / 96.0)));
            return true;
        }
        EnumDisplayMonitors(0, 0, Callback, 0);
        return result;
    }

    private delegate bool MonitorEnumProc(nint hMonitor, nint hdcMonitor, nint lprcMonitor, nint dwData);
    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(nint hdc, nint lprcClip, MonitorEnumProc lpfnEnum, nint dwData);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(nint hmonitor, int dpiType, out uint dpiX, out uint dpiY);
}

internal sealed class DesktopWallpaper : IDisposable
{
    private readonly IDesktopWallpaper _com = (IDesktopWallpaper)new DesktopWallpaperClass();

    public void SetWallpaper(string monitorId, string path) => _com.SetWallpaper(monitorId, path);
    public string GetMonitorDevicePathAt(uint index) => _com.GetMonitorDevicePathAt(index);
    public uint GetMonitorDevicePathCount() => _com.GetMonitorDevicePathCount();
    public RECT GetMonitorRect(string monitorId) => _com.GetMonitorRect(monitorId);

    public void Dispose()
    {
        if (Marshal.IsComObject(_com)) Marshal.ReleaseComObject(_com);
    }
}

[ComImport, Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")]
internal class DesktopWallpaperClass { }

[ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IDesktopWallpaper
{
    void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitorID, [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);
    [return: MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitorID);
    [return: MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint monitorIndex);
    uint GetMonitorDevicePathCount();
    RECT GetMonitorRect([MarshalAs(UnmanagedType.LPWStr)] string monitorID);
    void SetPosition(DesktopWallpaperPosition position);
    DesktopWallpaperPosition GetPosition();
    void SetSlideshow(IntPtr items);
    IntPtr GetSlideshow();
    void SetSlideshowOptions(DesktopSlideshowOptions options, uint slideshowTick);
    void GetSlideshowOptions(out DesktopSlideshowOptions options, out uint slideshowTick);
    void AdvanceSlideshow([MarshalAs(UnmanagedType.LPWStr)] string monitorID, DesktopSlideshowDirection direction);
    DesktopSlideshowState GetStatus();
    void Enable([MarshalAs(UnmanagedType.Bool)] bool enable);
}

[StructLayout(LayoutKind.Sequential)]
internal struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
internal enum DesktopWallpaperPosition { Center, Tile, Stretch, Fit, Fill, Span }
[StructLayout(LayoutKind.Sequential)]
internal struct DesktopSlideshowOptions { public uint Flags; public uint Shuffle; }
internal enum DesktopSlideshowDirection { Forward, Backward }
internal enum DesktopSlideshowState { Enabled = 1, Slideshow = 2, DisabledByRemoteSession = 4 }
