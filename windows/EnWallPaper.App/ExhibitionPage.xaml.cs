using EnWallPaper.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using System.ComponentModel;

namespace EnWallPaper.App;

public enum ExhibitPieceKind { Sign, Door, Work }

public sealed class ExhibitPiece : INotifyPropertyChanged
{
    private double _aspect = .8;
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
    public double FrameW { get; init; }
    public double MatW { get; init; }

    public event PropertyChangedEventHandler? PropertyChanged;

    public double Aspect
    {
        get => _aspect;
        set
        {
            if (value <= 0 || Math.Abs(_aspect - value) < .0001) return;
            _aspect = value;
            foreach (var name in new[] { nameof(FrameWidth), nameof(FrameHeight), nameof(FrameLeft), nameof(FrameTop), nameof(TrackWidth), nameof(TrackLeft), nameof(GlowWidth), nameof(GlowHeight), nameof(GlowLeft), nameof(GlowTop), nameof(LabelLeft), nameof(LabelTop) })
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    public double FloorHeight => Height * .13;
    public double WallHeight => Height - FloorHeight - 3;
    public double FloorRectangleHeight => Math.Max(0, FloorHeight - 3);
    public double DoorTop => Height * .16;
    public double DoorHeight => (Height - FloorHeight) * .8;
    public double SignTop => Height * .26;
    public double BoxHeight => Height * .44;
    public double BoxWidth => Height * .62;
    public double Surround => FrameW + MatW;
    public double SlotWidth => BoxWidth + Surround * 2;
    public double CenterX => 60 + SlotWidth / 2;
    public double CenterY => Height * .87 * .5;
    public double PictureWidth => Aspect > BoxWidth / BoxHeight ? BoxWidth : BoxHeight * Aspect;
    public double PictureHeight => PictureWidth / Aspect;
    public double FrameWidth => PictureWidth + Surround * 2;
    public double FrameHeight => PictureHeight + Surround * 2;
    public double FrameLeft => CenterX - FrameWidth / 2;
    public double FrameTop => CenterY - FrameHeight / 2;
    public double TrackWidth => FrameWidth + 120;
    public double TrackLeft => CenterX - TrackWidth / 2;
    public double FixtureLeft => CenterX - 6;
    public double GlowWidth => FrameWidth * 1.9;
    public double GlowHeight => FrameHeight * 1.7;
    public double GlowLeft => CenterX - GlowWidth / 2;
    public double GlowTop => CenterY - FrameHeight * .08 - GlowHeight / 2;
    public double LabelLeft => CenterX + FrameWidth / 2 + 34;
    public double LabelTop => CenterY + FrameHeight / 2 - 30;
    public Thickness FramePadding => new(FrameW);
    public Thickness MatPadding => new(MatW);
    public double Width => Kind == ExhibitPieceKind.Sign ? 360 : Kind == ExhibitPieceKind.Door ? 70 : 60 + SlotWidth + 34 + 128 + 50;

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
    private IReadOnlyList<Artwork>? _works;
    private int _resizeVersion;
    private double _lastHeight;

    public ExhibitionPage()
    {
        InitializeComponent();
        PlaqueApplyButton.Content = L10n.T("setWallpaper");
        PlaqueCloseButton.Content = L10n.T("close");
        PageModeButton.Content = L10n.T("pageMode");
        GalleryModeButton.Content = L10n.T("galleryMode");
        GalleryModeButton.BorderThickness = new Thickness(0, 0, 0, 1);
        SizeChanged += ExhibitionSizeChanged;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _controller = (WallpaperController)e.Parameter;
        var settings = _controller.Settings;
        SectionTitle.Text = settings.Album is { } album
            ? LocalSection.Catalog.Sections.FirstOrDefault(s => s.Id == album)?.Title
              ?? SwiftAlbum.All.FirstOrDefault(a => a.Id == album)?.Title
              ?? L10n.Source(settings.Source)
            : L10n.Source(settings.Source);
        SectionSubtitle.Text = L10n.T("galleryMode");
        try { await _controller.EnsureArtworksAsync(); }
        catch { return; }

        if (_controller == null) return;
        _controller.ArtworksChanged += CatalogueChanged;
        _works = _controller.Artworks;
        for (var wait = 0; wait < 10 && ActualHeight <= 100; wait++) await Task.Delay(100);
        await Task.Delay(180);
        _lastHeight = ActualHeight;
        if (_works == null) return;
        var pieces = BuildPieces(_works, PieceHeight());
        Corridor.ItemsSource = pieces;
        await Task.Delay(250);
        if (ReferenceEquals(Corridor.ItemsSource, pieces) && _controller?.Current is { } current && pieces.FirstOrDefault(p => p.Art?.Id == current.Id) is { } piece)
            await CenterOn(pieces, piece);
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        if (_controller != null) _controller.ArtworksChanged -= CatalogueChanged;
        _controller = null;
        _works = null;
        ++_resizeVersion;
        base.OnNavigatedFrom(e);
    }

    private void CatalogueChanged() => DispatcherQueue.TryEnqueue(() =>
    {
        if (_controller == null || ReferenceEquals(_works, _controller.Artworks)) return;
        _works = _controller.Artworks;
        _ = RebuildAfterResizeAsync(++_resizeVersion, PieceHeight());
    });

    private double PieceHeight()
    {
        var height = ActualHeight > 100 ? ActualHeight - 86 : 0;
        if (height <= 0 && (Application.Current as App)?.Main is { AppWindow: { } appWindow }) height = appWindow.Size.Height - 118;
        return Math.Max(320, height);
    }

    private List<ExhibitPiece> BuildPieces(IReadOnlyList<Artwork> works, double height)
    {
        var rooms = BuildRooms(works);
        var pieces = new List<ExhibitPiece>();
        for (var i = 0; i < rooms.Count; i++)
        {
            if (i > 0) pieces.Add(MakePiece(ExhibitPieceKind.Door, rooms[i].Style, height));
            pieces.Add(MakePiece(ExhibitPieceKind.Sign, rooms[i].Style, height, room: rooms[i], number: i + 1));
            foreach (var art in rooms[i].Works) pieces.Add(MakePiece(ExhibitPieceKind.Work, rooms[i].Style, height, art));
        }
        return pieces;
    }

    private void ExhibitionSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_works == null || Math.Abs(e.NewSize.Height - _lastHeight) < 1) return;
        var oldHeight = _lastHeight;
        _lastHeight = e.NewSize.Height;
        var version = ++_resizeVersion;
        _ = RebuildAfterResizeAsync(version, Math.Max(320, oldHeight - 16));
    }

