using System.Runtime.InteropServices;
using EnWallPaper.Core;

namespace EnWallPaper.App;

public sealed record DisplayTarget(string Id, string Name, int Width, int Height, double Scale, double TopInset, double BottomInset);

/// Stateful wallpaper pipeline used by both the tray panel and the main window.
public sealed class WallpaperController
{
    internal WallTone Tone => Settings.ToneOverride ?? (WindowsIntegration.IsLightTheme() ? WallTone.Light : WallTone.Dark);
    public AppSettings Settings { get; private set; } = SettingsStore.Load();
    public IReadOnlyList<Artwork> Artworks { get; private set; } = [];
    public HashSet<string> UserQids { get; private set; } = [];
    private Artwork? _current;
    private readonly List<HistoryEntry> _history = HistoryStore.Load();
    private readonly Dictionary<string, HungEntry> _hung = HungStore.Load();
    private DateTime _artworksLoadedDate = DateTime.MinValue;
    private int? _refreshingVersion;

    public IReadOnlyList<HistoryEntry> History => _history;
    public IReadOnlyDictionary<string, HungEntry> Hung => _hung;
    public event Action? ArtworksChanged;
    public event Action? CurrentChanged;
    public event Action? TargetChanged;
    private int _catalogChangeVersion;
    private FileSystemWatcher? _catalogWatcher;

