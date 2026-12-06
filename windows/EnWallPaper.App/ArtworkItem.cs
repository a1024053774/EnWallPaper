using EnWallPaper.Core;
using Microsoft.UI.Xaml.Media.Imaging;

namespace EnWallPaper.App;

public sealed class ArtworkItem
{
    public Artwork Art { get; }
    public string Title => string.IsNullOrWhiteSpace(Art.TitleZh) ? Art.Title : Art.TitleZh!;
    public string Artist => Art.ArtistZh ?? Art.Artist ?? Art.Source.ToString();
    public string Meta => string.Join(" · ", new[] { Artist, Art.Date, Art.Source.ToString() }.Where(x => !string.IsNullOrWhiteSpace(x)));
    public string? Summary => Art.Summary;
    public BitmapImage? Thumb { get; }

    public ArtworkItem(Artwork art)
    {
        Art = art;
        var uri = art.ThumbUrl ?? art.ImageUrl;
        try { Thumb = new BitmapImage(uri); } catch { Thumb = null; }
    }
}
