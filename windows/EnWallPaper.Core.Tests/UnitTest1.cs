using EnWallPaper.Core;

namespace EnWallPaper.Core.Tests;

public class PortedRuleTests
{
    private static Artwork Art(string? artist = null, string? date = null, string? movement = null, SourceID source = SourceID.Masterpieces) => new()
    {
        Id = "test", Source = source, Title = "Test", Artist = artist, Date = date, Movement = movement,
        ImageUrl = new Uri("https://example.invalid/image.jpg"),
    };

    [Fact]
    public void CuratorPainterRulesMatchMacOsTables()
    {
        Assert.Equal((GalleryStyle.Midnight, Lighting.Spot), Pair(Curator.Recommend(Art(artist: "Vincent van Gogh"))));
        Assert.Equal((GalleryStyle.Floater, Lighting.Wash), Pair(Curator.Recommend(Art(artist: "Claude Monet"))));
        Assert.Equal((GalleryStyle.Salon, Lighting.PictureLight), Pair(Curator.Recommend(Art(artist: "Rembrandt van Rijn"))));
        Assert.Equal((GalleryStyle.WhiteCube, Lighting.Wash), Pair(Curator.Recommend(Art(artist: "Piet Mondrian"))));
    }

    [Fact]
    public void CuratorFallsBackToMovementThenEra()
    {
        Assert.Equal((GalleryStyle.Salon, Lighting.PictureLight), Pair(Curator.Recommend(Art(movement: "Baroque"))));
        Assert.Equal((GalleryStyle.Floater, Lighting.Wash), Pair(Curator.Recommend(Art(movement: "Impressionism"))));
        Assert.Equal((GalleryStyle.Salon, Lighting.PictureLight), Pair(Curator.Recommend(Art(date: "ca. 1528"))));
        Assert.Equal((GalleryStyle.WhiteCube, Lighting.Wash), Pair(Curator.Recommend(Art(date: "1925"))));
        Assert.Equal((GalleryStyle.Concrete, Lighting.Skylight), Pair(Curator.Recommend(Art(date: "1980"))));
    }

    [Fact]
    public void EraParsesMacOsDateForms()
    {
        Assert.Equal(1528, Era.YearFrom("ca. 1528"));
        Assert.Equal(1882, Era.YearFrom("1882–83"));
        Assert.Equal(1550, Era.YearFrom("16th century"));
        Assert.Null(Era.YearFrom("undated"));
        Assert.Equal(1800, Era.Bucket(1889));
    }

    [Fact]
    public void GenreNormalizationMatchesMacOsBuckets()
    {
        Assert.Equal(Genre.Cityscape, Genre.Normalize("urban landscape"));
        Assert.Equal(Genre.Seascape, Genre.Normalize("marine view"));
        Assert.Equal(Genre.Portrait, Genre.Normalize("Portrait"));
        Assert.Equal(Genre.Story, Genre.Normalize("religious painting"));
        Assert.Equal(Genre.Other, Genre.Normalize(null));
    }

    [Fact]
    public void HangerKeepsFrameAndLabelInsideWall()
    {
        var wall = new RectD(0, 0, 1512, 982);
        var label = new Hanger.LabelMetrics(320, 100, 64);
        var hanging = Hanger.Hang(wall, 1.25, Surround.Uniform(.08), .66, .55, label, CaptionPosition.BottomRight);
        Assert.InRange(hanging.Outer.MinX, 0, wall.Width - hanging.Outer.Width);
        Assert.InRange(hanging.Outer.MinY, 0, wall.Height - hanging.Outer.Height);
        Assert.True(hanging.Picture.MinX >= hanging.Outer.MinX);
        Assert.True(hanging.Picture.MaxX <= hanging.Outer.MaxX);
        Assert.NotNull(hanging.Label);
        var labelRect = hanging.Label!.Value;
        Assert.True(labelRect.MinX >= 0);
        Assert.True(labelRect.MaxX <= wall.Width);
    }

