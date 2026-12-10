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

public class UserCatalogTests
{
    private static Masterpieces.Work Work(string id, string title) => new()
    {
        Id = id,
        Title = title,
        Artist = "Test Painter",
        Year = 1900,
        Image = "https://commons.wikimedia.org/wiki/Special:FilePath/test.jpg",
        Movement = "Impressionism",
        Genre = "landscape",
    };

    private static string TempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "enwallpaper-catalog-test-" + Guid.NewGuid());
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Fact]
    public void UserCatalogMergesAndMarksOnlyGenuinelyAddedQids()
    {
        var dir = TempDir();
        try
        {
            var bundled = Masterpieces.BundledWorks()[0];
            var added = Work("Q99999999", "User Added Test");
            var json = $$"""
{"built":"2026-12-09","works":[{{System.Text.Json.JsonSerializer.Serialize(bundled)}},{{System.Text.Json.JsonSerializer.Serialize(added)}}]}
""";
            File.WriteAllText(Path.Combine(dir, "user-added.json"), json);
            var (arts, userQids) = Masterpieces.LoadWithUserQIDs(dir);
            Assert.Contains(userQids, q => q == added.Id);
            Assert.DoesNotContain(userQids, q => q == bundled.Id);
            Assert.Single(arts, a => a.Id == "wd:" + added.Id);
            Assert.Single(arts, a => a.Id == "wd:" + bundled.Id);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void AddPreservesUnknownFieldsAndRefusesDuplicates()
    {
        var dir = TempDir();
        try
        {
            File.WriteAllText(Path.Combine(dir, "user-added.json"), """{"built":"old","works":[],"futureRoot":{"keep":true}}""");
            var work = Work("Q99999998", "Preserve Test");
            var first = UserCatalog.Add([work], "2026-12-09", dir);
            Assert.Equal(1, first.Added);
            var raw = File.ReadAllText(Path.Combine(dir, "user-added.json"));
            Assert.Contains("futureRoot", raw);
            var second = UserCatalog.Add([work], "2026-12-09", dir);
            Assert.Equal(0, second.Added);
            Assert.Contains(work.Id, second.Duplicates);
            Assert.Single(UserCatalog.Works(dir));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void MalformedManagedFileIsNotOverwritten()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "user-added.json");
            const string corrupt = "{ broken user data";
            File.WriteAllText(path, corrupt);
            Assert.ThrowsAny<Exception>(() => UserCatalog.Add([Work("Q99999997", "Must Not Write")], "2026-12-09", dir));
            Assert.Equal(corrupt, File.ReadAllText(path));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void ConcurrentAddsDoNotOverwriteEachOther()
    {
        var dir = TempDir();
        try
        {
            var a = Work("Q99999996", "Concurrent A");
            var b = Work("Q99999995", "Concurrent B");
            Parallel.Invoke(
                () => UserCatalog.Add([a], "2026-12-09", dir),
                () => UserCatalog.Add([b], "2026-12-09", dir));
            var ids = UserCatalog.Works(dir).Select(w => w.Id).ToHashSet();
            Assert.Contains(a.Id, ids);
            Assert.Contains(b.Id, ids);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void RemoveValidatesAllFilesBeforeRewritingAny()
    {
        var dir = TempDir();
        try
        {
            var target = Work("Q99999994", "Remove Me");
            var good = Path.Combine(dir, "user-added.json");
            var corrupt = Path.Combine(dir, "zz-corrupt.json");
            UserCatalog.Add([target], "2026-12-09", dir);
            var before = File.ReadAllText(good);
            File.WriteAllText(corrupt, "{ broken");
            Assert.ThrowsAny<Exception>(() => UserCatalog.Remove([target.Id], dir));
            Assert.Equal(before, File.ReadAllText(good));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void NullWorkEntryDoesNotBlockBundledCatalogue()
    {
        var dir = TempDir();
        try
        {
            File.WriteAllText(Path.Combine(dir, "bad.json"), """{"built":"2026-12-09","works":[null]}""");
            var (arts, userQids) = Masterpieces.LoadWithUserQIDs(dir);
            Assert.NotEmpty(arts);
            Assert.Empty(userQids);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void UppercaseWorksArrayIsCanonicalizedForAddAndRemove()
    {
        var dir = TempDir();
        try
        {
            var old = Work("Q99999993", "Uppercase Existing");
            var writeOptions = new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase };
            var root = new System.Text.Json.Nodes.JsonObject
            {
                ["built"] = "old",
                ["Works"] = new System.Text.Json.Nodes.JsonArray(System.Text.Json.JsonSerializer.SerializeToNode(old, writeOptions)),
            };
            File.WriteAllText(Path.Combine(dir, "user-added.json"), root.ToJsonString());
            Assert.Single(UserCatalog.Works(dir), w => w.Id == old.Id);

            var added = Work("Q99999992", "Uppercase Added");
            Assert.Equal(1, UserCatalog.Add([added], "2026-12-09", dir).Added);
            var rewritten = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(dir, "user-added.json")))!.AsObject();
            Assert.False(rewritten.ContainsKey("Works"));
            var works = rewritten["works"]!.AsArray();
            Assert.Equal(2, works.Count);
            Assert.Equal(1, UserCatalog.Remove([old.Id], dir));
            Assert.DoesNotContain(UserCatalog.Works(dir), w => w.Id == old.Id);
            Assert.Single(UserCatalog.Works(dir), w => w.Id == added.Id);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void EmptyTitleEntryDoesNotHideValidWorksInSameFile()
    {
        var dir = TempDir();
        try
        {
            var valid = Work("Q99999991", "Still Visible");
            var empty = Work("Q99999990", "");
            var writeOptions = new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase };
            var root = new System.Text.Json.Nodes.JsonObject
            {
                ["built"] = "2026-12-09",
                ["works"] = new System.Text.Json.Nodes.JsonArray(
                    System.Text.Json.JsonSerializer.SerializeToNode(valid, writeOptions),
                    System.Text.Json.JsonSerializer.SerializeToNode(empty, writeOptions)),
            };
            File.WriteAllText(Path.Combine(dir, "user-added.json"), root.ToJsonString());
            var (arts, userQids) = Masterpieces.LoadWithUserQIDs(dir);
            Assert.Contains(userQids, q => q == valid.Id);
            Assert.Single(arts, a => a.Id == "wd:" + valid.Id);
            Assert.DoesNotContain(userQids, q => q == empty.Id);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void DuplicateWorksArraysAreRejectedBeforeAnyRemoval()
    {
        var dir = TempDir();
        try
        {
            var target = Work("Q99999989", "Do Not Partially Remove");
            var good = Path.Combine(dir, "a-good.json");
            var bad = Path.Combine(dir, "z-bad.json");
            UserCatalog.Add([target], "2026-12-09", dir);
            File.Copy(Path.Combine(dir, "user-added.json"), good);
            File.Delete(Path.Combine(dir, "user-added.json"));
            var before = File.ReadAllText(good);
            File.WriteAllText(bad, """{"built":"bad","works":[],"Works":[]}""");
            Assert.ThrowsAny<Exception>(() => UserCatalog.Remove([target.Id], dir));
            Assert.Equal(before, File.ReadAllText(good));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void ConflictingIdFieldsRejectRewriteWithoutTouchingFile()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "user-added.json");
            const string ambiguous = """{"built":"x","works":[{"Id":"Q1","id":"Q2","title":"Ambiguous","image":"https://example.com/x.jpg"}]}""";
            File.WriteAllText(path, ambiguous);
            Assert.ThrowsAny<Exception>(() => UserCatalog.Remove(["Q2"], dir));
            Assert.Equal(ambiguous, File.ReadAllText(path));
        }
        finally { Directory.Delete(dir, true); }
    }



    [Fact]
    public void EmptyTitleEntryDoesNotCountAsDuplicateWhenAddingAgain()
    {
        var dir = TempDir();
        try
        {
            var empty = Work("Q99999988", "");
            var writeOptions = new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase };
            var emptyNode = System.Text.Json.JsonSerializer.SerializeToNode(empty, writeOptions)!.AsObject();
            emptyNode["curatorNote"] = "keep me";
            var root = new System.Text.Json.Nodes.JsonObject
            {
                ["built"] = "old",
                ["works"] = new System.Text.Json.Nodes.JsonArray(emptyNode),
            };
            File.WriteAllText(Path.Combine(dir, "user-added.json"), root.ToJsonString());
            var replacement = Work(empty.Id, "Correctly Titled");
            var result = UserCatalog.Add([replacement], "2026-12-09", dir);
            Assert.Equal(1, result.Added);
            Assert.DoesNotContain(empty.Id, result.Duplicates);
            Assert.Single(UserCatalog.Works(dir), w => w.Id == replacement.Id);
            var rewritten = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(dir, "user-added.json")))!.AsObject();
            Assert.Equal("keep me", rewritten["works"]!.AsArray()[0]!["curatorNote"]!.GetValue<string>());
        }
        finally { Directory.Delete(dir, true); }
    }

}
