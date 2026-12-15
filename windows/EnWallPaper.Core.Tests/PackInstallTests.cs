using System.IO.Compression;
using EnWallPaper.Core;

namespace EnWallPaper.Core.Tests;

public class PackInstallTests
{
    [Fact]
    public void CompletePackIsInstalledOnceAndIncompleteArchiveDoesNotPublish()
    {
        var temp = Directory.CreateTempSubdirectory("enwallpaper-pack-");
        try
        {
            var source = Path.Combine(AppContext.BaseDirectory, "Assets", "Resources");
            var target = Path.Combine(temp.FullName, "TaylorSwift");
            var zip = Path.Combine(temp.FullName, "gallery.zip");
            using (var pack = ZipFile.Open(zip, ZipArchiveMode.Create))
            {
                pack.CreateEntryFromFile(Path.Combine(source, "albums.json"), "albums.json");
                pack.CreateEntry("README.txt");
            }
            Assert.Throws<InvalidDataException>(() => AlbumPack.Install(zip, target));
            Assert.False(Directory.Exists(target));
            using (var pack = ZipFile.Open(zip, ZipArchiveMode.Update))
                foreach (var file in Directory.EnumerateFiles(Path.Combine(source, "Atmospheres"), "ts-*.jpg"))
                    pack.CreateEntryFromFile(file, "Atmospheres/" + Path.GetFileName(file));
            AlbumPack.Install(zip, target);
            Assert.True(File.Exists(Path.Combine(target, "Atmospheres", "ts-1989tv-night.jpg")));
            var marker = Path.Combine(target, "personal.txt");
            File.WriteAllText(marker, "Keep");
            Assert.ThrowsAny<IOException>(() => AlbumPack.Install(zip, target));
            Assert.Equal("Keep", File.ReadAllText(marker));
        }
        finally { temp.Delete(true); }
    }
}
