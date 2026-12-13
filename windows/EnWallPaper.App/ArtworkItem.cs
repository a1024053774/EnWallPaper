using EnWallPaper.Core;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace EnWallPaper.App;

public sealed class ArtworkItem : INotifyPropertyChanged
{
    private BitmapImage? _thumb;
    private bool _requested;

    public event PropertyChangedEventHandler? PropertyChanged;
    public Artwork Art { get; }
    public string Title => L10n.Chinese && !string.IsNullOrWhiteSpace(Art.TitleZh) ? Art.TitleZh! : Art.Title;
    public string Artist => (L10n.Chinese ? Art.ArtistZh ?? Art.Artist : Art.Artist) ?? Art.Source.ToString();
    public string Meta => string.Join(" · ", new[] { Artist, Art.Date, SwiftAlbum.For(Art) == null ? Art.Source.ToString() : Art.Credit }.Where(x => !string.IsNullOrWhiteSpace(x)));
    public string? Summary => Art.Summary;
    public BitmapImage? Thumb
    {
        get
        {
            if (!_requested)
            {
                _requested = true;
                var remote = Art.ThumbUrl ?? Art.ImageUrl;
                if (ThumbStore.Cached(remote) is { } cached) SetBitmap(cached);
                else _ = LoadThumbAsync(remote);
            }
            return _thumb;
        }
        private set
        {
            if (ReferenceEquals(_thumb, value)) return;
            _thumb = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Thumb)));
        }
    }
    public ArtworkItem(Artwork art) => Art = art;

    private async Task LoadThumbAsync(Uri remote)
    {
        string? path = null;
        try { path = await ThumbStore.EnsureAsync(remote); } catch { }
        // If caching fails, the original remote URL is still better than an empty browsing row.
        SetBitmap(path != null ? new Uri(path) : remote);
    }

    private void SetBitmap(Uri uri)
    {
        try { Thumb = new BitmapImage(uri); } catch { Thumb = null; }
    }
}
