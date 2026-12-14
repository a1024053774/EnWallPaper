using EnWallPaper.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Documents;
using Windows.System;

namespace EnWallPaper.App;

public sealed partial class BrowsePage : Page
{
    private WallpaperController? _controller;
    private IReadOnlyList<Artwork> _all = [];
    private readonly List<ArtworkItem> _visible = [];
    private bool _ready;
    private Artwork? _historyArt;
    private Dictionary<Artwork, string>? _searchText;
    private int _searchIndexVersion;
    private int _filterVersion;
    private bool _suspendFilters;
    private string? _loadedSourceKey;
    private static BrowseSnapshot? _snapshot;

    private sealed record BrowseSnapshot(string SourceKey, string Query, bool UserOnly, string? Genre, string? Movement, string? Artist, string? Century, string? Country, string? SelectedId, bool MapOpen, string? MapCountry);

    public BrowsePage()
    {
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        var focus = e.Parameter as HistoryEntry;
        _controller = focus == null ? (WallpaperController)e.Parameter : ((App)Application.Current).Main!.Controller;
        _loadedSourceKey = SourceKey(_controller);
        _controller.ArtworksChanged += ControllerArtworksChanged;
        AlbumBox.Items.Clear();
        foreach (var album in SwiftAlbum.All)
            AlbumBox.Items.Add(new ComboBoxItem { Content = album.Title, Tag = album.Id });
        SearchBox.PlaceholderText = L10n.T("searchArtistsAndWorks");
        ApplyButton.Content = L10n.T("setWallpaper");
        UserOnlyButton.Content = L10n.T("userAdded");
        RemoveUserButton.Content = L10n.T("removeUserAdded");
        EditNoteButton.Content = L10n.T("editInfo");
        PreviousButton.Content = "← " + L10n.T("previous");
        NextButton.Content = L10n.T("next") + " →";
        PageModeButton.Content = L10n.T("pageMode");
        GalleryModeButton.Content = L10n.T("galleryMode");
        RefreshButton.Content = L10n.T("refresh");
        ClearFiltersButton.Content = L10n.T("clear");
        MoreWorksText.Text = L10n.T("moreWorks").ToUpperInvariant();
        CuratorKicker.Text = L10n.T("curatorNote").ToUpperInvariant();
        KeyHint.Text = L10n.T("browseHint");
        LoadStatus.Text = L10n.T("loading") + "…";
        try
        {
            _all = await _controller.EnsureArtworksAsync();
        }
        catch (Exception ex)
        {
            if (focus != null)
            {
                _all = [focus.Art];
                RefreshRows(focus.Art.Id);
            }
            LoadStatus.Text = (L10n.T("sourceFailed")) + ex.Message;
            return;
        }
        if (_controller.Settings.Source == SourceID.NatGeo) _ = _controller.CollectArchiveAsync();
        if (focus != null) _snapshot = null;
        _historyArt = focus?.Art;
        RefreshRows(_historyArt?.Id);
        if (focus == null) RestoreBrowseState();
        if (_historyArt?.Source is SourceID.Masterpieces or SourceID.Local || _controller.Settings.Album != null)
            _historyArt = null;
        LoadStatus.Text = "";
        UpdateSectionHeader();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        if (_controller != null)
        {
            _snapshot = new BrowseSnapshot(_loadedSourceKey ?? SourceKey(_controller), SearchBox.Text, UserOnlyButton.IsChecked == true,
                SelectedKey(GenreBox), SelectedKey(MovementBox), SelectedKey(ArtistBox), SelectedKey(CenturyBox), SelectedKey(CountryBox),
                (ItemsList.SelectedItem as ArtworkItem)?.Art.Id, MapToggle.IsChecked == true,
                (MapCountries.SelectedItem as ComboBoxItem)?.Tag as string);
            _controller.ArtworksChanged -= ControllerArtworksChanged;
        }
        _ready = false;
        Interlocked.Increment(ref _filterVersion);
        base.OnNavigatedFrom(e);
    }