    private async Task RebuildAfterResizeAsync(int version, double oldHeight)
    {
        await Task.Delay(300);
        if (version != _resizeVersion || _works == null) return;
        var viewer = FindScrollViewer(Corridor);
        var oldOffset = viewer?.HorizontalOffset ?? 0;
        // Preserve the work under the reader's gaze across inserts and resizing.
        string? anchor = null;
        double displacement = 0;
        if (viewer != null && oldOffset > 0)
        {
            var visible = new List<(ExhibitPiece Piece, FrameworkElement Element)>();
            CollectPieces(Corridor, visible);
            var nearest = visible.Where(v => v.Piece.Art != null)
                .Select(v => (Id: v.Piece.Art!.Id, Delta: FrameCenter(v.Element, v.Piece, viewer) - viewer.ViewportWidth / 2))
                .OrderBy(v => Math.Abs(v.Delta)).FirstOrDefault();
            (anchor, displacement) = nearest;
        }
        var height = PieceHeight();
        var pieces = BuildPieces(_works, height);
        Corridor.ItemsSource = pieces;
        await Task.Delay(150);
        if (version != _resizeVersion || oldHeight <= 0) return;
        if (anchor != null && pieces.FirstOrDefault(p => p.Art?.Id == anchor) is { } piece)
        {
            await CenterOn(pieces, piece, displacement);
            return;
        }
        FindScrollViewer(Corridor)?.ChangeView(Math.Max(0, oldOffset * height / oldHeight), null, null);
    }


