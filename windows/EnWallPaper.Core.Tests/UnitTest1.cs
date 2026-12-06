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
        Assert.Equal(2645, all.Count);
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

}
