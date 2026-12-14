using System.IO.Compression;
using System.Text.Json;
using SkiaSharp;

namespace EnWallPaper.Core;

internal static class AlbumPack
{
    private static readonly Uri Asset = new("https://github.com/a1024053774/EnWallPaper/releases/download/v0.2.2/Taylor-Swift-Gallery.zip");
    private static string Target => Path.Combine(AppPaths.RoamingData, "Extensions", "TaylorSwift");
    // Development builds include the catalogue for local rendering. Portable releases exclude it.
    private static string Resources => Path.Combine(AppContext.BaseDirectory, "Assets", "Resources");
    internal static string Root => File.Exists(Path.Combine(Resources, "albums.json")) ? Resources : Target;
    // Manual extraction can leave partial files. Keep Browse available without overwriting user data.
    private static readonly Lazy<SwiftAlbum[]> Catalogue = new(() =>
    {
        try { return Load(Root); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        {
            return [];
        }
    });

    internal static IReadOnlyList<SwiftAlbum> Albums =>
        File.Exists(Path.Combine(Root, "albums.json")) ? Catalogue.Value : [];

    private static SwiftAlbum[] Load(string root)
    {
        var list = JsonSerializer.Deserialize<SwiftAlbum[]>(File.ReadAllText(Path.Combine(root, "albums.json")), AppPaths.JsonOptions);
        if (list == null || list.Length != 16 || list.Any(a => a == null ||
            string.IsNullOrEmpty(a.Id) || !a.Id.All(char.IsAsciiLetterOrDigit) || a.Cover == null ||
            a.Photos == null || a.Live == null || a.Live.Any(photo => photo == null)) ||
            list.Select(a => a.Id).Distinct().Count() != list.Length)
            throw new InvalidDataException();
        return list;
    }

    internal static async Task DownloadAsync()
    {
        var file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".zip");
        try
        {
            await Http.DownloadToFileAsync(Asset, file);
            await Task.Run(() => Install(file, Target));
        }
        finally { File.Delete(file); }
    }

    internal static void Install(string archive, string target)
    {
        var stage = Path.Combine(Path.GetDirectoryName(target)!, Guid.NewGuid().ToString());
        Directory.CreateDirectory(stage);
        try
        {
            using var zip = ZipFile.OpenRead(archive);
            void Extract(string name)
            {
                var entry = zip.GetEntry(name);
                if (entry == null || entry.Length > 4 * 1024 * 1024) throw new InvalidDataException();
                entry.ExtractToFile(Path.Combine(stage, name));
            }
            Extract("albums.json");
            Extract("README.txt");
            Directory.CreateDirectory(Path.Combine(stage, "Atmospheres"));
            var walls = Load(stage).Select(a => "ts-" + a.Id).Append("ts-1989tv-night");
            foreach (var wall in walls)
            {
                var path = $"Atmospheres/{wall}.jpg";
                Extract(path);
                using var image = SKBitmap.Decode(File.ReadAllBytes(Path.Combine(stage, path)));
                if (image == null) throw new InvalidDataException();
            }
            Directory.Move(stage, target);
        }
        finally { if (Directory.Exists(stage)) Directory.Delete(stage, true); }
    }
}