    private static int PieceIndex(List<ExhibitPiece> pieces, ExhibitPiece piece)
    {
        var direct = pieces.IndexOf(piece);
        if (direct >= 0) return direct;
        if (piece.Art is { } art) return pieces.FindIndex(p => p.Art?.Id == art.Id);
        return -1;
    }

    private async Task CenterOn(List<ExhibitPiece> pieces, ExhibitPiece piece, double displacement = 0)
    {
        var index = pieces.IndexOf(piece);
        if (index < 0) return;
        ScrollViewer? viewer = null;
        for (var attempt = 0; attempt < 20; attempt++)
        {
            if (!ReferenceEquals(Corridor.ItemsSource, pieces)) return;
            viewer ??= FindScrollViewer(Corridor);
            if (viewer is not { ViewportWidth: > 0 })
            {
                viewer = null;
                await Task.Delay(100);
                continue;
            }
            var target = Math.Max(0, pieces.Take(index).Sum(p => p.Width) + piece.CenterX - viewer.ViewportWidth / 2 - displacement);
            viewer.ChangeView(target, null, null, true);
            await Task.Delay(100);
            if (FindScrollViewer(Corridor) != null) break;
        }
        if (viewer == null) return;
        for (var iteration = 0; iteration < 12; iteration++)
        {
            if (!ReferenceEquals(Corridor.ItemsSource, pieces)) return;
            var realized = new List<(ExhibitPiece Piece, FrameworkElement Element)>();
            CollectPieces(Corridor, realized);
            if (realized.Count == 0) return;
            var exactIndex = realized.FindIndex(x => ReferenceEquals(x.Piece, piece) || (x.Piece.Art != null && x.Piece.Art.Id == piece.Art?.Id));
            var anchorIndex = exactIndex >= 0 ? exactIndex : realized.Select((x, i) => (x, i)).OrderBy(x => Math.Abs(PieceIndex(pieces, x.x.Piece) - index)).First().i;
            var anchorPiece = realized[anchorIndex].Piece;
            var anchorElement = realized[anchorIndex].Element;
            var anchorPieceIndex = PieceIndex(pieces, anchorPiece);
            if (anchorPieceIndex < 0) return;
            var widthScale = anchorPiece.Width <= 0 ? 1 : anchorElement.ActualWidth / anchorPiece.Width;
            var center = FrameCenter(anchorElement, anchorPiece, viewer);
            var logicalDistance = index > anchorPieceIndex
                ? pieces.Skip(anchorPieceIndex).Take(index - anchorPieceIndex).Sum(p => p.Width) * widthScale
                : -pieces.Skip(index).Take(anchorPieceIndex - index).Sum(p => p.Width) * widthScale;
            var delta = center + logicalDistance - viewer.ViewportWidth / 2 - displacement;
            if (Math.Abs(delta) < 2 && exactIndex >= 0) return;
            viewer.ChangeView(Math.Max(0, viewer.HorizontalOffset + delta), null, null, true);
            await Task.Delay(120);
        }
    }

    private static double FrameCenter(FrameworkElement element, ExhibitPiece piece, ScrollViewer viewer) =>
        element.TransformToVisual(viewer).TransformPoint(
            new Windows.Foundation.Point(piece.CenterX * element.ActualWidth / piece.Width, 0)).X;

