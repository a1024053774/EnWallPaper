using EnWallPaper.Core;

namespace EnWallPaper.Core.Tests;

public class StorageTests
{
    [Fact]
    public void RenderedPruneKeepsCurrentSetAndFourNewestOthers()
    {
        var dir = Path.Combine(Path.GetTempPath(), "enwallpaper-render-test-" + Guid.NewGuid());
        Directory.CreateDirectory(dir);
        try
        {
            var files = Enumerable.Range(0, 20).Select(i =>
            {
                var f = Path.Combine(dir, $"wall-{i}.jpg");
                File.WriteAllText(f, "x");
                File.SetLastWriteTimeUtc(f, DateTime.UnixEpoch.AddMinutes(i));
                return f;
            }).ToArray();
            Composer.PruneRendered(dir, [files[19]]);
            var left = Directory.GetFiles(dir).Select(Path.GetFileName).OrderBy(x => x).ToArray();
            Assert.Equal(5, left.Length);
            Assert.Contains("wall-19.jpg", left);
            Assert.Contains("wall-18.jpg", left);
            Assert.Contains("wall-17.jpg", left);
            Assert.Contains("wall-16.jpg", left);
            Assert.Contains("wall-15.jpg", left);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void HungEntriesRoundTripWithStableMonitorKeys()
    {
        var dir = Path.Combine(Path.GetTempPath(), "enwallpaper-hung-test-" + Guid.NewGuid());
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "hung.json");
            var art = new Artwork { Id = "masterpieces:test", Source = SourceID.Masterpieces, Title = "Test", ImageUrl = new Uri("https://example.com/a.jpg") };
            HungStore.Save(new Dictionary<string, HungEntry> { ["stable-monitor"] = new(art, "wall.jpg", DateTimeOffset.UnixEpoch) }, path);
            var loaded = HungStore.Load(path);
            Assert.True(loaded.ContainsKey("stable-monitor"));
            Assert.Equal("masterpieces:test", loaded["stable-monitor"].Art.Id);
            Assert.Equal("wall.jpg", loaded["stable-monitor"].RenderedFile);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void RenderedPruneKeepsEveryCurrentMonitorFile()
    {
        var dir = Path.Combine(Path.GetTempPath(), "enwallpaper-render-test-" + Guid.NewGuid());
        Directory.CreateDirectory(dir);
        try
        {
            var files = Enumerable.Range(0, 10).Select(i =>
            {
                var f = Path.Combine(dir, $"wall-{i}.jpg");
                File.WriteAllText(f, "x");
                File.SetLastWriteTimeUtc(f, DateTime.UnixEpoch.AddMinutes(i));
                return f;
            }).ToArray();
            Composer.PruneRendered(dir, [files[0], files[9]]);
            Assert.True(File.Exists(files[0]));
            Assert.True(File.Exists(files[9]));
        }
        finally { Directory.Delete(dir, true); }
    }
}

public class MonitorMatcherTests
{
    [Fact]
    public void MonitorScaleIsMatchedByRectangleNotEnumerationOrder()
    {
        var left = new RectD(0, 0, 1920, 1080);
        var right = new RectD(1920, 0, 2560, 1440);
        var monitors = new[] { (right, 1.0), (left, 1.5) };
        Assert.Equal(1.5, MonitorMatcher.ScaleFor(left, monitors));
        Assert.Equal(1.0, MonitorMatcher.ScaleFor(right, monitors));
    }

    [Fact]
    public void DisconnectedWallpaperPathDoesNotShiftFollowingMonitors()
    {
        var first = new RectD(0, 0, 1920, 1080);
        var second = new RectD(1920, 0, 2560, 1440);
        var monitors = new[] { (second, 1.0), (first, 1.5) };
        var jobs = new[] { new RectD(99999, 0, 1, 1), first, second };
        Assert.Equal(1.0, MonitorMatcher.ScaleFor(jobs[0], monitors));
        Assert.Equal(1.5, MonitorMatcher.ScaleFor(jobs[1], monitors));
        Assert.Equal(1.0, MonitorMatcher.ScaleFor(jobs[2], monitors));
    }
}

public class JsonFileStoreTests
{
    [Fact]
    public void CorruptSettingsAreBackedUpInsteadOfSilentlyOverwritten()
    {
        var dir = Path.Combine(Path.GetTempPath(), "enwallpaper-store-test-" + Guid.NewGuid());
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "settings.json");
            const string corrupt = "{ truncated";
            File.WriteAllText(path, corrupt);
            var loaded = SettingsStore.Load(path);
            Assert.NotNull(loaded);
            Assert.False(File.Exists(path));
            var backup = Assert.Single(Directory.GetFiles(dir, "*.corrupt-*"));
            Assert.Equal(corrupt, File.ReadAllText(backup));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void AtomicSaveLeavesCompleteJsonAfterReplacement()
    {
        var dir = Path.Combine(Path.GetTempPath(), "enwallpaper-store-test-" + Guid.NewGuid());
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "settings.json");
            SettingsStore.Save(new AppSettings { Scale = .8 }, path);
            SettingsStore.Save(new AppSettings { Scale = 1.1 }, path);
            Assert.Equal(1.1, SettingsStore.Load(path).Scale);
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally { Directory.Delete(dir, true); }
    }
}

public class WorkAreaInsetsTests
{
    [Fact]
    public void BottomTaskbarProducesBottomInsetWithoutCoveringLabel()
    {
        var frame = new RectD(0, 0, 1920, 1080);
        var work = new RectD(0, 0, 1920, 1032);
        var (top, bottom) = MonitorMatcher.WorkAreaInsets(frame, work, 1);
        Assert.Equal(28, top);
        Assert.Equal(48, bottom);
    }

    [Fact]
    public void HiddenTaskbarUsesMinimumInsets()
    {
        var frame = new RectD(0, 0, 1920, 1080);
        var (top, bottom) = MonitorMatcher.WorkAreaInsets(frame, frame, 1);
        Assert.Equal(28, top);
        Assert.Equal(24, bottom);
    }

    [Fact]
    public void TopAndSideTaskbarsUsePhysicalInsetsAdjustedForDpi()
    {
        var frame = new RectD(0, 0, 2560, 1440);
        var topBar = MonitorMatcher.WorkAreaInsets(frame, new RectD(0, 96, 2560, 1440), 1.5);
        Assert.Equal(64, topBar.Top);
        var sideBar = MonitorMatcher.WorkAreaInsets(frame, new RectD(96, 0, 2560, 1440), 1.5);
        Assert.Equal(28, sideBar.Top);
        Assert.Equal(24, sideBar.Bottom);
    }
}
