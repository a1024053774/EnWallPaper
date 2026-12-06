using EnWallPaper.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;

namespace EnWallPaper.App;

public sealed partial class ExhibitionPage : Page
{
    private WallpaperController? _controller;

    public ExhibitionPage() => InitializeComponent();

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _controller = (WallpaperController)e.Parameter;
        IReadOnlyList<Artwork> works;
        try { works = await _controller.EnsureArtworksAsync(); }
        catch { return; }
        Rooms.Children.Clear();
        var groups = works.GroupBy(a => a.Source.Group() == SourceGroup.Art ? CenturyName(a.Year) : (a.Genre ?? "other")).OrderBy(g => g.Key);
        foreach (var group in groups)
        {
            Rooms.Children.Add(new TextBlock { Text = group.Key, FontSize = 22, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            var scroll = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
            var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
            scroll.Content = panel;
            foreach (var art in group) panel.Children.Add(Card(art));
            Rooms.Children.Add(scroll);
        }
    }

    private static Windows.UI.Color Color(Rgb rgb) => Windows.UI.Color.FromArgb(255, (byte)(rgb.R * 255), (byte)(rgb.G * 255), (byte)(rgb.B * 255));

    private static string CenturyName(int? year) => year == null ? "未分年代 Unknown" : $"{year.Value / 100 + 1} 世纪 Century";

    private FrameworkElement Card(Artwork art)
    {
        var item = new ArtworkItem(art);
        var pick = Curator.Recommend(art);
        var wall = new SolidColorBrush(Color(Rgb.Hex(pick.Style.Look().Wall)));
        var frame = new Border { Width = 210, Padding = new Thickness(12), Background = wall, CornerRadius = new CornerRadius(2) };
        var stack = new StackPanel { Spacing = 5 };
        stack.Children.Add(new Image { Source = item.Thumb, Height = 105, Stretch = Stretch.Uniform });
        stack.Children.Add(new TextBlock { Text = item.Title, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 12 });
        stack.Children.Add(new TextBlock { Text = item.Artist, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 11, Opacity = .8 });
        frame.Child = stack;
        var button = new Button { Padding = new Thickness(0), Background = null, BorderThickness = new Thickness(0), Content = frame, HorizontalAlignment = HorizontalAlignment.Left };
        async void Apply()
        {
            if ((Application.Current as App)?.Main is { } main) await main.ApplyArtworkAsync(art);
        }
        button.Click += (_, _) => Apply();
        frame.DoubleTapped += (_, _) => Apply();
        return button;
    }
}
