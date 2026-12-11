namespace EnWallPaper.Core;

public sealed record CacheUsage(string Name, long Bytes, int Files)
{
    public string Display => $"{Name}: {Bytes / 1024.0 / 1024.0:0.0} MB · {Files} files";
}

public static class CacheManager
{
    public static IReadOnlyList<CacheUsage> Usage() =>
    [
        Measure("thumbnails", AppPaths.Thumbs),
        Measure("originals", AppPaths.Originals),
        Measure("lists", ListCache.DirectoryPath),
        Measure("rendered", AppPaths.Rendered),
    ];

    public static Task<IReadOnlyList<CacheUsage>> UsageAsync() => Task.Run(Usage);

    public static void Clear(string name, IEnumerable<string>? keepFiles = null)
    {
        var keep = (keepFiles ?? []).Select(Path.GetFullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var path = name switch
        {
            "thumbnails" => AppPaths.Thumbs,
            "originals" => AppPaths.Originals,
            "lists" => ListCache.DirectoryPath,
            "rendered" => AppPaths.Rendered,
            _ => throw new ArgumentOutOfRangeException(nameof(name)),
        };
        if (!Directory.Exists(path)) return;
        foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            if (!keep.Contains(Path.GetFullPath(file))) File.Delete(file);
        foreach (var dir in Directory.EnumerateDirectories(path).Reverse()) if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
    }

    private static CacheUsage Measure(string name, string path)
    {
        if (!Directory.Exists(path)) return new(name, 0, 0);
        var files = Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).ToArray();
        return new(name, files.Sum(f => new FileInfo(f).Length), files.Length);
    }
}
