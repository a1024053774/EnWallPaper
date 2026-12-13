using EnWallPaper.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Navigation;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace EnWallPaper.App;

public sealed partial class SettingsPage : Page
{
    private WallpaperController? _controller;
    private bool _loading;

    public SettingsPage()
    {
        InitializeComponent();
        ScaleSlider.AddHandler(PointerPressedEvent, new PointerEventHandler(ScalePointerPressed), true);
        ScaleSlider.AddHandler(PointerReleasedEvent, new PointerEventHandler(ScalePointerReleased), true);
        ScaleSlider.AddHandler(PointerCaptureLostEvent, new PointerEventHandler(ScalePointerReleased), true);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _controller = (WallpaperController)e.Parameter;
        _controller.TargetChanged += TargetChanged;
        _loading = true;
        LocalizeStatic();
        FillTargetDisplays();
        FillSources();
        FillBingMarkets();
        FillLanguageCombos();
        FillEnums(FitCombo, Enum.GetValues<FitMode>());
        FillEnums(FinishCombo, Enum.GetValues<WallFinish>());
        FillEnums(LightingCombo, Enum.GetValues<Lighting>());
        FillEnums(CaptionCombo, Enum.GetValues<CaptionPosition>());
        FillEnums(IntervalCombo, Enum.GetValues<ChangeInterval>());
        DisplayTitle.Text = L10n.T("display");
        ToneCombo.Header = L10n.T("tone");
        ToneCombo.Items.Clear();
        ToneCombo.Items.Add(new ComboBoxItem { Content = L10n.T("tone.system") });
        ToneCombo.Items.Add(new ComboBoxItem { Content = L10n.T("tone.light"), Tag = WallTone.Light });
        ToneCombo.Items.Add(new ComboBoxItem { Content = L10n.T("tone.dark"), Tag = WallTone.Dark });
        SelectTag(ToneCombo, _controller.Settings.ToneOverride);
        FillWalls(LightWallCombo);
        FillWalls(DarkWallCombo);
        var s = _controller.Settings;
        SelectTag(UiLanguageCombo, s.ChineseInterface);
        SelectTag(CaptionLanguageCombo, s.CaptionLanguage);
        SourceCombo.PlaceholderText = L10n.T("unavailableSection");
        if (s.Album?.StartsWith("section:", StringComparison.Ordinal) == true)
            SourceCombo.SelectedItem = SourceCombo.Items.OfType<ComboBoxItem>().FirstOrDefault(i => Equals(i.Tag, s.Album));
        else SelectTag(SourceCombo, s.Album == null ? s.Source : "swiftGallery");
        SelectTag(AlbumCombo, s.Album);
        SelectTag(BingMarketCombo, s.BingMarket);
        FillBingMonths(s.BingMarket, s.BingMonth);
        SelectTag(FitCombo, s.Fit);
        SelectTag(LightWallCombo, s.LightWall);
        SelectTag(DarkWallCombo, s.DarkWall);
        SelectTag(FinishCombo, s.Finish);
        SelectTag(LightingCombo, s.Lighting);
        SelectTag(CaptionCombo, s.CaptionPosition);
        ScaleSlider.Value = Math.Clamp(s.Scale, .6, 1.25);
        SelectTag(IntervalCombo, s.Interval);
        StartupToggle.IsOn = WindowsIntegration.LaunchAtLogin();
        AutoUpdateToggle.IsOn = s.AutomaticUpdates;
        AutoInstallToggle.IsOn = s.AutomaticallyInstallUpdates;
        UpdateCenter.Shared.Changed += UpdateCenterChanged;
        RefreshUpdateUi();
        SaveFolderBox.Text = s.SaveFolder;
        HookPreview(LightWallCombo);
        HookPreview(DarkWallCombo);
        HookPreview(LightingCombo);
        UpdateSourceControls();
        UpdateLocalFoldersText();
        FillCachePanel();
        CaptionNote.Text = L10n.T("captionData");
        NatGeoArchive.Shared.Changed += ArchiveChanged;
        UpdateArchive();
        OfflinePack.Shared.Changed += OfflineChanged;
        OfflinePack.Shared.Refresh();
        UpdateOfflineStatus();
        _loading = false;
        var preview = _controller.Tone == WallTone.Light ? LightWallCombo : DarkWallCombo;
        if (preview.SelectedItem != null) PreviewPointerEntered(preview.SelectedItem, null!);
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        NatGeoArchive.Shared.Changed -= ArchiveChanged;
        OfflinePack.Shared.Changed -= OfflineChanged;
        UpdateCenter.Shared.Changed -= UpdateCenterChanged;
        if (_controller != null) _controller.TargetChanged -= TargetChanged;
        base.OnNavigatedFrom(e);
    }