    private static void CollectPieces(DependencyObject root, List<(ExhibitPiece Piece, FrameworkElement Element)> found)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is ListViewItem { Content: ExhibitPiece piece, ActualWidth: > 0 } item)
                found.Add((piece, item));
            else CollectPieces(child, found);
        }
    }

    private static ScrollViewer? FindScrollViewer(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is ScrollViewer viewer) return viewer;
            if (FindScrollViewer(child) is { } found) return found;
        }
        return null;
    }

    private sealed record Room(string Title, string Subtitle, GalleryStyle Style, List<Artwork> Works);

    private List<Room> BuildRooms(IReadOnlyList<Artwork> works)
    {
        if (works.Count > 0 && LocalSection.For(works[0]) is { } section)
            return [new Room(section.Title, L10n.F("worksCount", works.Count),
                _controller!.Tone == WallTone.Light ? section.Day.Style : section.Night.Style, works.ToList())];
        if (works.Count > 0 && SwiftAlbum.For(works[0]) is { } album)
            return [new Room(album.Title, L10n.F("worksCount", works.Count),
                _controller!.Tone == WallTone.Light ? album.Day : album.Night, works.ToList())];

        IEnumerable<(string Title, List<Artwork> Works)> groups;
        if (works.Any(a => a.Source.Group() == SourceGroup.Art && a.Year != null))
        {
            groups = works.GroupBy(a => a.Year == null ? int.MaxValue : Era.Bucket(a.Year.Value)).OrderBy(g => g.Key)
                .Select(g => (g.Key == int.MaxValue ? L10n.T("undated") : L10n.F("centuryLong", g.Key / 100 + 1), g.OrderBy(a => a.Year ?? 0).ToList()));
        }
        else if (works.Any(a => a.Genre != null))
        {
            groups = works.GroupBy(a => a.Genre ?? Genre.Other).OrderByDescending(g => g.Count())
                .Select(g => (g.Key, g.ToList()));
        }
        else groups = [(L10n.T("all"), works.ToList())];

        return groups.Select(g =>
        {
            var style = g.Works.Count == 0 ? GalleryStyle.Floater : g.Works.Select(a => Curator.Recommend(a, _controller!.Tone).Style).GroupBy(s => s).OrderByDescending(x => x.Count()).First().Key;
            return new Room(g.Title, L10n.F("worksCount", g.Works.Count), style, g.Works);
        }).ToList();
    }

    private static ExhibitPiece MakePiece(ExhibitPieceKind kind, GalleryStyle style, double height, Artwork? art = null, Room? room = null, int number = 0)
    {
        var look = style.Look();
        var dark = IsDark(look.Wall);
        var item = art == null ? null : new ArtworkItem(art);
        var piece = new ExhibitPiece
        {
            Kind = kind,
            Height = height,
            Art = art,
            Title = kind == ExhibitPieceKind.Sign ? room?.Title ?? "" : item?.Title ?? "",
            Artist = item?.Artist ?? "",
            Date = art?.Date ?? "",
            RoomNumber = kind == ExhibitPieceKind.Sign ? L10n.F("roomNumber", number) : "",
            Subtitle = room?.Subtitle ?? "",
            StyleName = kind == ExhibitPieceKind.Sign ? L10n.F("curatorChoice", style) : "",
            Thumb = item?.Thumb,
            WallBrush = ExhibitPiece.Brush(look.Wall),
            FloorBrush = ExhibitPiece.Brush(look.Floor.Bottom),
            InkBrush = ExhibitPiece.Brush(dark ? 0xE8E8E8u : 0x181818u),
            FrameBrush = ExhibitPiece.Brush(look.Frame ?? 0x262220u),
            MatBrush = ExhibitPiece.Brush(look.Mat ?? look.Wall),
            LabelBrush = ExhibitPiece.Brush(0xF4EFE5u),
            LabelInkBrush = ExhibitPiece.Brush(0x25221Eu),
            FrameW = look.FrameW,
            MatW = look.MatW,
        };
        if (item?.Thumb is { } thumb)
        {
            void UpdateAspect()
            {
                if (thumb.PixelWidth > 0 && thumb.PixelHeight > 0) piece.Aspect = (double)thumb.PixelWidth / thumb.PixelHeight;
            }
            thumb.ImageOpened += (_, _) => UpdateAspect();
            UpdateAspect();
        }
        return piece;
    }

    private static bool IsDark(uint rgb)
    {
        var r = (rgb >> 16) & 255;
        var g = (rgb >> 8) & 255;
        var b = rgb & 255;
        return (r * 299 + g * 587 + b * 114) / 1000 < 115;
    }

    private void PageModeClicked(object sender, RoutedEventArgs e)
    {
        if (Application.Current is App app) app.Main?.Navigate("browse");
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
