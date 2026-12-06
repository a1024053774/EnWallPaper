namespace EnWallPaper.Core;

public sealed record CacheUsage(string Name, long Bytes, int Files)
{
    public string Display => $"{Name}: {Bytes / 1024.0 / 1024.0:0.0} MB · {Files} files";
}

public static class CacheManager
{
    public static IReadOnlyList<CacheUsage> Usage() =>
    [
        Measure("缩略图 Thumbnails", AppPaths.Thumbs),
        Measure("原图 Originals", AppPaths.Originals),
        Measure("来源列表 Source lists", ListCache.DirectoryPath),
        Measure("渲染壁纸 Rendered", AppPaths.Rendered),
    ];

    public static void Clear(string name)
    {
        var path = name switch
        {
            "缩略图 Thumbnails" => AppPaths.Thumbs,
            "原图 Originals" => AppPaths.Originals,
            "来源列表 Source lists" => ListCache.DirectoryPath,
            "渲染壁纸 Rendered" => AppPaths.Rendered,
            _ => throw new ArgumentOutOfRangeException(nameof(name)),
        };
        if (!Directory.Exists(path)) return;
        foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)) File.Delete(file);
        foreach (var dir in Directory.EnumerateDirectories(path).Reverse()) if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
    }

    private static CacheUsage Measure(string name, string path)
    {
        if (!Directory.Exists(path)) return new(name, 0, 0);
        var files = Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).ToArray();
        return new(name, files.Sum(f => new FileInfo(f).Length), files.Length);
    }
}