    private void TargetChanged()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_controller == null || _loading) return;
            _loading = true;
            FillTargetDisplays();
            _loading = false;
        });
    }


    private void LocalizeStatic()
    {
        TitleText.Text = L10n.T("settings");
        TargetCombo.Header = L10n.T("applyTo");
        TargetNote.Text = L10n.T("newWallpapersAutomaticChanges");
        AlbumCombo.Header = L10n.T("album");
        AlbumAdd.Content = L10n.T("albumAdd");
        AlbumRemove.Content = L10n.T("albumRemove");
        SourceCombo.Header = L10n.T("sources");
        UiLanguageCombo.Header = L10n.T("uiLanguage");
        CaptionLanguageCombo.Header = L10n.T("labelLanguage");
        FitCombo.Header = L10n.T("fit");
        LightWallCombo.Header = L10n.T("wall.light");
        DarkWallCombo.Header = L10n.T("wall.dark");
        FinishCombo.Header = L10n.T("finish");
        LightingCombo.Header = L10n.T("lighting");
        CaptionCombo.Header = L10n.T("labelPosition");
        ScaleText.Text = L10n.T("artScale");
        IntervalCombo.Header = L10n.T("schedule");
        StartupToggle.Header = L10n.T("launchAtLogin");
        UpdateTitle.Text = L10n.T("updatesTitle");
        AutoUpdateToggle.Header = L10n.T("automaticUpdates");
        AutoInstallToggle.Header = L10n.T("automaticInstallUpdates");
        CheckUpdateButton.Content = L10n.T("checkUpdate");
        DownloadUpdateButton.Content = L10n.T("downloadUpdate");
        InstallUpdateButton.Content = L10n.T("restartToInstall");
        SaveFolderBox.Header = L10n.T("saveFolder");
        AddFolderButton.Content = L10n.T("add");
        ApplyNowButton.Content = L10n.T("setWallpaper");
        CaptionNote.Text = L10n.T("labelsUseTheOriginal");
    }


    private void FillTargetDisplays()
    {
        if (_controller == null) return;
        var displays = _controller.GetDisplays();
        TargetCombo.Items.Clear();
        TargetCombo.Items.Add(new ComboBoxItem { Content = L10n.T("allScreens"), Tag = "" });
        foreach (var display in displays) TargetCombo.Items.Add(new ComboBoxItem { Content = display.Name, Tag = display.Id });
        var target = _controller.Settings.TargetMonitorId;
        if (target != null && displays.All(d => d.Id != target))
            TargetCombo.Items.Add(new ComboBoxItem { Content = _controller.DisplayName(target), Tag = target });
        TargetCombo.SelectedItem = TargetCombo.Items.OfType<ComboBoxItem>().FirstOrDefault(i => Equals(i.Tag, target ?? "")) ?? TargetCombo.Items[0];
        var useful = displays.Count > 1 || target != null;
        TargetCombo.Visibility = useful ? Visibility.Visible : Visibility.Collapsed;
        TargetNote.Visibility = useful ? Visibility.Visible : Visibility.Collapsed;
    }

    private void FillLanguageCombos()
    {
        UiLanguageCombo.Items.Clear();
        UiLanguageCombo.Items.Add(new ComboBoxItem { Content = "简体中文", Tag = true });
        UiLanguageCombo.Items.Add(new ComboBoxItem { Content = "English", Tag = false });
        CaptionLanguageCombo.Items.Clear();
        CaptionLanguageCombo.Items.Add(new ComboBoxItem { Content = L10n.T("original"), Tag = CaptionLanguage.Original });
        CaptionLanguageCombo.Items.Add(new ComboBoxItem { Content = "简体中文", Tag = CaptionLanguage.ZhHans });
    }

    private void ArchiveChanged() => DispatcherQueue.TryEnqueue(UpdateArchive);

    private void UpdateArchive()
    {
        var archive = NatGeoArchive.Shared;
        ArchiveStatus.Text = L10n.F("archiveStatus", archive.Read, archive.Saved.Count)
            + (archive.Error is { } error ? " · " + error : "");
        ArchiveButton.Content = L10n.T(archive.Complete ? "archiveDone" : archive.Running ? "archivePause" : "archiveGrow");
        ArchiveButton.IsEnabled = !archive.Complete;
    }

    private async void ArchiveClicked(object sender, RoutedEventArgs e)
    {
        if (NatGeoArchive.Shared.Running) NatGeoArchive.Shared.Pause();
        else if (_controller != null) await _controller.CollectArchiveAsync();
    }

    private void OfflineChanged() => DispatcherQueue.TryEnqueue(UpdateOfflineStatus);

    private void UpdateOfflineStatus()
    {
        var pack = OfflinePack.Shared;
        OfflineStatus.Text = L10n.F("offlinePackStatus", pack.Done, pack.Total, pack.Failed) + (pack.Running ? L10n.T("downloadingSuffix") : "") + (pack.PausedUntil is { } paused && paused > DateTimeOffset.Now ? L10n.F("offlinePausedSuffix", paused.LocalDateTime) : "");
        StartOfflineButton.IsEnabled = !pack.Running;
        StopOfflineButton.IsEnabled = pack.Running;
    }

    private async void StartOfflineClicked(object sender, RoutedEventArgs e)
    {
        if (_controller != null) await _controller.ChangeSettingsAsync(_controller.Settings with { OfflinePackWanted = true });
        OfflinePack.Shared.Start();
    }

    private async void StopOfflineClicked(object sender, RoutedEventArgs e)
    {
        if (_controller != null) await _controller.ChangeSettingsAsync(_controller.Settings with { OfflinePackWanted = false });
        OfflinePack.Shared.Stop();
    }

    private static void SelectTag(ComboBox box, object? value)
    {
        box.SelectedItem = box.Items.OfType<ComboBoxItem>().FirstOrDefault(i => Equals(i.Tag, value)) ?? box.Items.FirstOrDefault();
    }

    private void FillSources()
    {
        AlbumCombo.Items.Clear();
        foreach (var album in SwiftAlbum.All)
            AlbumCombo.Items.Add(new ComboBoxItem { Content = album.Title, Tag = album.Id });
        SourceCombo.Items.Clear();
        foreach (var group in Enum.GetValues<SourceGroup>())
        {
            var header = group switch { SourceGroup.Art => L10n.T("art"), SourceGroup.Photo => L10n.T("photo"), _ => L10n.T("local") };
            SourceCombo.Items.Add(new ComboBoxItem { Content = header, IsEnabled = false, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            foreach (var section in LocalSection.Catalog.Sections.Where(s => s.Group == group))
                SourceCombo.Items.Add(new ComboBoxItem { Content = "  " + section.Title, Tag = section.Id });
            foreach (var source in SourceIds.All.Where(s => s.Group() == group)) SourceCombo.Items.Add(new ComboBoxItem { Content = "  " + L10n.Source(source), Tag = source });
            if (group == SourceGroup.Photo && SwiftAlbum.All.Count > 0)
                SourceCombo.Items.Add(new ComboBoxItem { Content = "  " + L10n.T("swiftGallery"), Tag = "swiftGallery" });
        }
    }

    private void FillBingMarkets()
    {
        BingMarketCombo.Items.Clear();
        foreach (var market in BingMarket.All) BingMarketCombo.Items.Add(new ComboBoxItem { Content = L10n.Chinese ? market.Zh : market.En, Tag = market.Id });
    }

    private void FillBingMonths(string marketId, string? selected)
    {
        var market = BingMarket.All.FirstOrDefault(m => m.Id == marketId) ?? BingMarket.All[0];
        BingMonthCombo.Items.Clear();
        BingMonthCombo.Items.Add(new ComboBoxItem { Content = L10n.T("latest"), Tag = null });
        foreach (var month in market.ArchiveMonths()) BingMonthCombo.Items.Add(new ComboBoxItem { Content = month, Tag = month });
        SelectTag(BingMonthCombo, selected);
    }

    private void UpdateSourceControls()
    {
        var visible = _controller?.Settings.Source == SourceID.Bing ? Visibility.Visible : Visibility.Collapsed;
        BingMarketCombo.Visibility = visible;
        BingMonthCombo.Visibility = visible;
        AlbumPanel.Visibility = _controller?.Settings.Album is { } selected && SwiftAlbum.All.Any(a => a.Id == selected)
            ? Visibility.Visible : Visibility.Collapsed;
        if (_controller?.Settings.Album is { } album)
        {
            var path = _controller.Settings.AlbumFolders.GetValueOrDefault(album);
            AlbumPath.Text = path ?? "";
            AlbumPath.Visibility = AlbumRemove.Visibility = path == null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private void HookPreview(ComboBox box)
    {
        foreach (var item in box.Items.OfType<ComboBoxItem>()) item.PointerEntered += PreviewPointerEntered;
    }

    private void PreviewPointerEntered(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (sender is not ComboBoxItem item) return;
        if (item.Tag == null || item.Tag is Lighting.Auto)
        {
            var dark = ReferenceEquals(item, DarkWallCombo.SelectedItem);
            var sample = dark ? "midnight" : "floater";
            StylePreview.Source = new BitmapImage(new Uri(Path.Combine(AppContext.BaseDirectory, "Previews", $"wall-{sample}.jpg")));
            return;
        }
        var prefix = item.Tag is Lighting ? "light" : "wall";
        var name = item.Tag.ToString()!.ToLowerInvariant();
        var path = Path.Combine(AppContext.BaseDirectory, "Previews", $"{prefix}-{name}.jpg");
        if (File.Exists(path)) StylePreview.Source = new BitmapImage(new Uri(path));
    }

    private static void FillEnums<T>(ComboBox box, T[] values) where T : struct
    {
        box.Items.Clear();
        foreach (var v in values)
        {
            object x = v;
            var content = x switch
            {
                FitMode fit => L10n.Fit(fit),
                WallFinish finish => L10n.T("finish." + finish),
                Lighting light => L10n.Lighting(light),
                CaptionPosition position => L10n.Position(position),
                ChangeInterval interval => L10n.Interval(interval),
                _ => v.ToString(),
            };
            box.Items.Add(new ComboBoxItem { Content = content, Tag = v });
        }
    }

    private void FillWalls(ComboBox box)
    {
        box.Items.Clear();
        box.Items.Add(new ComboBoxItem { Content = L10n.T("style.curated"), Tag = null });
        foreach (var style in GalleryStyles.Styles(box == LightWallCombo ? WallTone.Light : WallTone.Dark)) box.Items.Add(new ComboBoxItem { Content = L10n.Style(style), Tag = style });
    }

    private async void SettingChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || _controller == null || sender is not ComboBox box) return;
        static T EnumValue<T>(ComboBox combo, T fallback) where T : struct => combo.SelectedItem is ComboBoxItem { Tag: T v } ? v : fallback;
        static GalleryStyle? WallValue(ComboBox combo) => combo.SelectedItem is ComboBoxItem { Tag: GalleryStyle v } ? v : null;
        var old = _controller.Settings;
        var next = old;
        if (box == UiLanguageCombo) next = old with { ChineseInterface = UiLanguageCombo.SelectedItem is ComboBoxItem { Tag: true } };
        else if (box == CaptionLanguageCombo) next = old with { CaptionLanguage = EnumValue(CaptionLanguageCombo, old.CaptionLanguage) };
        else if (box == TargetCombo) next = old with { TargetMonitorId = TargetCombo.SelectedItem is ComboBoxItem { Tag: string id } && id.Length > 0 ? id : null };
        else if (box == SourceCombo)
            next = SourceCombo.SelectedItem switch
            {
                ComboBoxItem { Tag: "swiftGallery" } => old with { Source = SourceID.Local, Album = (string)((ComboBoxItem)AlbumCombo.SelectedItem).Tag },
                ComboBoxItem { Tag: string sectionId } => old with { Source = SourceID.Local, Album = sectionId },
                _ => old with { Source = EnumValue(SourceCombo, old.Source), Album = null }
            };
        else if (box == AlbumCombo && old.Album != null && box.SelectedItem is ComboBoxItem { Tag: string album })
            next = old with { Album = album };
        else if (box == FitCombo) next = old with { Fit = EnumValue(FitCombo, old.Fit) };
        else if (box == ToneCombo) next = old with { ToneOverride = (ToneCombo.SelectedItem as ComboBoxItem)?.Tag as WallTone? };
        else if (box == LightWallCombo) next = old with { LightWall = WallValue(LightWallCombo) };
        else if (box == DarkWallCombo) next = old with { DarkWall = WallValue(DarkWallCombo) };
        else if (box == FinishCombo) next = old with { Finish = EnumValue(FinishCombo, old.Finish) };
        else if (box == LightingCombo) next = old with { Lighting = EnumValue(LightingCombo, old.Lighting) };
        else if (box == CaptionCombo) next = old with { CaptionPosition = EnumValue(CaptionCombo, old.CaptionPosition) };
        else if (box == IntervalCombo) next = old with { Interval = EnumValue(IntervalCombo, old.Interval) };
        else if (box == BingMarketCombo) next = old with { BingMarket = BingMarketCombo.SelectedItem is ComboBoxItem { Tag: string market } ? market : old.BingMarket, BingMonth = null };
        else if (box == BingMonthCombo) next = old with { BingMonth = BingMonthCombo.SelectedItem is ComboBoxItem { Tag: string month } ? month : null };
        else return;
        var sourceOptionsChanged = next.BingMarket != old.BingMarket || next.BingMonth != old.BingMonth;
        await _controller.ChangeSettingsAsync(next, reloadSource: next.Album != old.Album || next.Source != old.Source || (next.Source == SourceID.Bing && sourceOptionsChanged));
        if (box == LightWallCombo || box == DarkWallCombo || box == LightingCombo) PreviewPointerEntered(box.SelectedItem!, null!);
        if (box == BingMarketCombo) FillBingMonths(next.BingMarket, next.BingMonth);
        if (box == UiLanguageCombo && next.ChineseInterface != old.ChineseInterface && Application.Current is App app) app.Main?.ApplyLanguage();
        HookPreview(LightWallCombo);
        HookPreview(DarkWallCombo);
        HookPreview(LightingCombo);
        UpdateSourceControls();
        if ((Application.Current as App)?.Main is { } main)
        {
            main.SettingsChanged();
            if (box != SourceCombo && box != AlbumCombo && box != IntervalCombo && box != TargetCombo) main.RequestRedraw();
        }
    }

    private bool _scaleDragging;

    private void ScalePointerPressed(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e) => _scaleDragging = true;

    private void ScalePointerReleased(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (!_scaleDragging) return;
        _scaleDragging = false;
        _ = ApplyScaleAsync();
    }

    private async Task ApplyScaleAsync()
    {
        if (_loading || _controller == null) return;
        await _controller.ChangeSettingsAsync(_controller.Settings with { Scale = Math.Round(ScaleSlider.Value, 2) });
        if ((Application.Current as App)?.Main is { } main)
        {
            main.SettingsChanged();
            main.RequestRedraw();
        }
    }

    private async void ScaleChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_scaleDragging) return;
        await ApplyScaleAsync();
    }

    private void UpdateCenterChanged() => DispatcherQueue.TryEnqueue(RefreshUpdateUi);

    private void RefreshUpdateUi()
    {
        var update = UpdateCenter.Shared;
        var busy = update.Phase is UpdatePhase.Checking or UpdatePhase.Downloading or UpdatePhase.Installing;
        CheckUpdateButton.IsEnabled = !busy;
        DownloadUpdateButton.IsEnabled = !busy;
        InstallUpdateButton.IsEnabled = !busy;
        DownloadUpdateButton.Visibility = update.Phase == UpdatePhase.UpdateAvailable ? Visibility.Visible : Visibility.Collapsed;
        InstallUpdateButton.Visibility = update.Phase == UpdatePhase.ReadyToInstall ? Visibility.Visible : Visibility.Collapsed;
        UpdateProgress.Visibility = update.Phase == UpdatePhase.Downloading ? Visibility.Visible : Visibility.Collapsed;
        if (update.ProgressTotalBytes > 0) UpdateProgress.Value = Math.Clamp(update.ProgressBytes * 100.0 / update.ProgressTotalBytes, 0, 100);
        UpdateStatusText.Text = update.Phase switch
        {
            UpdatePhase.Checking => L10n.T("updateChecking"),
            UpdatePhase.UpdateAvailable => L10n.F("updateAvailable", update.Release?.Version, UpdateCenter.CurrentVersion()),
            UpdatePhase.Downloading => update.ProgressTotalBytes > 0
                ? L10n.F("updateDownloading", update.ProgressBytes / 1024.0 / 1024.0, update.ProgressTotalBytes / 1024.0 / 1024.0, (int)UpdateProgress.Value)
                : L10n.F("updateDownloadingUnknown", update.ProgressBytes / 1024.0 / 1024.0),
            UpdatePhase.ReadyToInstall => L10n.F("updateReady", update.StagedVersion ?? update.Release?.Version),
            UpdatePhase.Installing => L10n.T("updateInstalling"),
            UpdatePhase.UpToDate => L10n.F("updateUpToDate", UpdateCenter.CurrentVersion()),
            UpdatePhase.NoRelease => L10n.T("updateNoRelease"),
            UpdatePhase.NoWindowsAsset => L10n.T("updateNoWindowsAsset"),
            UpdatePhase.Error => L10n.T("updateFailed") + update.ErrorMessage,
            _ => L10n.T("updateNotChecked"),
        };
    }

    private async void AutoUpdateToggled(object sender, RoutedEventArgs e)
    {
        if (_loading || _controller == null) return;
        await _controller.ChangeSettingsAsync(_controller.Settings with { AutomaticUpdates = AutoUpdateToggle.IsOn });
        if (!AutoUpdateToggle.IsOn) return;
        if (UpdateCenter.Shared.Phase == UpdatePhase.UpdateAvailable) await UpdateCenter.Shared.DownloadNowAsync();
        else await UpdateCenter.Shared.CheckNowAsync();
    }

    private async void AutoInstallToggled(object sender, RoutedEventArgs e)
    {
        if (_loading || _controller == null) return;
        await _controller.ChangeSettingsAsync(_controller.Settings with { AutomaticallyInstallUpdates = AutoInstallToggle.IsOn });
        if (AutoInstallToggle.IsOn && UpdateCenter.Shared.Phase == UpdatePhase.ReadyToInstall) UpdateCenter.Shared.ScheduleAutomaticInstall();
    }

    private async void CheckUpdateClicked(object sender, RoutedEventArgs e) => await UpdateCenter.Shared.CheckNowAsync();

    private async void DownloadUpdateClicked(object sender, RoutedEventArgs e) => await UpdateCenter.Shared.DownloadNowAsync();

    private void InstallUpdateClicked(object sender, RoutedEventArgs e) => UpdateCenter.Shared.InstallAndRestart();

    private void StartupToggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        WindowsIntegration.SetLaunchAtLogin(StartupToggle.IsOn);
    }

    private async void SaveFolderChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading || _controller == null || string.IsNullOrWhiteSpace(SaveFolderBox.Text)) return;
        await _controller.ChangeSettingsAsync(_controller.Settings with { SaveFolder = SaveFolderBox.Text.Trim() });
    }

    private async void AddLocalFolderClicked(object sender, RoutedEventArgs e)
    {
        if (_controller == null || (Application.Current as App)?.Main is not { } main) return;
        var album = _controller.Settings.Album;
        var picker = new FolderPicker();
        picker.FileTypeFilter.Add("*");
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(main));
        var folder = await picker.PickSingleFolderAsync();
        if (folder == null) return;
        if (ReferenceEquals(sender, AlbumAdd))
        {
            if (album != null && album == _controller.Settings.Album) await SetAlbumFolder(album, folder.Path);
            return;
        }
        var folders = _controller.Settings.LocalFolders.Concat([folder.Path]).Distinct().ToArray();
        await _controller.ChangeSettingsAsync(_controller.Settings with { LocalFolders = folders }, reloadSource: true);
        HookPreview(LightWallCombo);
        HookPreview(DarkWallCombo);
        HookPreview(LightingCombo);
        UpdateSourceControls();
        UpdateLocalFoldersText();
        FillCachePanel();
    }

    private async void UnlinkAlbumFolder(object sender, RoutedEventArgs e)
    {
        if (_controller?.Settings.Album is { } album) await SetAlbumFolder(album, null);
    }

    private async Task SetAlbumFolder(string album, string? path)
    {
        if (_controller == null) return;
        var folders = new Dictionary<string, string>(_controller.Settings.AlbumFolders);
        if (path == null) folders.Remove(album);
        else folders[album] = path;
        await _controller.ChangeSettingsAsync(_controller.Settings with { AlbumFolders = folders }, reloadSource: true);
        UpdateSourceControls();
    }

    private void UpdateLocalFoldersText()
    {
        if (_controller == null) return;
        var folders = _controller.Settings.LocalFolders;
        LocalFoldersText.Text = folders.Count == 0
            ? L10n.T("noLocalFolders")
            : L10n.T("localFoldersPrefix") + Environment.NewLine + string.Join(Environment.NewLine, folders);
    }

    private async void FillCachePanel()
    {
        CachePanel.Children.Clear();
        CachePanel.Children.Add(new TextBlock { Text = L10n.T("cache"), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        foreach (var usage in await CacheManager.UsageAsync())
        {
            var row = new Grid { ColumnSpacing = 10 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var cacheName = usage.Name switch { "thumbnails" => L10n.T("thumbnails"), "originals" => L10n.T("originals"), "lists" => L10n.T("sourceLists"), _ => L10n.T("rendered") };
            var text = new TextBlock { Text = $"{cacheName}: {usage.Bytes / 1024.0 / 1024.0:0.0} MB · {usage.Files}", VerticalAlignment = VerticalAlignment.Center };
            var button = new Button { Content = L10n.T("clear"), Tag = usage.Name };
            Grid.SetColumn(button, 1);
            button.Click += async (_, _) => { if ((string)button.Tag == "thumbnails") OfflinePack.Shared.Stop(); CacheManager.Clear((string)button.Tag, (string)button.Tag == "rendered" ? _controller?.RenderedFilesInUse() : null); if ((string)button.Tag == "thumbnails" && _controller != null) { try { await _controller.ChangeSettingsAsync(SettingsStore.Load() with { OfflinePackWanted = false }); } catch { } } FillCachePanel(); };
            row.Children.Add(text);
            row.Children.Add(button);
            CachePanel.Children.Add(row);
        }
    }

    private async void ApplyClicked(object sender, RoutedEventArgs e)
    {
        if ((Application.Current as App)?.Main is { } main) await main.ApplyArtworkAsync();
    }
}
