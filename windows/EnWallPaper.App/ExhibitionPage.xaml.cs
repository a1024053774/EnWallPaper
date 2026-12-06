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
            var list = new ListView
            {
                ItemsSource = group.Select(a => new ArtworkItem(a)).ToArray(),
                ItemTemplate = (DataTemplate)Resources["ArtworkCardTemplate"],
                ItemsPanel = (ItemsPanelTemplate)Resources["HorizontalPanel"],
                SelectionMode = ListViewSelectionMode.None,
                IsItemClickEnabled = false,
                Height = 178,
            };
            ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Visible);
            ScrollViewer.SetVerticalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
            ScrollViewer.SetHorizontalScrollMode(list, ScrollMode.Enabled);
            Rooms.Children.Add(list);
        }
    }

    private static string CenturyName(int? year) => year == null ? "未分年代 Unknown" : $"{year.Value / 100 + 1} 世纪 Century";

    private void CardClick(object sender, RoutedEventArgs e) => Apply((ArtworkItem)((FrameworkElement)sender).DataContext);

    private void CardDoubleTapped(object sender, Microsoft.UI.Xaml.Input.DoubleTappedRoutedEventArgs e) => Apply((ArtworkItem)((FrameworkElement)sender).DataContext);

    private static async void Apply(ArtworkItem item)
    {
        if ((Application.Current as App)?.Main is { } main) await main.ApplyArtworkAsync(item.Art);
    }
}
