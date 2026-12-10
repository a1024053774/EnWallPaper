using System.Text.Json;

namespace EnWallPaper.Core;

public enum ChangeInterval { Off, Minutes15, Hour1, Hours3, Hours6, Daily }

public sealed record AppSettings
{
    public SourceID Source { get; init; } = SourceID.Masterpieces;
    public FitMode Fit { get; init; } = FitMode.Matte;
    public GalleryStyle? LightWall { get; init; }
    public GalleryStyle? DarkWall { get; init; }
    public Lighting Lighting { get; init; } = Lighting.Auto;
    public CaptionPosition CaptionPosition { get; init; } = CaptionPosition.BottomRight;
    public CaptionLanguage CaptionLanguage { get; init; } = CaptionLanguage.ZhHans;
    public double Scale { get; init; } = 1;
    public ChangeInterval Interval { get; init; } = ChangeInterval.Off;
    public bool LaunchAtLogin { get; init; }
    public string BingMarket { get; init; } = "zh-CN";
    public string? BingMonth { get; init; }
    public string SaveFolder { get; init; } = AppPaths.DefaultSaveFolder;
    public IReadOnlyList<string> LocalFolders { get; init; } = [];
    public bool ChineseInterface { get; init; } = true;
    public bool OfflinePackWanted { get; init; }
    public DateTimeOffset LastChangeAt { get; init; }
    public string? TargetMonitorId { get; init; }
    public string? TargetMonitorName { get; init; }
    public bool AutomaticUpdates { get; init; } = true;
    public bool AutomaticallyInstallUpdates { get; init; }
    public DateTimeOffset LastUpdateCheckAt { get; init; }
}

public sealed record HungEntry(Artwork Art, string? RenderedFile, DateTimeOffset AppliedAt);

public static class HungStore
{
    public static string FilePath => Path.Combine(AppPaths.RoamingData, "hung.json");

    public static Dictionary<string, HungEntry> Load(string? filePath = null)
    {
        var path = filePath ?? FilePath;
        try { return JsonSerializer.Deserialize<Dictionary<string, HungEntry>>(File.ReadAllText(path), AppPaths.JsonOptions) ?? []; }
        catch { return []; }
    }

    public static void Save(Dictionary<string, HungEntry> entries, string? filePath = null)
    {
        JsonFileStore.WriteAtomic(filePath ?? FilePath, JsonSerializer.Serialize(entries, AppPaths.JsonOptions));
    }
}

public static class JsonFileStore
{
    public static void WriteAtomic(string path, string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, json);
        if (File.Exists(path)) File.Replace(temp, path, null);
        else File.Move(temp, path);
    }

    public static string BackupCorrupt(string path)
    {
        var backup = path + ".corrupt-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmss");
        File.Move(path, backup);
        return backup;
    }
}

public static class SettingsStore
{
    public static string FilePath => Path.Combine(AppPaths.RoamingData, "settings.json");

    public static string? LastLoadError { get; private set; }

    public static AppSettings Load(string? filePath = null)
    {
        var path = filePath ?? FilePath;
        try { return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), AppPaths.JsonOptions) ?? new(); }
        catch (Exception ex) when (File.Exists(path) && ex is not IOException)
        {
            var backup = JsonFileStore.BackupCorrupt(path);
            LastLoadError = $"settings.json 无法解析，已备份到 {backup}";
            return new();
        }
        catch { return new(); }
    }

    public static void Save(AppSettings settings, string? filePath = null)
    {
        JsonFileStore.WriteAtomic(filePath ?? FilePath, JsonSerializer.Serialize(settings, AppPaths.JsonOptions));
    }
}

public static class HistoryStore
{
    public static string FilePath => Path.Combine(AppPaths.RoamingData, "history.json");
    private const int MaxEntries = 2000;

    public static string? LastLoadError { get; private set; }

    public static List<HistoryEntry> Load(string? filePath = null)
    {
        var path = filePath ?? FilePath;
        try { return JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(path), AppPaths.JsonOptions) ?? []; }
        catch (Exception ex) when (File.Exists(path) && ex is not IOException)
        {
            var backup = JsonFileStore.BackupCorrupt(path);
            LastLoadError = $"history.json 无法解析，已备份到 {backup}";
            return [];
        }
        catch { return []; }
    }

    public static void Add(Artwork art)
    {
        var entries = Load();
        entries.Insert(0, new HistoryEntry(art, DateTimeOffset.Now));
        Save(entries.Take(MaxEntries).ToList());
    }

    public static void Remove(string id)
    {
        Save(Load().Where(e => e.Id != id).ToList());
    }

    public static void Save(List<HistoryEntry> entries, string? filePath = null)
    {
        JsonFileStore.WriteAtomic(filePath ?? FilePath, JsonSerializer.Serialize(entries, AppPaths.JsonOptions));
    }
}

/// Chooses the next picture for a source while avoiding the most recent history where possible.
public static class ArtworkPicker
{
    public static Artwork Pick(IReadOnlyList<Artwork> list, IEnumerable<HistoryEntry> history, bool daily = false)
    {
        if (daily) return list[0];
        var recent = history.Take(10).Select(h => h.Art.Id).ToHashSet();
        var candidates = list.Where(a => !recent.Contains(a.Id)).ToArray();
        var pool = candidates.Length == 0 ? list : candidates;
        return pool[Random.Shared.Next(pool.Count)];
    }

    public static Caption CaptionFor(Artwork art, CaptionLanguage language)
    {
        var useChinese = language == CaptionLanguage.ZhHans && art.TitleZh != null;
        return new Caption(useChinese ? art.ArtistZh ?? art.Artist : art.Artist,
            useChinese ? art.TitleZh! : art.Title, art.Date, art.Summary, art.Credit);
    }
}

public static class SourceRuntime
{
    public static SourceOptions Options(AppSettings settings) => new()
    {
        BingMarket = settings.BingMarket,
        BingMonth = settings.BingMonth,
        LocalFolders = settings.LocalFolders,
    };

    public static async Task<IReadOnlyList<Artwork>> LoadCachedThenRefreshAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        var key = ListCache.Key(settings.Source, Options(settings));
        var cached = key == null ? [] : ListCache.Load(key);
        try
        {
            var fresh = await SourceCatalog.LoadAsync(settings.Source, Options(settings), cancellationToken);
            if (key != null) ListCache.Save(fresh, key);
            return fresh;
        }
        catch when (cached.Count > 0)
        {
            return cached;
        }
    }
}
