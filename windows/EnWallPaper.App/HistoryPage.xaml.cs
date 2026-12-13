using EnWallPaper.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;

namespace EnWallPaper.App;

public sealed partial class HistoryPage : Page
{
    private WallpaperController? _controller;
    private List<(string Name, int Count)> _groupShapes = [];

    public HistoryPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _controller = (WallpaperController)e.Parameter;
        SourceBox.Items.Clear();
        SearchBox.PlaceholderText = L10n.T("searchHistory");
        SourceBox.Header = L10n.T("sources");
        BrowseButton.Content = L10n.T("browse");
        ApplyButton.Content = L10n.T("setWallpaper");
        SourceBox.Items.Add(L10n.T("all"));
        foreach (var s in _controller.History.Select(h => Section(h.Art)).Distinct().Order()) SourceBox.Items.Add(s);
        SourceBox.SelectedIndex = 0;
        ApplyFilters();
    }

    private sealed class Group
    {
        public required string Name { get; init; }
        public required List<Row> Items { get; init; }
    }

    private sealed class Row
    {
        public HistoryEntry Entry { get; }
        public string DeleteText => L10n.T("delete");
        public string Title => L10n.Chinese && !string.IsNullOrWhiteSpace(Entry.Art.TitleZh) ? Entry.Art.TitleZh! : Entry.Art.Title;
        public string Meta => string.Join(" · ", new[] { (L10n.Chinese ? Entry.Art.ArtistZh ?? Entry.Art.Artist : Entry.Art.Artist), Entry.Art.Date, Entry.Art.Source.ToString(), Entry.AppliedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm") }.Where(x => !string.IsNullOrWhiteSpace(x)));
        public string Day => Entry.AppliedAt.ToLocalTime().ToString("dddd, MMM d");
        public BitmapImage? Thumb { get; }
        public Row(HistoryEntry entry)
        {
            Entry = entry;
            try { Thumb = new BitmapImage(entry.Art.ThumbUrl ?? entry.Art.ImageUrl); } catch { Thumb = null; }
        }
    }

    private void FiltersChanged(object sender, object e) => ApplyFilters();

    private static string Section(Artwork art) =>
        LocalSection.For(art)?.Title ?? (SwiftAlbum.For(art) == null ? L10n.Source(art.Source) : L10n.T("swiftGallery"));

    private void ApplyFilters()
    {
        if (_controller == null) return;
        var query = PainterNames.RemoveDiacritics(SearchBox.Text.Trim()).ToLowerInvariant();
        var sourceName = SourceBox.SelectedIndex > 0 ? SourceBox.SelectedItem as string : null;
        var normalized = query;
        var rows = _controller.History
            .Where(h => (sourceName == null || Section(h.Art) == sourceName) &&
                (query.Length == 0 || PainterNames.RemoveDiacritics(h.Art.Title + " " + h.Art.TitleZh + " " + h.Art.Artist + " " + h.Art.ArtistZh).ToLowerInvariant().Contains(normalized)))
            .OrderByDescending(h => h.AppliedAt)
            .Select(h => new Row(h))
            .ToList();
        static string GroupName(DateTimeOffset at)
        {
            var day = at.ToLocalTime().Date;
            var today = DateTime.Now.Date;
            if (day == today) return L10n.T("today");
            if (day == today.AddDays(-1)) return L10n.T("yesterday");
            var week = (int)today.DayOfWeek; if (week == 0) week = 7;
            if (day >= today.AddDays(-(week - 1)) && day < today.AddDays(-1)) return L10n.T("thisWeek");
            return day.ToString(L10n.T("mmmmYyyy"));
        }
        var groups = rows.GroupBy(r => GroupName(r.Entry.AppliedAt)).Select(g => new Group { Name = g.Key, Items = g.ToList() }).ToList();
        _groupShapes = groups.Select(g => (g.Name, g.Items.Count)).ToList();
        UpdateStickyHeader(0);
        HistoryList.ItemsSource = new Microsoft.UI.Xaml.Data.CollectionViewSource { Source = groups, IsSourceGrouped = true, ItemsPath = new Microsoft.UI.Xaml.PropertyPath("Items") }.View;
    }


    private void HistoryLoaded(object sender, RoutedEventArgs e)
    {
        if (FindDescendant<ScrollViewer>(HistoryList) is { } viewer) viewer.ViewChanged += (_, args) => UpdateStickyHeader(viewer.VerticalOffset);
    }

    private static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(root, i);
            if (child is T found) return found;
            if (FindDescendant<T>(child) is { } nested) return nested;
        }
        return null;
    }

    private void UpdateStickyHeader(double offset)
    {
        const double headerHeight = 32;
        const double rowHeight = 84;
        var current = _groupShapes.FirstOrDefault().Name;
        var y = 0.0;
        foreach (var group in _groupShapes)
        {
            var end = y + headerHeight + group.Count * rowHeight;
            if (offset < end) { current = group.Name; break; }
            y = end;
        }
        StickyHeaderText.Text = current;
        StickyHeader.Visibility = _groupShapes.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void BrowseClicked(object sender, RoutedEventArgs e)
    {
        if (HistoryList.SelectedItem is not Row row || _controller == null) return;
        var art = row.Entry.Art;
        var album = LocalSection.For(art)?.Id ?? SwiftAlbum.For(art)?.Id;
        await _controller.ChangeSettingsAsync(_controller.Settings with
        {
            Source = album == null ? art.Source : SourceID.Local, Album = album
        }, reloadSource: true);
        (Application.Current as App)?.Main?.Navigate("browse", row.Entry);
    }

    private async void ApplyClicked(object sender, RoutedEventArgs e) => await ApplySelected();
    private async void ItemDoubleTapped(object sender, DoubleTappedRoutedEventArgs e) => await ApplySelected();

    private async Task ApplySelected()
    {
        if (HistoryList.SelectedItem is Row row && Application.Current is App app && app.Main != null)
            await app.Main.ApplyArtworkAsync(row.Entry.Art);
    }

    private void RowRightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: Row row } element || _controller == null) return;
        var menu = new MenuFlyout();
        var delete = new MenuFlyoutItem { Text = L10n.T("delete") };
        delete.Click += async (_, _) => { await _controller.DeleteHistoryAsync(row.Entry); ApplyFilters(); };
        menu.Items.Add(delete);
        menu.ShowAt(element, e.GetPosition(element));
        e.Handled = true;
    }

    private async void DeleteClicked(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Row row } && _controller != null)
        {
            await _controller.DeleteHistoryAsync(row.Entry);
            ApplyFilters();
        }
    }
}
