using EnWallPaper.Core;

public class WallLabelPunctuationTests
{
    [Fact]
    public void TitleDateHasNoSpaceBeforeComma()
    {
        using var titleFont = new TextFont(15.5, serif: true, italic: true);
        using var dateFont = new TextFont(15.5, serif: true);
        var rich = new RichText([("The Starry Night", titleFont), (", 1889", dateFont)], 500, 3);
        Assert.Equal("The Starry Night, 1889", rich.PlainText());
    }
}