    private async void AlbumChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || _controller == null || AlbumBox.SelectedItem is not ComboBoxItem { Tag: string album } ||
            _controller.Settings.Album == null || _controller.Settings.Album == album) return;
        await _controller.ChangeSettingsAsync(_controller.Settings with { Album = album }, reloadSource: true);
        _loadedSourceKey = SourceKey(_controller);
        (Application.Current as App)?.Main?.RefreshSections();
        _historyArt = null;
        SearchBox.Text = "";
        _all = [];
        ApplyFilters();
        await _controller.EnsureArtworksAsync();
    }

    private void ControllerArtworksChanged()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_controller == null || !_ready || ReferenceEquals(_all, _controller.Artworks)) return;
            var selected = (ItemsList.SelectedItem as ArtworkItem)?.Art.Id;
            _all = _controller.Artworks;
            RefreshRows(selected);
            LoadStatus.Text = "";
            UpdateSectionHeader();
        });
    }

    private void RefreshRows(string? selected)
    {
        // A rotating source can drop yesterday's work while its history entry is still open.
        if (_historyArt is { } work && !_all.Any(a => a.Id == work.Id))
            _all = _all.Prepend(work).ToArray();
        _ready = false;
        IndexSearchText();
        FillFilters();
        _ready = true;
        ApplyFilters();
        if (selected != null && _visible.FirstOrDefault(i => i.Art.Id == selected) is { } row)
        {
            ItemsList.SelectedItem = row;
            ItemsList.ScrollIntoView(row);
        }
    }

    private void UpdateSectionHeader()
    {
        if (_controller == null) return;
        var settings = _controller.Settings;
        var title = settings.Album is { } album
            ? LocalSection.Catalog.Sections.FirstOrDefault(s => s.Id == album)?.Title
              ?? SwiftAlbum.All.FirstOrDefault(a => a.Id == album)?.Title
              ?? L10n.Source(settings.Source)
            : L10n.Source(settings.Source);
        SectionTitle.Text = title;
        CountText.Text = "( " + L10n.F("worksCount", _visible.Count) + " )";
        SourceNote.Text = settings.Album == null ? L10n.Source(settings.Source) : L10n.T("customSection");
        KeyHint.Visibility = _visible.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        PageModeButton.BorderThickness = new Thickness(0, 0, 0, 1);
        PageModeButton.Margin = new Thickness(0);
        GalleryModeButton.BorderThickness = new Thickness(0);
        GalleryModeButton.Margin = new Thickness(0, 0, 0, 1);
    }

    private void GalleryModeClicked(object sender, RoutedEventArgs e)
    {
        if (Application.Current is App app) app.Main?.Navigate("exhibition");
    }

    private async void RefreshClicked(object sender, RoutedEventArgs e)
    {
        if (_controller == null) return;
        LoadStatus.Text = L10n.T("loading") + "…";
        try
        {
            _all = await _controller.EnsureArtworksAsync(refresh: true);
            RefreshRows((ItemsList.SelectedItem as ArtworkItem)?.Art.Id);
            LoadStatus.Text = "";
        }
        catch (Exception ex)
        {
            LoadStatus.Text = L10n.T("sourceFailed") + ex.Message;
        }
    }

    private void ClearFiltersClicked(object sender, RoutedEventArgs e)
    {
        SearchBox.Text = "";
        UserOnlyButton.IsChecked = false;
        GenreBox.SelectedIndex = MovementBox.SelectedIndex = ArtistBox.SelectedIndex = CenturyBox.SelectedIndex = CountryBox.SelectedIndex = 0;
        ApplyFilters();
    }

    private void PreviousClicked(object sender, RoutedEventArgs e)
    {
        if (ItemsList.SelectedIndex > 0) ItemsList.SelectedIndex--;
    }

    private void NextClicked(object sender, RoutedEventArgs e)
    {
        if (ItemsList.SelectedIndex < _visible.Count - 1) ItemsList.SelectedIndex++;
    }

    private void PageModeClicked(object sender, RoutedEventArgs e)
    {
        MapToggle.IsChecked = false;
        ShowAtlas();
    }

    private static string SourceKey(WallpaperController controller) => controller.Settings.Source + "|" + controller.Settings.Album;

    private void RestoreBrowseState()
    {
        if (_controller == null || _snapshot is not { } state || state.SourceKey != (_loadedSourceKey ?? SourceKey(_controller))) return;
        _suspendFilters = true;
        SearchBox.Text = state.Query;
        UserOnlyButton.IsChecked = state.UserOnly;
        SelectKey(GenreBox, state.Genre);
        SelectKey(MovementBox, state.Movement);
        SelectKey(ArtistBox, state.Artist);
        SelectKey(CenturyBox, state.Century);
        SelectKey(CountryBox, state.Country);
        _suspendFilters = false;
        ApplyFilters();
        if (state.SelectedId != null && _visible.FirstOrDefault(i => i.Art.Id == state.SelectedId) is { } row)
        {
            ItemsList.SelectedItem = row;
            ItemsList.ScrollIntoView(row);
        }
        MapToggle.IsChecked = state.MapOpen && MapToggle.Visibility == Visibility.Visible;
        if (MapToggle.IsChecked == true)
        {
            ShowAtlas();
            if (state.MapCountry != null && MapCountries.Items.OfType<ComboBoxItem>().FirstOrDefault(i => Equals(i.Tag, state.MapCountry)) is { } country)
                MapCountries.SelectedItem = country;
        }
    }

    private static string? SelectedKey(ComboBox box) =>
        box.SelectedIndex > 0 && box.SelectedItem is ComboBoxItem { Tag: string key } ? key : null;

    private static void SelectKey(ComboBox box, string? key)
    {
        box.SelectedItem = key == null ? null : box.Items.OfType<ComboBoxItem>().FirstOrDefault(i => Equals(i.Tag, key));
        if (box.SelectedItem == null) box.SelectedIndex = 0;
    }

    private void FillFilters()
    {
        static void Fill(ComboBox box, IEnumerable<(string? Key, string? Label)> values, string first)
        {
            var previous = SelectedKey(box);
            box.Items.Clear();
            box.Items.Add(new ComboBoxItem { Content = first, Tag = "" });
            foreach (var value in values.Where(v => !string.IsNullOrWhiteSpace(v.Key) && !string.IsNullOrWhiteSpace(v.Label))
                         .GroupBy(v => v.Key!).Select(g => g.First()).OrderBy(v => v.Label))
                box.Items.Add(new ComboBoxItem { Content = value.Label, Tag = value.Key });
            SelectKey(box, previous);
        }
        Fill(GenreBox, _all.Select(a => (a.Genre, a.Genre == null ? null : L10n.Genre(a.Genre))), L10n.T("allSubjects"));
        Fill(MovementBox, _all.Select(a => (a.Movement, a.Movement)), L10n.T("allMovements"));
        Fill(ArtistBox, _all.Select(a => (ArtistKey(a), ArtistLabel(a))), L10n.T("allPainters"));
        Fill(CenturyBox, _all.Select(a => (CenturyKey(a), Century(a))), L10n.T("allCenturies"));
        Fill(CountryBox, _all.SelectMany(Countries.Of).Distinct().Select(id => ((string?)id, (string?)Countries.Label(id, L10n.Chinese))), L10n.T("map.all"));
        MapToggle.Content = L10n.T("map");
        MapToggle.Visibility = CountryBox.Items.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        if (MapToggle.IsChecked == true)
        {
            MapToggle.IsChecked = MapToggle.Visibility == Visibility.Visible;
            ShowAtlas();
        }
        var album = _controller?.Settings.Album;
        AlbumBox.Visibility = album != null && SwiftAlbum.All.Any(a => a.Id == album)
            ? Visibility.Visible : Visibility.Collapsed;
        AlbumBox.SelectedItem = AlbumBox.Items.OfType<ComboBoxItem>().FirstOrDefault(i => Equals(i.Tag, album));
        foreach (var box in new[] { GenreBox, MovementBox, ArtistBox, CenturyBox, CountryBox })
            box.Visibility = album == null ? Visibility.Visible : Visibility.Collapsed;
        var hasUserWorks = _controller?.Settings.Source == SourceID.Masterpieces && _controller.UserQids.Count > 0;
        if (!hasUserWorks) UserOnlyButton.IsChecked = false;
        UserOnlyButton.Visibility = hasUserWorks ? Visibility.Visible : Visibility.Collapsed;
    }

    /// Build the normalized search text once per list in the background instead of joining, normalizing and
    /// lowercasing every title/artist again for each keystroke.
    private void IndexSearchText()
    {
        var items = _all.ToArray();
        var version = Interlocked.Increment(ref _searchIndexVersion);
        _ = Task.Run(() =>
        {
            var table = new Dictionary<Artwork, string>(items.Length);
            foreach (var art in items)
                table[art] = PainterNames.RemoveDiacritics(string.Join(' ', art.Title, art.TitleZh, art.Artist, art.ArtistZh, art.Movement, art.Date)).ToLowerInvariant();
            if (version == Volatile.Read(ref _searchIndexVersion)) _searchText = table;
        });
    }

    private void FiltersChanged(object sender, object e)
    {
        if (_suspendFilters) return;
        if (!ReferenceEquals(sender, SearchBox))
        {
            ApplyFilters();
            return;
        }
        var version = Interlocked.Increment(ref _filterVersion);
        _ = ApplySearchAfterDelay(version);
    }

    private async Task ApplySearchAfterDelay(int version)
    {
        await Task.Delay(120);
        if (version == Volatile.Read(ref _filterVersion)) ApplyFilters();
    }

    private void ApplyFilters()
    {
        if (!_ready || _controller == null) return;
        string? Selected(ComboBox box) => SelectedKey(box);
        var query = SearchBox.Text.Trim();
        var normalizedQuery = query.Length == 0 ? "" : PainterNames.RemoveDiacritics(query).ToLowerInvariant();
        bool Match(Artwork a)
        {
            if (Selected(GenreBox) is { } g && a.Genre != g) return false;
            if (Selected(MovementBox) is { } m && a.Movement != m) return false;
            if (Selected(ArtistBox) is { } artist && ArtistKey(a) != artist) return false;
            if (Selected(CenturyBox) is { } century && CenturyKey(a) != century) return false;
            if (Selected(CountryBox) is { } country && !Countries.Of(a).Contains(country)) return false;
            if (UserOnlyButton.IsChecked == true && (a.Source != SourceID.Masterpieces || _controller == null || !_controller.UserQids.Contains(WallpaperController.QidOf(a)))) return false;
            if (query.Length == 0) return true;
            var haystack = _searchText != null && _searchText.TryGetValue(a, out var indexed)
                ? indexed
                : PainterNames.RemoveDiacritics(string.Join(' ', a.Title, a.TitleZh, a.Artist, a.ArtistZh, a.Movement, a.Date)).ToLowerInvariant();
            return haystack.Contains(normalizedQuery);
        }
        _visible.Clear();
        _visible.AddRange(_all.Where(Match).Select(a => new ArtworkItem(a)));
        ItemsList.ItemsSource = null;
        ItemsList.ItemsSource = _visible;
        if (_visible.Count > 0) ItemsList.SelectedIndex = 0;
        else Show(null);
        UpdateSectionHeader();
        var filtered = query.Length > 0 || UserOnlyButton.IsChecked == true || new[] { GenreBox, MovementBox, ArtistBox, CenturyBox, CountryBox }.Any(b => b.SelectedIndex > 0);
        ClearFiltersButton.Visibility = filtered ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string? CenturyKey(Artwork a) => a.Year == null ? null : ((a.Year.Value - 1) / 100 + 1).ToString();

    private static string? Century(Artwork a) => a.Year == null ? null : L10n.F("centuryShort", (a.Year.Value - 1) / 100 + 1);

    private static string? ArtistKey(Artwork art) => art.Artist ?? art.ArtistZh;

    private void SelectionChanged(object sender, SelectionChangedEventArgs e) => Show(ItemsList.SelectedItem as ArtworkItem);

    private void Show(ArtworkItem? item)
    {
        HeroImage.DataContext = item;
        var page = item?.Art.PageUrl;
        SourceLink.Visibility = page?.Scheme is "https" or "http" ? Visibility.Visible : Visibility.Collapsed;
        if (SourceLink.Visibility == Visibility.Visible) SourceLink.NavigateUri = page;
        SourceLink.Content = L10n.T("openSource");
        Suggestion.Text = "";
        CuratorBox.Visibility = item == null ? Visibility.Collapsed : Visibility.Visible;
        if (item != null && _controller != null)
        {
            var pick = Curator.Recommend(item.Art, _controller.Tone);
            var scene = Curator.Edition(item.Art, _controller.Tone);
            var style = scene?.Style ?? pick.Style;
            var basis = pick.Basis is "photo" or "default" ? L10n.T("basis." + pick.Basis) : pick.Basis;
            Suggestion.Text = L10n.Style(style) + " · " + L10n.Lighting(scene?.Lighting ?? pick.Lighting)
                + "  " + L10n.T("basedOn") + " " + basis;
            var swatch = Path.Combine(AppContext.BaseDirectory, "Assets", "Previews", "wall-" + PreviewFileName(style) + ".jpg");
            CuratorSwatch.Source = File.Exists(swatch) ? new BitmapImage(new Uri(swatch)) : null;
        }
        HeroTitle.Text = item?.Title ?? (L10n.T("noResult"));
        HeroMeta.Text = item == null ? "" : string.Join(" · ", new[] { item.Artist, item.Art.Date }.Where(x => !string.IsNullOrWhiteSpace(x)));
        SetSummary(item?.Summary);
        HeroKicker.Text = item == null ? "" : string.Join(" · ", new[]
        {
            item.Art.Movement,
            item.Art.Genre == null ? null : L10n.Genre(item.Art.Genre),
            item.Art.Year == null ? null : L10n.F("centuryLong", (item.Art.Year.Value - 1) / 100 + 1),
        }.Where(x => !string.IsNullOrWhiteSpace(x))).ToUpperInvariant();
        HeroCaption.Text = item == null ? "" : L10n.T("figure") + " — " + string.Join(" · ", new[] { item.Title, item.Art.Date, item.Art.Credit }.Where(x => !string.IsNullOrWhiteSpace(x)));
        FactTitle.Text = L10n.T("factFile").ToUpperInvariant();
        var facts = item == null ? Array.Empty<KeyValuePair<string, string>>() : new[]
        {
            (L10n.T("artist"), item.Artist),
            (L10n.T("year"), item.Art.Date),
            (L10n.T("movement"), item.Art.Movement),
            (L10n.T("genre"), item.Art.Genre == null ? null : L10n.Genre(item.Art.Genre)),
            (L10n.T("collection"), item.Art.Credit),
        }.Where(x => !string.IsNullOrWhiteSpace(x.Item2)).Select(x => new KeyValuePair<string, string>(x.Item1, x.Item2!)).ToArray();
        FactList.ItemsSource = facts;
        FactPanel.Visibility = item != null && string.IsNullOrWhiteSpace(item.Summary) && facts.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        CreditText.Text = item?.Art.Credit?.ToUpperInvariant() ?? "";
        EditNoteButton.Visibility = item?.Art.ImageUrl.IsFile == true ? Visibility.Visible : Visibility.Collapsed;
        RemoveUserButton.Visibility = item != null && _controller != null && item.Art.Source == SourceID.Masterpieces && _controller.UserQids.Contains(WallpaperController.QidOf(item.Art)) ? Visibility.Visible : Visibility.Collapsed;
    }

    private static string PreviewFileName(object value)
    {
        var name = value.ToString()!;
        return string.Concat(name.Select((c, i) => i == 0 ? char.ToLowerInvariant(c) : c));
    }

    private void SetSummary(string? summary)
    {
        HeroSummary.Inlines.Clear();
        HeroSummaryRight.Text = "";
        if (string.IsNullOrWhiteSpace(summary))
        {
            SummaryGrid.Visibility = Visibility.Collapsed;
            return;
        }
        SummaryGrid.Visibility = Visibility.Visible;
        var (first, second) = SplitCopy(summary);
        if (first.Length > 0)
        {
            HeroSummary.Inlines.Add(new Run { Text = first[..1], FontSize = 30, FontWeight = Microsoft.UI.Text.FontWeights.Bold });
            HeroSummary.Inlines.Add(new Run { Text = first[1..], FontSize = 12.5 });
        }
        SummaryDivider.Visibility = second == null ? Visibility.Collapsed : Visibility.Visible;
        HeroSummaryRight.Visibility = second == null ? Visibility.Collapsed : Visibility.Visible;
        HeroSummaryRight.Text = second ?? "";
    }

    private static (string First, string? Second) SplitCopy(string text)
    {
        if (text.Length <= 280) return (text, null);
        var middle = text.Length / 2;
        var cut = -1;
        for (var i = 1; i < text.Length - 1; i++)
        {
            if (!".。!?！？".Contains(text[i])) continue;
            if (cut < 0 || Math.Abs(i - middle) < Math.Abs(cut - middle)) cut = i;
        }
        if (cut < 0) return (text, null);
        var first = text[..(cut + 1)].Trim();
        var second = text[(cut + 1)..].Trim();
        return second.Length == 0 ? (text, null) : (first, second);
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
            LoadStatus.Text = (L10n.T("removeFailed")) + ex.Message;
        }
    }

    private async void EditNoteClicked(object sender, RoutedEventArgs e)
    {
        if (ItemsList.SelectedItem is not ArtworkItem item || !item.Art.ImageUrl.IsFile || _controller == null) return;
        var note = LocalNotes.For(item.Art);
        var artist = new TextBox { Header = L10n.T("artist"), Text = note.Artist };
        var title = new TextBox { Header = L10n.T("title"), Text = note.Title };
        var date = new TextBox { Header = L10n.T("year"), Text = note.Date };
        var credit = new TextBox { Header = L10n.T("collection"), Text = note.Credit };
        var summary = new TextBox { Header = L10n.T("label"), Text = note.Summary, AcceptsReturn = true, Height = 120, TextWrapping = TextWrapping.Wrap };
        var panel = new StackPanel { Spacing = 10, MinWidth = 430 };
        panel.Children.Add(new TextBlock { Text = item.Art.ImageUrl.LocalPath, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = new SolidColorBrush(Microsoft.UI.Colors.Gray) });
        foreach (var child in new FrameworkElement[] { artist, title, date, credit, summary }) panel.Children.Add(child);
        panel.Children.Add(new TextBlock { Text = L10n.T("savedLocallyTheImage"), TextWrapping = TextWrapping.Wrap });
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = L10n.T("editInfo"),
            Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
            PrimaryButtonText = L10n.T("save"),
            CloseButtonText = L10n.T("cancel"),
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
        if (ItemsList.SelectedItem is not ArtworkItem item || Application.Current is not App app || app.Main == null) return;
        // Optimistic UI: the control acknowledges the click immediately; the wallpaper/status rolls back to an error
        // if the network or render fails instead of waiting silently for those operations first.
        ApplyButton.IsEnabled = false;
        ApplyButton.Content = L10n.T("downloadingAndHanging");
        try { await app.Main.ApplyArtworkAsync(item.Art); }
        finally
        {
            ApplyButton.Content = L10n.T("setWallpaper");
            ApplyButton.IsEnabled = true;
        }
    }
}
