using EnWallPaper.Core;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace EnWallPaper.App;

public sealed class ArtworkItem
{
    public Artwork Art { get; }
    public string Title => L10n.Chinese && !string.IsNullOrWhiteSpace(Art.TitleZh) ? Art.TitleZh! : Art.Title;
    public string Artist => (L10n.Chinese ? Art.ArtistZh ?? Art.Artist : Art.Artist) ?? Art.Source.ToString();
    public string Meta => string.Join(" · ", new[] { Artist, Art.Date, Art.Source.ToString() }.Where(x => !string.IsNullOrWhiteSpace(x)));
    public string? Summary => Art.Summary;
    public BitmapImage? Thumb { get; }
    public SolidColorBrush WallBrush { get; }

    public ArtworkItem(Artwork art)
    {
        Art = art;
        var remote = art.ThumbUrl ?? art.ImageUrl;
        var uri = ThumbStore.Cached(remote) ?? remote;
        try { Thumb = new BitmapImage(uri); } catch { Thumb = null; }
        var rgb = Rgb.Hex(Curator.Recommend(art).Style.Look().Wall);
        WallBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(255, (byte)(rgb.R * 255), (byte)(rgb.G * 255), (byte)(rgb.B * 255)));
    }
}