    public WallpaperController()
    {
        try
        {
            Directory.CreateDirectory(UserCatalog.DirectoryPath);
            _catalogWatcher = new FileSystemWatcher(UserCatalog.DirectoryPath, "*.json")
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
                IncludeSubdirectories = false,
                EnableRaisingEvents = true,
            };
            _catalogWatcher.Created += CatalogFileChanged;
            _catalogWatcher.Changed += CatalogFileChanged;
            _catalogWatcher.Deleted += CatalogFileChanged;
            _catalogWatcher.Renamed += CatalogFileChanged;
        }
        catch { }
    }

    private void CatalogFileChanged(object sender, FileSystemEventArgs e)
    {
        var version = Interlocked.Increment(ref _catalogChangeVersion);
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(1500);
                if (version != _catalogChangeVersion || Settings.Source != SourceID.Masterpieces) return;
                await EnsureArtworksAsync(refresh: true);
            }
            catch { }
        });
    }

    public static string QidOf(Artwork art) => art.Id.StartsWith("wd:", StringComparison.Ordinal) ? art.Id[3..] : art.Id;

    public async Task RemoveUserWorkAsync(Artwork art)
    {
        UserCatalog.Remove([QidOf(art)]);
        await EnsureArtworksAsync(refresh: true);
    }

    public Artwork? Current
    {
        get
        {
            if (Settings.TargetMonitorId is { } target)
                return _hung.TryGetValue(target, out var hung) ? hung.Art : null;
            return _current ?? _history.FirstOrDefault()?.Art;
        }
    }

    public IReadOnlyList<DisplayTarget> GetDisplays()
    {
        using var wallpaper = new DesktopWallpaper();
        return EnumerateDisplays(wallpaper);
    }

    public bool HasConnectedTarget => TargetDisplays(GetDisplays()).Count > 0;

    public string DisplayName(string? id)
    {
        if (id == null) return L10n.T("allScreens");
        var connected = GetDisplays().FirstOrDefault(d => d.Id == id);
        if (connected != null) return connected.Name;
        return (Settings.TargetMonitorName ?? "?") + (L10n.T("notConnected"));
    }

    private List<DisplayTarget> TargetDisplays(IReadOnlyList<DisplayTarget> displays) =>
        displays.Where(d => Settings.TargetMonitorId == null || d.Id == Settings.TargetMonitorId).ToList();

    private static List<DisplayTarget> EnumerateDisplays(DesktopWallpaper wallpaper)
    {
        var displays = new List<DisplayTarget>();
        var count = wallpaper.GetMonitorDevicePathCount();
        for (uint i = 0; i < count; i++)
        {
            var monitor = wallpaper.GetMonitorDevicePathAt(i);
            RECT rect;
            try { rect = wallpaper.GetMonitorRect(monitor); }
            catch (COMException) { continue; }
            if (rect.Right <= rect.Left || rect.Bottom <= rect.Top) continue;
            var width = rect.Right - rect.Left;
            var height = rect.Bottom - rect.Top;
            var monitorHandle = MonitorInfo.MonitorFromRectangle(rect);
            var scale = MonitorInfo.ScaleFor(monitorHandle);
            var work = MonitorInfo.WorkArea(monitorHandle);
            var insets = MonitorMatcher.WorkAreaInsets(new RectD(rect.Left, rect.Top, width, height),
                new RectD(work.Left, work.Top, work.Right - work.Left, work.Bottom - work.Top), scale);
            var device = MonitorInfo.DeviceName(monitorHandle).Replace(@"\\.\", "");
            displays.Add(new DisplayTarget(monitor, $"{device} · {width}×{height}", width, height, scale, insets.Top, insets.Bottom));
        }
        return displays;
    }

    private void RefreshUserQids()
    {
        UserQids = Settings.Source == SourceID.Masterpieces ? Masterpieces.LoadWithUserQIDs().UserQids : [];
    }

    private int _sourceVersion;

    public async Task<IReadOnlyList<Artwork>> EnsureArtworksAsync(bool refresh = false)
    {
        var version = _sourceVersion;
        var dailyExpired = Settings.Source.IsDaily() && _artworksLoadedDate.Date != DateTime.Today;
        var key = ListCache.Key(Settings.Source, SourceRuntime.Options(Settings));
        if (!refresh && Artworks.Count == 0 && key != null && await Task.Run(() => ListCache.Load(key)) is { Count: > 0 } cached)
        {
            if (version != _sourceVersion) return Artworks;
            Artworks = Settings.Source == SourceID.NatGeo ? NatGeoArchive.Shared.Include(cached) : cached;
            _artworksLoadedDate = DateTime.Now;
            _ = RefreshArtworksInBackgroundAsync();
            return Artworks;
        }
        if (Artworks.Count == 0 || refresh || dailyExpired)
        {
            var loaded = await SourceRuntime.LoadCachedThenRefreshAsync(Settings);
            if (version != _sourceVersion) return Artworks;
            Artworks = loaded;
            RefreshUserQids();
            _artworksLoadedDate = DateTime.Now;
            ArtworksChanged?.Invoke();
        }
        return Artworks;
    }

    internal async Task CollectArchiveAsync()
    {
        var archive = NatGeoArchive.Shared;
        var before = archive.Saved.Count;
        await archive.GrowAsync();
        if (before == archive.Saved.Count) return;
        OfflinePack.Shared.Refresh();
        if (Settings.Source != SourceID.NatGeo || Artworks.Count == 0) return;
        Artworks = archive.Include(Artworks);
        ArtworksChanged?.Invoke();
    }

    private async Task RefreshArtworksInBackgroundAsync()
    {
        var version = _sourceVersion;
        if (_refreshingVersion == version) return;
        _refreshingVersion = version;
        var settings = Settings;
        try
        {
            var fresh = await SourceRuntime.LoadCachedThenRefreshAsync(settings);
            if (version == _sourceVersion)
            {
                Artworks = fresh;
                RefreshUserQids();
                _artworksLoadedDate = DateTime.Now;
                ArtworksChanged?.Invoke();
            }
        }
        catch
        {
            // The cached list remains usable when the network or a source is unavailable.
        }
        finally { if (_refreshingVersion == version) _refreshingVersion = null; }
    }

    public async Task<IReadOnlyList<string>> ApplyAsync(Artwork? artwork = null, bool recordHistory = true)
    {
        var daily = Settings.Source.IsDaily() && !(Settings.Source == SourceID.Bing && Settings.BingMonth != null);
        var art = artwork ?? ArtworkPicker.Pick(await EnsureArtworksAsync(refresh: daily), _history, daily);
        using var wallpaper = new DesktopWallpaper();
        var displays = EnumerateDisplays(wallpaper);
        var targets = TargetDisplays(displays);
        if (targets.Count == 0) return [];
        var applied = await HangAsync(art, targets, displays, wallpaper, recordHistory);
        if (applied.Count > 0)
        {
            _current = art;
            CurrentChanged?.Invoke();
        }
        return applied;
    }

    private async Task<IReadOnlyList<string>> HangAsync(Artwork art, IReadOnlyList<DisplayTarget> targets,
        IReadOnlyList<DisplayTarget> connected, DesktopWallpaper wallpaper, bool recordHistory)
    {
        // The source only needs enough pixels for the largest target screen. Museum scans can be far larger than
        // any display; decoding them fully first is the pathological 10-100x case this bound removes.
        var largestOutput = targets.Select(d => Math.Max(d.Width, d.Height)).DefaultIfEmpty(2048).Max();
        using var bitmap = await ImageStore.BitmapAsync(art, maxPixel: largestOutput);
        var pick = Curator.Recommend(art);
        var tone = Tone;
        var fixedWall = tone == WallTone.Light ? Settings.LightWall : Settings.DarkWall;
        var finish = fixedWall != null && Settings.Finish == WallFinish.Recommended ? WallFinish.Original : Settings.Finish;
        var scene = Curator.Edition(art, tone);
        var style = fixedWall ?? scene?.Style ?? pick.Style.AdaptedTo(tone);
        var light = Settings.Lighting;
        if (light == Lighting.Auto)
        {
            light = finish switch
            {
                WallFinish.Damask => Lighting.PictureLight,
                WallFinish.Travertine => Lighting.Vault,
                _ => fixedWall is null ? scene?.Lighting ?? pick.Lighting : pick.Lighting,
            };
        }
        if (scene?.Section is { } custom)
        {
            if (finish != WallFinish.Recommended) scene = null;
            else if (Settings.Lighting != Lighting.Auto) scene = scene with { Section = custom with { Beams = [] } };
        }
        var options = new ApplyOptions
        {
            Fit = Settings.Fit,
            Style = style,
            Finish = finish,
            Hanging = finish is WallFinish.Recommended or WallFinish.Bleed ? scene : null,
            Lighting = light,
            Position = Settings.CaptionPosition,
            Language = Settings.CaptionLanguage,
            Scale = Settings.Scale,
        };
        var caption = ArtworkPicker.CaptionFor(art, Settings.CaptionLanguage);
        var renderedFiles = await Task.Run(() =>
        {
            var files = new List<(string Monitor, string File)>();
            foreach (var display in targets)
            {
                using var rendered = Composer.Render(bitmap, new CanvasSpec(new SizeD(display.Width / display.Scale, display.Height / display.Scale), display.Scale, display.TopInset, display.BottomInset), options, caption);
                files.Add((display.Id, Composer.SaveJpeg(rendered, AppPaths.Rendered)));
            }
            return files;
        });
        var applied = new List<string>();
        foreach (var rendered in renderedFiles)
        {
            wallpaper.SetWallpaper(rendered.Monitor, rendered.File);
            applied.Add(rendered.File);
            _hung[rendered.Monitor] = new HungEntry(art, rendered.File, DateTimeOffset.Now);
        }
        HungStore.Save(_hung);
        Composer.PruneRendered(AppPaths.Rendered, RenderedFilesInUse(wallpaper, connected));
        if (recordHistory)
        {
            HistoryStore.Add(art);
            _history.Clear();
            _history.AddRange(HistoryStore.Load());
        }
        return applied;
    }

    private List<string> RenderedFilesInUse(DesktopWallpaper wallpaper, IReadOnlyList<DisplayTarget> connected)
    {
        var files = new List<string>();
        foreach (var display in connected)
        {
            try
            {
                var path = wallpaper.GetWallpaper(display.Id);
                if (!string.IsNullOrWhiteSpace(path) && Path.GetFullPath(path).StartsWith(Path.GetFullPath(AppPaths.Rendered), StringComparison.OrdinalIgnoreCase)) files.Add(path);
            }
            catch (COMException) { }
        }
        return files.Distinct().ToList();
    }

    /// Re-renders the selected screens, each with the work already hanging on it, after picture settings change.
    public async Task<IReadOnlyList<string>> RedrawTargetedAsync()
    {
        using var wallpaper = new DesktopWallpaper();
        var connected = EnumerateDisplays(wallpaper);
        var targets = TargetDisplays(connected);
        var works = targets
            .Select(d => (Display: d, Art: _hung.TryGetValue(d.Id, out var hung) ? hung.Art : Settings.TargetMonitorId == null ? Current : null))
            .Where(x => x.Art != null)
            .GroupBy(x => x.Art!.Id)
            .ToArray();
        var applied = new List<string>();
        foreach (var group in works)
        {
            var art = group.First().Art!;
            var displays = group.Select(x => x.Display).ToArray();
            applied.AddRange(await HangAsync(art, displays, connected, wallpaper, recordHistory: false));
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

    public Task<IReadOnlyList<string>> ApplyCurrentAsync() => RedrawTargetedAsync();

    public async Task<IReadOnlyList<string>> PreviousAsync()
    {
        var previous = _history.FirstOrDefault(h => h.Art.Id != Current?.Id)?.Art;
        return await ApplyAsync(previous, recordHistory: previous == null);
    }

    public async Task<IReadOnlyList<string>> RefreshArtworkAsync(Artwork fresh)
    {
        var showing = _hung.Where(x => x.Value.Art.Id == fresh.Id).Select(x => x.Key).ToHashSet();
        foreach (var id in showing) _hung[id] = _hung[id] with { Art = fresh };
        if (_current?.Id == fresh.Id) _current = fresh;
        var history = HistoryStore.Load();
        var historyChanged = false;
        for (var i = 0; i < history.Count; i++)
            if (history[i].Art.Id == fresh.Id)
            {
                history[i] = history[i] with { Art = fresh };
                historyChanged = true;
            }
        if (historyChanged)
        {
            HistoryStore.Save(history);
            _history.Clear();
            _history.AddRange(history);
        }

        using var wallpaper = new DesktopWallpaper();
        var connected = EnumerateDisplays(wallpaper);
        var targets = showing.Count == 0 && _current?.Id == fresh.Id
            ? TargetDisplays(connected).ToArray()
            : connected.Where(d => showing.Contains(d.Id)).ToArray();
        var applied = targets.Length == 0
            ? []
            : await HangAsync(fresh, targets, connected, wallpaper, recordHistory: false);
        if (showing.Count > 0) HungStore.Save(_hung);
        CurrentChanged?.Invoke();
        return applied;
    }

    public async Task<string?> SaveOriginalAsync()
    {
        var art = Settings.TargetMonitorId is { } target
            ? _hung.TryGetValue(target, out var hung) ? hung.Art : null
            : Current;
        if (art == null) return null;
        Directory.CreateDirectory(Settings.SaveFolder);
        var bytes = await ImageStore.BytesAsync(art);
        var name = string.Join("_", (art.Title + " - " + (art.Artist ?? art.Source.ToString())).Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries)).Trim();
        if (name.Length > 100) name = name[..100];
        var ext = art.ImageUrl.IsFile ? Path.GetExtension(art.ImageUrl.LocalPath) : ".jpg";
        var path = Path.Combine(Settings.SaveFolder, name + ext);
        for (var n = 2; File.Exists(path); n++) path = Path.Combine(Settings.SaveFolder, $"{name} ({n}){ext}");
        await AtomicFiles.WriteAllBytesAsync(path, bytes);
        return path;
    }

    public async Task ChangeSettingsAsync(AppSettings settings, bool reloadSource = false)
    {
        var targetChanged = settings.TargetMonitorId != Settings.TargetMonitorId;
        if (targetChanged && settings.TargetMonitorId != null)
        {
            var connected = GetDisplays().FirstOrDefault(d => d.Id == settings.TargetMonitorId);
            if (connected != null) settings = settings with { TargetMonitorName = connected.Name };
        }
        // UpdateCenter and OfflinePack write a few operational fields directly. Merge those from disk before saving a
        // settings object built from this controller's older snapshot; otherwise toggling an unrelated setting can erase
        // a successful update-check timestamp or the offline pack's resume state.
        var persisted = SettingsStore.Load();
        if (settings.OfflinePackWanted == Settings.OfflinePackWanted)
            settings = settings with { OfflinePackWanted = persisted.OfflinePackWanted };
        settings = settings with { LastUpdateCheckAt = persisted.LastUpdateCheckAt };
        Settings = settings;
        SettingsStore.Save(settings);
        if (reloadSource)
        {
            _sourceVersion++;
            _artworksLoadedDate = DateTime.MinValue;
            Artworks = [];
        }
        if (targetChanged)
        {
            TargetChanged?.Invoke();
            CurrentChanged?.Invoke();
        }
        await Task.CompletedTask;
    }

    public IReadOnlyList<string> RenderedFilesInUse()
    {
        using var wallpaper = new DesktopWallpaper();
        return RenderedFilesInUse(wallpaper, EnumerateDisplays(wallpaper));
    }
}

internal static class MonitorInfo
{
    public static nint MonitorFromRectangle(RECT rect) => MonitorFromRect(ref rect, 2);

    public static double ScaleFor(nint monitor)
    {
        GetDpiForMonitor(monitor, 0, out var x, out _);
        return Math.Max(1.0, x / 96.0);
    }

    public static RECT WorkArea(nint monitor)
    {
        var info = new MONITORINFOEX { Size = Marshal.SizeOf<MONITORINFOEX>() };
        GetMonitorInfo(monitor, ref info);
        return info.Work;
    }

    public static string DeviceName(nint monitor)
    {
        var info = new MONITORINFOEX { Size = Marshal.SizeOf<MONITORINFOEX>() };
        GetMonitorInfo(monitor, ref info);
        return info.DeviceName;
    }

    [DllImport("user32.dll")] private static extern nint MonitorFromRect(ref RECT lprc, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(nint hMonitor, ref MONITORINFOEX info);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(nint hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFOEX
    {
        public int Size;
        public RECT Monitor;
        public RECT Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
    }
}

internal sealed class DesktopWallpaper : IDisposable
{
    private readonly IDesktopWallpaper _com = (IDesktopWallpaper)new DesktopWallpaperClass();

    public void SetWallpaper(string monitorId, string path) => _com.SetWallpaper(monitorId, path);
    public string GetWallpaper(string monitorId) => _com.GetWallpaper(monitorId);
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
