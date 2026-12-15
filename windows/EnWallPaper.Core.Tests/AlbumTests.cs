using EnWallPaper.Core;

namespace EnWallPaper.Core.Tests;

public class AlbumTests
{
    [Fact]
    public async Task AlbumSelectionSurvivesRestartAndKeepsTheCoastAndLocalPhotosWithTheReRecording()
    {
        var folder = Directory.CreateTempSubdirectory("enwallpaper-album-");
        try
        {
            var path = Path.Combine(folder.FullName, "settings.json");
            var photo = Path.Combine(folder.FullName, "coast.jpg");
            File.Copy(Path.Combine(AppContext.BaseDirectory, "Assets", "Resources", "Atmospheres", "wave.jpg"), photo);
            var settings = new AppSettings { Source = SourceID.Local, Album = "1989tv",
                AlbumFolders = new() { ["1989tv"] = folder.FullName } };
            SettingsStore.Save(settings, path);
            var restored = SettingsStore.Load(path);
            var coast = await SourceRuntime.LoadCachedThenRefreshAsync(restored);
            Assert.Contains("Taylor’s Version", coast.First().Title);
            Assert.True(coast.Count(a => a.ImageUrl.Scheme == "https") > 1);
            var addition = Assert.Single(coast, a => a.ImageUrl.IsFile);
            Assert.Equal(photo, addition.ImageUrl.LocalPath);
            Assert.Equal("ts-1989tv", Curator.Edition(addition, WallTone.Light)?.Mural);
            Assert.Equal("ts-1989tv-night", Curator.Edition(addition, WallTone.Dark)?.Mural);
            var city = await SourceRuntime.LoadCachedThenRefreshAsync(restored with { Album = "1989" });
            Assert.DoesNotContain(city, a => a.ImageUrl.IsFile);
            Assert.Equal("ts-1989", Curator.Edition(city.First(), WallTone.Light)?.Mural);
            var poets = await SourceRuntime.LoadCachedThenRefreshAsync(restored with { Album = "ttpd" });
            Assert.StartsWith("Fortnight", poets.First().Title);
            Assert.True(poets.Count(a => a.Title.Contains("Fortnight")) >= 2);
            var unavailable = await SourceRuntime.LoadCachedThenRefreshAsync(restored with {
                Album = "removed-edition", LocalFolders = [folder.FullName] });
            Assert.Empty(unavailable);
            Assert.True(File.Exists(photo));
        }
        finally { folder.Delete(recursive: true); }
    }
}
