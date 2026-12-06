using System.Runtime.InteropServices;
using EnWallPaper.Core;
using SkiaSharp;

namespace EnWallPaper.App;

internal static class WindowsWallpaper
{
    public static async Task<IReadOnlyList<string>> ApplyMasterpieceAsync()
    {
        var list = Masterpieces.Load();
        var art = list[Random.Shared.Next(list.Count)];
        using var bitmap = await ImageStore.BitmapAsync(art);
        var pick = Curator.Recommend(art);
        using var wallpaper = new DesktopWallpaper();
        var applied = new List<string>();
        var count = wallpaper.GetMonitorDevicePathCount();
        for (uint i = 0; i < count; i++)
        {
            var monitor = wallpaper.GetMonitorDevicePathAt(i);
            var rect = wallpaper.GetMonitorRect(monitor);
            var width = Math.Max(1, rect.Right - rect.Left);
            var height = Math.Max(1, rect.Bottom - rect.Top);
            // RECT here is already in pixels. Scale 1 is correct at 100% DPI; per-monitor DPI scaling is refined with the full settings work.
            using var rendered = Composer.Render(bitmap, new CanvasSpec(new SizeD(width, height), 1),
                new ApplyOptions { Fit = FitMode.Matte, Style = pick.Style, Lighting = pick.Lighting, Position = CaptionPosition.BottomRight }, CaptionFor(art));
            var file = Composer.SaveJpeg(rendered, AppPaths.Rendered);
            wallpaper.SetWallpaper(monitor, file);
            applied.Add(file);
        }
        return applied;
    }

    private static Caption CaptionFor(Artwork a)
    {
        var zh = a.TitleZh != null;
        return new Caption(zh ? a.ArtistZh ?? a.Artist : a.Artist, zh ? a.TitleZh! : a.Title, a.Date, a.Summary, a.Credit);
    }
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

[ComImport, Guid("C2CF3110-460E-4FC1-9D85-8A4C0C9DE335")]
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
