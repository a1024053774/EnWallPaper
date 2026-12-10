using EnWallPaper.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.System;

namespace EnWallPaper.App;

public sealed partial class BrowsePage : Page
{
    private WallpaperController? _controller;
    private IReadOnlyList<Artwork> _all = [];
    private readonly List<ArtworkItem> _visible = [];
    private bool _ready;

    public BrowsePage()
    {
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _controller = (WallpaperController)e.Parameter;
        _controller.ArtworksChanged += ControllerArtworksChanged;
        SearchBox.PlaceholderText = L10n.Chinese ? "搜索画家、作品" : "Search artists and works";
        GenreBox.Header = L10n.T("genre"); MovementBox.Header = L10n.T("movement"); ArtistBox.Header = L10n.T("artist"); CenturyBox.Header = L10n.T("era"); CountryBox.Header = L10n.T("country");
        ApplyButton.Content = L10n.T("setWallpaper");
        UserOnlyButton.Content = L10n.Chinese ? "自加" : "User-added";
        RemoveUserButton.Content = L10n.Chinese ? "移除自加作品" : "Remove user-added";
        LoadStatus.Text = L10n.T("loading") + "…";
        try
        {
            _all = await _controller.EnsureArtworksAsync();
        }
        catch (Exception ex)
        {
            LoadStatus.Text = (L10n.Chinese ? "来源加载失败：" : "Source failed: ") + ex.Message;
            return;
        }
        FillFilters();
        _ready = true;
        ApplyFilters();
        LoadStatus.Text = L10n.Chinese ? $"{_all.Count} 件作品" : $"{_all.Count} works";
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        if (_controller != null) _controller.ArtworksChanged -= ControllerArtworksChanged;
        base.OnNavigatedFrom(e);
    }

