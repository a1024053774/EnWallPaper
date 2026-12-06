using EnWallPaper.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;

namespace EnWallPaper.App;

public enum ExhibitPieceKind { Sign, Door, Work }

public sealed class ExhibitPiece
{
    public required ExhibitPieceKind Kind { get; init; }
    public double Height { get; init; } = 620;
    public string Title { get; init; } = "";
    public string Artist { get; init; } = "";
    public string Date { get; init; } = "";
    public string Subtitle { get; init; } = "";
    public string RoomNumber { get; init; } = "";
    public string StyleName { get; init; } = "";
    public BitmapImage? Thumb { get; init; }
    public Artwork? Art { get; init; }
    public required SolidColorBrush WallBrush { get; init; }
    public required SolidColorBrush FloorBrush { get; init; }
    public required SolidColorBrush InkBrush { get; init; }
    public required SolidColorBrush FrameBrush { get; init; }
    public required SolidColorBrush MatBrush { get; init; }
    public required SolidColorBrush LabelBrush { get; init; }
    public required SolidColorBrush LabelInkBrush { get; init; }

    public static SolidColorBrush Brush(uint rgb) => new(Windows.UI.Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
}

public sealed class PieceTemplateSelector : DataTemplateSelector
{
    public DataTemplate? SignTemplate { get; set; }
    public DataTemplate? DoorTemplate { get; set; }
    public DataTemplate? WorkTemplate { get; set; }

    protected override DataTemplate? SelectTemplateCore(object item) => item is not ExhibitPiece piece ? null : piece.Kind switch
    {
        ExhibitPieceKind.Sign => SignTemplate,
        ExhibitPieceKind.Door => DoorTemplate,
        _ => WorkTemplate,
    };
}

public sealed partial class ExhibitionPage : Page
{
    private WallpaperController? _controller;
    private Artwork? _selected;

    public ExhibitionPage() => InitializeComponent();

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _controller = (WallpaperController)e.Parameter;
        IReadOnlyList<Artwork> works;
        try { works = await _controller.EnsureArtworksAsync(); }
        catch { return; }

        var rooms = BuildRooms(works);
        var pieces = new List<ExhibitPiece>();
        for (var i = 0; i < rooms.Count; i++)
        {
            if (i > 0) pieces.Add(MakePiece(ExhibitPieceKind.Door, rooms[i].Style));
            pieces.Add(MakePiece(ExhibitPieceKind.Sign, rooms[i].Style, room: rooms[i], number: i + 1));
            foreach (var art in rooms[i].Works) pieces.Add(MakePiece(ExhibitPieceKind.Work, rooms[i].Style, art));
        }
        Corridor.ItemsSource = pieces;
    }

    private sealed record Room(string Title, string Subtitle, GalleryStyle Style, List<Artwork> Works);

    private static List<Room> BuildRooms(IReadOnlyList<Artwork> works)
    {
        IEnumerable<(string Title, List<Artwork> Works)> groups;
        if (works.Any(a => a.Source.Group() == SourceGroup.Art && a.Year != null))
        {
            groups = works.GroupBy(a => a.Year == null ? int.MaxValue : Era.Bucket(a.Year.Value)).OrderBy(g => g.Key)
                .Select(g => (g.Key == int.MaxValue ? "年代不详 Undated" : $"{g.Key / 100 + 1} 世纪 Century", g.OrderBy(a => a.Year ?? 0).ToList()));
        }
        else if (works.Any(a => a.Genre != null))
        {
            groups = works.GroupBy(a => a.Genre ?? Genre.Other).OrderByDescending(g => g.Count())
                .Select(g => (g.Key, g.ToList()));
        }
        else groups = [("全部 All", works.ToList())];

        return groups.Select(g =>
        {
            var style = g.Works.Count == 0 ? GalleryStyle.Floater : g.Works.Select(a => Curator.Recommend(a).Style).GroupBy(s => s).OrderByDescending(x => x.Count()).First().Key;
            return new Room(g.Title, $"{g.Works.Count} 件 works", style, g.Works);
        }).ToList();
    }

    private static ExhibitPiece MakePiece(ExhibitPieceKind kind, GalleryStyle style, Artwork? art = null, Room? room = null, int number = 0)
    {
        var look = style.Look();
        var dark = IsDark(look.Wall);
        var item = art == null ? null : new ArtworkItem(art);
        var height = 620.0;
        if ((Application.Current as App)?.Main is { AppWindow: { } appWindow })
            height = Math.Max(520, appWindow.Size.Height - 118);
        return new ExhibitPiece
        {
            Kind = kind,
            Height = height,
            Art = art,
            Title = kind == ExhibitPieceKind.Sign ? room?.Title ?? "" : item?.Title ?? "",
            Artist = item?.Artist ?? "",
            Date = art?.Date ?? "",
            RoomNumber = kind == ExhibitPieceKind.Sign ? $"第 {number} 展厅 ROOM {number}" : "",
            Subtitle = room?.Subtitle ?? "",
            StyleName = kind == ExhibitPieceKind.Sign ? $"{style} · 策展选择 CURATOR" : "",
            Thumb = item?.Thumb,
            WallBrush = ExhibitPiece.Brush(look.Wall),
            FloorBrush = ExhibitPiece.Brush(look.Floor.Bottom),
            InkBrush = ExhibitPiece.Brush(dark ? 0xE8E8E8u : 0x181818u),
            FrameBrush = ExhibitPiece.Brush(look.Frame ?? 0x262220u),
            MatBrush = ExhibitPiece.Brush(look.Mat ?? look.Wall),
            LabelBrush = ExhibitPiece.Brush(0xF4EFE5u),
            LabelInkBrush = ExhibitPiece.Brush(0x25221Eu),
        };
    }

    private static bool IsDark(uint rgb)
    {
        var r = (rgb >> 16) & 255;
        var g = (rgb >> 8) & 255;
        var b = rgb & 255;
        return (r * 299 + g * 587 + b * 114) / 1000 < 115;
    }

    private void PieceClicked(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not ExhibitPiece { Kind: ExhibitPieceKind.Work, Art: { } art }) return;
        Select(art);
    }

    private void CorridorDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if ((e.OriginalSource as FrameworkElement)?.DataContext is ExhibitPiece { Kind: ExhibitPieceKind.Work, Art: { } art })
        {
            Select(art);
            _ = ApplySelectedAsync();
            e.Handled = true;
        }
    }

    private void Select(Artwork art)
    {
        _selected = art;
        var item = new ArtworkItem(art);
        PlaqueArtist.Text = item.Artist.ToUpperInvariant();
        PlaqueTitle.Text = item.Title;
        PlaqueSummary.Text = art.Summary ?? "";
        Plaque.Visibility = Visibility.Visible;
    }

    private async void PlaqueApplyClick(object sender, RoutedEventArgs e) => await ApplySelectedAsync();

    private async Task ApplySelectedAsync()
    {
        if (_selected != null && (Application.Current as App)?.Main is { } main) await main.ApplyArtworkAsync(_selected);
    }

    private void PlaqueCloseClick(object sender, RoutedEventArgs e) => Plaque.Visibility = Visibility.Collapsed;
}
