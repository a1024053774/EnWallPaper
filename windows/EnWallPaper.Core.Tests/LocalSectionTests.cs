using EnWallPaper.Core;
using SkiaSharp;

namespace EnWallPaper.Core.Tests;

public class LocalSectionTests
{
    [Fact]
    public void OnlyValidSectionsRenderAndTheCustomRingStaysOnTheWall()
    {
        const string json = """
            {"version":1,"title":"海岸来信","group":"photo","order":2,
             "pictures":[{"file":"01.jpg","title":"潮汐"},{"file":"02.jpg","title":"日出"}],
             "day":{"style":"washi","light":"skylight","finish":"bleed"},
             "night":{"style":"midnight","light":"off","finish":"wallpaper","wallpaper":"01.jpg","opacity":0.32,
                      "beams":[{"x":0.1,"y":0.2,"rx":0.1,"ry":0.3,"color":"#FF8030","blend":"screen","curve":[0,1,0]}]}}
            """;
        var root = Directory.CreateTempSubdirectory("enwallpaper-section-");
        try
        {
            void Add(string name, string config)
            {
                var folder = root.CreateSubdirectory(name).FullName;
                var source = Path.Combine(AppContext.BaseDirectory, "Assets", "Resources", "Atmospheres");
                File.Copy(Path.Combine(source, "wave.jpg"), Path.Combine(folder, "01.jpg"));
                File.Copy(Path.Combine(source, "sunrise.jpg"), Path.Combine(folder, "02.jpg"));
                File.WriteAllText(Path.Combine(folder, "section.json"), config);
            }
            Add("coast", json);
            Add("badpath", json.Replace("02.jpg", "../coast/02.jpg"));
            Add("badcurve", json.Replace("[0,1,0]", "[0,2,0]"));
            Add("badtone", json.Replace("washi", "midnight"));
            var catalog = LocalSection.Scan(root.FullName);
            var section = Assert.Single(catalog.Sections);
            Assert.Equal(3, catalog.Rejected.Length);
            Assert.Equal("section:coast", section.Id);
            Assert.Equal(SourceGroup.Photo, section.Group);
            Assert.Equal("日出", section.Works[1].Title);
            Assert.Equal(GalleryStyle.Washi, section.Day.Style);
            Assert.Equal(Lighting.Skylight, section.Day.Light);
            Assert.Equal(WallFinish.Bleed, section.Day.Finish);
            Assert.Equal(section.Works[0].ImageUrl.LocalPath, section.Night.Wallpaper);
            using var art = ColorManagement.DecodeSrgb(section.Works[1].ImageUrl.LocalPath);
            SKBitmap Render(LocalSection.Scene scene) => Composer.Render(art, new CanvasSpec(new SizeD(1000, 600), 1),
                new ApplyOptions { Fit = FitMode.Matte, Style = scene.Style, Lighting = scene.Light, Position = CaptionPosition.Off,
                    Hanging = new Curator.Hanging(scene.Style, scene.Light, null, scene.Opacity, scene) });
            using var lit = Render(section.Night);
            using var plain = Render(section.Night with { Beams = [] });
            Assert.True(lit.GetPixel(50, 120).Red > plain.GetPixel(50, 120).Red + 40);
            Assert.Equal(plain.GetPixel(500, 300), lit.GetPixel(500, 300));
            root.Delete(true);
            Assert.Empty(LocalSection.Scan(root.FullName).Sections);
        }
        finally { if (Directory.Exists(root.FullName)) root.Delete(true); }
    }
}