    [Fact]
    public void MasterpiecesCatalogueIsSharedAndContainsMacOsBaselineWorks()
    {
        var all = Masterpieces.Load();
        var sharedPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../Sources/WallCore/Resources/masterpieces.json"));
        using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(sharedPath));
        Assert.Equal(json.RootElement.GetProperty("works").GetArrayLength(), all.Count);
        var starry = all.Single(a => a.Id == "wd:Q45585");
        Assert.Equal("The Starry Night", starry.Title);
        Assert.Equal("Vincent van Gogh", starry.Artist);
        Assert.Equal("星夜", starry.TitleZh);
    }

    [Fact]
    public void PhotoKindClassifierUsesIndependentMatches()
    {
        Assert.Equal("wildlife", PhotoKinds.Classify("A tiger rests near its nest"));
        Assert.Equal("ocean", PhotoKinds.Classify("A diver photographs coral underwater"));
        Assert.Equal("other", PhotoKinds.Classify("untitled"));
    }

    [Fact]
    public void HangerLayoutMatrixMatchesMacInvariants()
    {
        var screens = new[]
        {
            new SizeD(1512, 982), new SizeD(1920, 1080), new SizeD(3440, 1440), new SizeD(1080, 1920), new SizeD(1024, 768),
        };
        var aspects = new[] { .5, .62, .75, 1.0, 1.33, 1.6, 2.0, 3.0 };
        var surrounds = new[] { Surround.Uniform(0), Surround.Uniform(.06), new Surround(.16, .16, .2, .16) };
        var label = new Hanger.LabelMetrics(250, 230, 64);
        var failures = new List<string>();
        var cases = 0;
        foreach (var screen in screens)
        {
            var wall = new RectD(0, 70, screen.Width, screen.Height - 70 - 33);
            foreach (var aspect in aspects)
            foreach (var surround in surrounds)
            foreach (var (mw, mh) in new[] { (.86, .84), (.96, .96), (.5, .5) })
            foreach (var position in Enum.GetValues<CaptionPosition>())
            {
                cases++;
                var h = Hanger.Hang(wall, aspect, surround, mw, mh, label, position);
                static bool Contains(RectD outer, RectD inner) => inner.MinX >= outer.MinX - .5 && inner.MaxX <= outer.MaxX + .5 && inner.MinY >= outer.MinY - .5 && inner.MaxY <= outer.MaxY + .5;
                if (h.Label is { } l && l.Inset(.5, .5).Intersects(h.Outer)) failures.Add("label overlaps frame");
                if (!Contains(wall, h.Outer)) failures.Add($"frame off wall {screen.Width}x{screen.Height} aspect {aspect} pos {position}");
                if (h.Label is { } lr && !Contains(wall, lr)) failures.Add("label off wall");
                var floor = .35 * Math.Min(1, mh / .84);
                if (h.Picture.Height < wall.Height * floor && h.Picture.Width < wall.Width * floor) failures.Add($"picture too small {screen.Width}x{screen.Height} aspect {aspect} max {mw} pos {position}");
                if ((position == CaptionPosition.Off) != (h.Label == null)) failures.Add("label presence wrong");
            }
        }
        Assert.Equal(5 * 8 * 3 * 3 * Enum.GetValues<CaptionPosition>().Length, cases);
        Assert.True(failures.Count == 0, string.Join("\n", failures.Take(12)));
    }

    [Fact]
    public void CuratorCheckMatchesMacWallcheckCases()
    {
        Assert.Equal((GalleryStyle.Midnight, Lighting.Spot), Pair(Curator.Recommend(Art(artist: "Vincent van Gogh", date: "1889"))));
        Assert.Equal((GalleryStyle.Salon, Lighting.PictureLight), Pair(Curator.Recommend(Art(artist: "Rembrandt", date: "1642"))));
        Assert.Equal((GalleryStyle.Washi, Lighting.Wash), Pair(Curator.Recommend(Art(artist: "Katsushika Hokusai", date: "c. 1831"))));
        Assert.Equal((GalleryStyle.WhiteCube, Lighting.Wash), Pair(Curator.Recommend(Art(artist: "Piet Mondrian", date: "1930"))));
        Assert.Equal((GalleryStyle.Floater, Lighting.Wash), Pair(Curator.Recommend(Art(artist: "Claude Monet", date: "1899"))));
        Assert.Equal((GalleryStyle.Salon, Lighting.PictureLight), Pair(Curator.Recommend(Art(artist: "Anonymous", date: "1650", movement: "Baroque"))));
        Assert.Equal((GalleryStyle.Salon, Lighting.PictureLight), Pair(Curator.Recommend(Art(date: "16th century"))));
        Assert.Equal((GalleryStyle.WhiteCube, Lighting.Wash), Pair(Curator.Recommend(Art(date: "ca. 1925"))));
        Assert.Equal((GalleryStyle.Darkroom, Lighting.Spot), Pair(Curator.Recommend(Art(date: "2026-12-01", source: SourceID.Bing))));
        Assert.Equal(1650, Era.YearFrom("17 世纪"));
        Assert.Null(Era.YearFrom("十七世纪"));
    }

    private static (GalleryStyle, Lighting) Pair(Curator.Pick pick) => (pick.Style, pick.Lighting);
    [Fact]
    public void CountryTableMatchesMacRules()
    {
        Assert.Equal(["ES", "FR"], Countries.Of("Pablo Picasso"));
        Assert.Equal(["NL", "FR"], Countries.Of("vincent van gogh"));
        Assert.Equal(["BY", "FR"], Countries.Of("Marc Chagall"));
        Assert.Equal(["BE"], Countries.Of("Peter Paul Rubens"));
        Assert.Equal(["CN"], Countries.Of(new Artwork { Id = "x", Source = SourceID.Masterpieces, Title = "x", ImageUrl = new Uri("file:///x.jpg"), Movement = "Chinese Painting" }));
    }


    [Fact]
    public void EraBucketKeepsCenturyBoundaryYearsInTheirCentury()
    {
        Assert.Equal(1400, Era.Bucket(1500));
        Assert.Equal(1500, Era.Bucket(1501));
        Assert.Equal(1800, Era.Bucket(1889));
    }

}

public class ChineseTextTests
{
    [Fact]
    public void TraditionalCatalogueTitlesBecomeSimplified()
    {
        Assert.Equal("艾蒂儿肖像一号", ChineseText.ToSimplified("艾蒂兒肖像一號"));
        Assert.Equal("尼古拉斯·杜尔博士的解剖学课", ChineseText.ToSimplified("尼古拉斯·杜爾博士的解剖學課"));
        Assert.Equal("神奈川冲浪里", ChineseText.ToSimplified("神奈川沖浪裏"));
        Assert.Equal("儿童游戏", ChineseText.ToSimplified("儿童游戏"));
    }

    [Fact]
    public void MasterpieceCatalogueLabelsAreConvertedWhenLoaded()
    {
        var lesson = Masterpieces.Load().First(a => a.Title.Contains("Anatomy Lesson"));
        Assert.Equal("尼古拉斯·杜尔博士的解剖学课", lesson.TitleZh);
    }
}
