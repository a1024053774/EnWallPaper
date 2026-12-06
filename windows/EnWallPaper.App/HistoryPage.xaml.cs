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

    public HistoryPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _controller = (WallpaperController)e.Parameter;
        SourceBox.Items.Clear();
        SourceBox.Items.Add("全部来源 All sources");
        foreach (var s in _controller.History.Select(h => h.Art.Source).Distinct().OrderBy(s => s.ToString())) SourceBox.Items.Add(s.ToString());
        SourceBox.SelectedIndex = 0;
        ApplyFilters();
    }

    private sealed class Row
    {
        public HistoryEntry Entry { get; }
        public string Title => string.IsNullOrWhiteSpace(Entry.Art.TitleZh) ? Entry.Art.Title : Entry.Art.TitleZh!;
        public string Meta => string.Join(" · ", new[] { Entry.Art.ArtistZh ?? Entry.Art.Artist, Entry.Art.Date, Entry.Art.Source.ToString(), Entry.AppliedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm") }.Where(x => !string.IsNullOrWhiteSpace(x)));
        public string Day => Entry.AppliedAt.ToLocalTime().ToString("dddd, MMM d");
        public BitmapImage? Thumb { get; }
        public Row(HistoryEntry entry)
        {
            Entry = entry;
            try { Thumb = new BitmapImage(entry.Art.ThumbUrl ?? entry.Art.ImageUrl); } catch { Thumb = null; }
        }
    }

    private void FiltersChanged(object sender, object e) => ApplyFilters();

    private void ApplyFilters()
    {
        if (_controller == null) return;
        var query = SearchBox.Text.Trim().ToLowerInvariant();
        var source = SourceBox.SelectedIndex > 0 ? SourceBox.SelectedItem as string : null;
        var rows = _controller.History
            .Where(h => (source == null || h.Art.Source.ToString() == source) &&
                (query.Length == 0 || (h.Art.Title + " " + h.Art.TitleZh + " " + h.Art.Artist).ToLowerInvariant().Contains(query)))
            .OrderByDescending(h => h.AppliedAt)
            .Select(h => new Row(h))
            .ToList();
        HistoryList.ItemsSource = rows;
    }

    private async void ApplyClicked(object sender, RoutedEventArgs e) => await ApplySelected();
    private async void ItemDoubleTapped(object sender, DoubleTappedRoutedEventArgs e) => await ApplySelected();

    private async Task ApplySelected()
    {
        if (HistoryList.SelectedItem is Row row && Application.Current is App app && app.Main != null)
            await app.Main.ApplyArtworkAsync(row.Entry.Art);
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