    private void ControllerArtworksChanged()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_controller == null || !_ready) return;
            _all = _controller.Artworks;
            FillFilters();
            ApplyFilters();
            LoadStatus.Text = L10n.Chinese ? $"{_all.Count} 件作品" : $"{_all.Count} works";
        });
    }

    private void FillFilters()
    {
        static void Fill(ComboBox box, IEnumerable<string?> values, string first)
        {
            box.Items.Clear();
            box.Items.Add(first);
            foreach (var v in values.Where(v => !string.IsNullOrWhiteSpace(v)).Distinct().OrderBy(v => v).Take(200)) box.Items.Add(v);
            box.SelectedIndex = 0;
        }
        Fill(GenreBox, _all.Select(a => a.Genre == null ? null : L10n.Genre(a.Genre)), L10n.Chinese ? "全部题材" : "All subjects");
        Fill(MovementBox, _all.Select(a => a.Movement), L10n.Chinese ? "全部流派" : "All movements");
        Fill(ArtistBox, _all.Select(a => a.ArtistZh ?? a.Artist), L10n.Chinese ? "全部画家" : "All painters");
        Fill(CenturyBox, _all.Select(Century), L10n.Chinese ? "全部世纪" : "All centuries");
        Fill(CountryBox, _all.SelectMany(Countries.Of).Distinct().Select(id => Countries.Label(id, L10n.Chinese)), L10n.T("map.all"));
        var hasUserWorks = _controller?.Settings.Source == SourceID.Masterpieces && _controller.UserQids.Count > 0;
        if (!hasUserWorks) UserOnlyButton.IsChecked = false;
        UserOnlyButton.Visibility = hasUserWorks ? Visibility.Visible : Visibility.Collapsed;
    }

    private void FiltersChanged(object sender, object e) => ApplyFilters();

    private void ApplyFilters()
    {
        if (!_ready || _controller == null) return;
        string? Selected(ComboBox box) => box.SelectedIndex > 0 ? box.SelectedItem as string : null;
        var query = SearchBox.Text.Trim();
        bool Match(Artwork a)
        {
            if (Selected(GenreBox) is { } g && (a.Genre == null || L10n.Genre(a.Genre) != g)) return false;
            if (Selected(MovementBox) is { } m && a.Movement != m) return false;
            if (Selected(ArtistBox) is { } artist && (a.ArtistZh ?? a.Artist) != artist) return false;
            if (Selected(CenturyBox) is { } century && Century(a) != century) return false;
            if (Selected(CountryBox) is { } country && !Countries.Of(a).Select(id => Countries.Label(id, L10n.Chinese)).Contains(country)) return false;
            if (UserOnlyButton.IsChecked == true && (a.Source != SourceID.Masterpieces || _controller == null || !_controller.UserQids.Contains(WallpaperController.QidOf(a)))) return false;
            if (query.Length == 0) return true;
            var haystack = PainterNames.RemoveDiacritics(string.Join(' ', a.Title, a.TitleZh, a.Artist, a.ArtistZh, a.Movement, a.Date)).ToLowerInvariant();
            return haystack.Contains(PainterNames.RemoveDiacritics(query).ToLowerInvariant());
        }
        _visible.Clear();
        _visible.AddRange(_all.Where(Match).Take(300).Select(a => new ArtworkItem(a)));
        ItemsList.ItemsSource = null;
        ItemsList.ItemsSource = _visible;
        if (_visible.Count > 0) ItemsList.SelectedIndex = 0;
        else Show(null);
    }

    private static string? Century(Artwork a) => a.Year == null ? null : L10n.Chinese ? $"{(a.Year.Value - 1) / 100 + 1} 世纪" : $"{(a.Year.Value - 1) / 100 + 1}th c.";

    private void SelectionChanged(object sender, SelectionChangedEventArgs e) => Show(ItemsList.SelectedItem as ArtworkItem);

    private void Show(ArtworkItem? item)
    {
        HeroImage.Source = item?.Thumb;
        HeroTitle.Text = item?.Title ?? (L10n.Chinese ? "没有结果" : "No result");
        HeroMeta.Text = item?.Meta ?? "";
        HeroSummary.Text = item?.Summary ?? "";
        EditNoteButton.Visibility = item?.Art.Source == SourceID.Local ? Visibility.Visible : Visibility.Collapsed;
        RemoveUserButton.Visibility = item != null && _controller != null && item.Art.Source == SourceID.Masterpieces && _controller.UserQids.Contains(WallpaperController.QidOf(item.Art)) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UserOnlyClicked(object sender, RoutedEventArgs e) => ApplyFilters();

    private async void RemoveUserClicked(object sender, RoutedEventArgs e)
    {
        if (ItemsList.SelectedItem is not ArtworkItem item || _controller == null) return;
        try
        {
            await _controller.RemoveUserWorkAsync(item.Art);
            _all = _controller.Artworks;
            FillFilters();
            ApplyFilters();
        }
        catch (Exception ex)
        {
            LoadStatus.Text = (L10n.Chinese ? "移除失败：" : "Remove failed: ") + ex.Message;
        }
    }

    private async void EditNoteClicked(object sender, RoutedEventArgs e)
    {
        if (ItemsList.SelectedItem is not ArtworkItem item || item.Art.Source != SourceID.Local || _controller == null) return;
        var note = LocalNotes.For(item.Art);
        var artist = new TextBox { Header = L10n.T("artist"), Text = note.Artist };
        var title = new TextBox { Header = L10n.Chinese ? "名称" : "Title", Text = note.Title };
        var date = new TextBox { Header = L10n.T("year"), Text = note.Date };
        var credit = new TextBox { Header = L10n.T("collection"), Text = note.Credit };
        var summary = new TextBox { Header = L10n.T("label"), Text = note.Summary, AcceptsReturn = true, Height = 120, TextWrapping = TextWrapping.Wrap };
        var panel = new StackPanel { Spacing = 10, MinWidth = 430 };
        panel.Children.Add(new TextBlock { Text = item.Art.ImageUrl.LocalPath, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = new SolidColorBrush(Microsoft.UI.Colors.Gray) });
        foreach (var child in new FrameworkElement[] { artist, title, date, credit, summary }) panel.Children.Add(child);
        panel.Children.Add(new TextBlock { Text = L10n.Chinese ? "只保存在本机，不改动图片文件。" : "Saved locally; the image file is not changed.", TextWrapping = TextWrapping.Wrap });
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = L10n.Chinese ? "编辑信息" : "Edit info",
            Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
            PrimaryButtonText = L10n.T("save"),
            CloseButtonText = L10n.Chinese ? "取消" : "Cancel",
            DefaultButton = ContentDialogButton.Primary,
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        LocalNotes.Save(new LocalNote
        {
            Artist = artist.Text.Trim(),
            Title = title.Text.Trim(),
            Date = date.Text.Trim(),
            Credit = credit.Text.Trim(),
            Summary = summary.Text.Trim(),
        }, item.Art);
        var editedId = item.Art.Id;
        _all = await _controller.EnsureArtworksAsync(refresh: true);
        FillFilters();
        ApplyFilters();
        var edited = _all.FirstOrDefault(a => a.Id == editedId);
        var visible = _visible.FirstOrDefault(a => a.Art.Id == editedId);
        if (visible != null)
        {
            ItemsList.SelectedItem = visible;
            Show(visible);
        }
        if (edited != null && Application.Current is App app && app.Main != null) await app.Main.RefreshArtworkAsync(edited);
    }

    private async void ApplyClicked(object sender, RoutedEventArgs e) => await ApplySelected();
    private async void ItemDoubleTapped(object sender, DoubleTappedRoutedEventArgs e) => await ApplySelected();

    private async void ItemsKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter) await ApplySelected();
        else if (e.Key == VirtualKey.Left && ItemsList.SelectedIndex > 0) ItemsList.SelectedIndex--;
        else if (e.Key == VirtualKey.Right && ItemsList.SelectedIndex < _visible.Count - 1) ItemsList.SelectedIndex++;
    }

    private async Task ApplySelected()
    {
        if (ItemsList.SelectedItem is ArtworkItem item && Application.Current is App app && app.Main != null)
            await app.Main.ApplyArtworkAsync(item.Art);
    }
}
