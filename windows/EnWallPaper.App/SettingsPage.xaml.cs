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
        FillEnums(LightingCombo, Enum.GetValues<Lighting>());
        FillEnums(CaptionCombo, Enum.GetValues<CaptionPosition>());
        FillEnums(IntervalCombo, Enum.GetValues<ChangeInterval>());
        FillWalls(LightWallCombo);
        FillWalls(DarkWallCombo);
        var s = _controller.Settings;
        SelectTag(UiLanguageCombo, s.ChineseInterface);
        SelectTag(CaptionLanguageCombo, s.CaptionLanguage);
        SelectTag(SourceCombo, s.Source);
        SelectTag(BingMarketCombo, s.BingMarket);
        FillBingMonths(s.BingMarket, s.BingMonth);
        SelectTag(FitCombo, s.Fit);
        SelectTag(LightWallCombo, s.LightWall);
        SelectTag(DarkWallCombo, s.DarkWall);
        SelectTag(LightingCombo, s.Lighting);
        SelectTag(CaptionCombo, s.CaptionPosition);
        ScaleSlider.Value = Math.Clamp(s.Scale, .6, 1.25);
        SelectTag(IntervalCombo, s.Interval);
        StartupToggle.IsOn = WindowsIntegration.LaunchAtLogin();
        SaveFolderBox.Text = s.SaveFolder;
        HookPreview(LightWallCombo);
        HookPreview(DarkWallCombo);
        HookPreview(LightingCombo);
        UpdateBingVisibility();
        UpdateLocalFoldersText();
        FillCachePanel();
        OfflinePack.Shared.Changed += OfflineChanged;
        OfflinePack.Shared.Refresh();
        UpdateOfflineStatus();
        _loading = false;
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        OfflinePack.Shared.Changed -= OfflineChanged;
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
        TargetCombo.Header = L10n.Chinese ? "应用到" : "Apply To";
        TargetNote.Text = L10n.Chinese ? "设为壁纸、自动更换和下面的画面设置只作用于所选屏幕。" : "New wallpapers, automatic changes and the picture settings below act on this choice only.";
        SourceCombo.Header = L10n.T("sources");
        UiLanguageCombo.Header = L10n.T("uiLanguage");
        CaptionLanguageCombo.Header = L10n.T("labelLanguage");
        FitCombo.Header = L10n.T("fit");
        LightWallCombo.Header = L10n.T("wall.light");
        DarkWallCombo.Header = L10n.T("wall.dark");
        LightingCombo.Header = L10n.T("lighting");
        CaptionCombo.Header = L10n.T("labelPosition");
        ScaleText.Text = L10n.T("artScale");
        IntervalCombo.Header = L10n.T("schedule");
        StartupToggle.Header = L10n.T("launchAtLogin");
        SaveFolderBox.Header = L10n.T("saveFolder");
        AddFolderButton.Content = L10n.T("add");
        ApplyNowButton.Content = L10n.T("setWallpaper");
        CaptionNote.Text = L10n.Chinese ? "展签使用作品原文或目录中已有的中文标题。" : "Labels use the original text or Chinese titles already in the catalogue.";
    }


    private void FillTargetDisplays()
    {
        if (_controller == null) return;
        var displays = _controller.GetDisplays();
        TargetCombo.Items.Clear();
        TargetCombo.Items.Add(new ComboBoxItem { Content = L10n.Chinese ? "全部屏幕" : "All Screens", Tag = "" });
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

    private void OfflineChanged() => DispatcherQueue.TryEnqueue(UpdateOfflineStatus);

    private void UpdateOfflineStatus()
    {
        var pack = OfflinePack.Shared;
        OfflineStatus.Text = $"离线包 Offline pack：{pack.Done}/{pack.Total}，失败 {pack.Failed}" + (pack.Running ? "，下载中 downloading" : "");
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
        SourceCombo.Items.Clear();
        foreach (var group in Enum.GetValues<SourceGroup>())
        {
            var header = group switch { SourceGroup.Art => L10n.T("art"), SourceGroup.Photo => L10n.T("photo"), _ => L10n.T("local") };
            SourceCombo.Items.Add(new ComboBoxItem { Content = header, IsEnabled = false, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            foreach (var source in SourceIds.All.Where(s => s.Group() == group)) SourceCombo.Items.Add(new ComboBoxItem { Content = "  " + L10n.Source(source), Tag = source });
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
        BingMonthCombo.Items.Add(new ComboBoxItem { Content = L10n.Chinese ? "最新" : "Latest", Tag = null });
        foreach (var month in market.ArchiveMonths()) BingMonthCombo.Items.Add(new ComboBoxItem { Content = month, Tag = month });
        SelectTag(BingMonthCombo, selected);
    }

    private void UpdateBingVisibility()
    {
        var visible = _controller?.Settings.Source == SourceID.Bing ? Visibility.Visible : Visibility.Collapsed;
        BingMarketCombo.Visibility = visible;
        BingMonthCombo.Visibility = visible;
    }

    private void HookPreview(ComboBox box)
    {
        foreach (var item in box.Items.OfType<ComboBoxItem>()) item.PointerEntered += PreviewPointerEntered;
    }

    private void PreviewPointerEntered(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (sender is not ComboBoxItem { Tag: not null } item) return;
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
                Lighting light => L10n.Lighting(light),
                CaptionPosition position => L10n.Position(position),
                ChangeInterval interval => L10n.Interval(interval),
                _ => v.ToString(),
            };
            box.Items.Add(new ComboBoxItem { Content = content, Tag = v });
        }
    }

    private static void FillWalls(ComboBox box)
    {
        box.Items.Clear();
        box.Items.Add(new ComboBoxItem { Content = L10n.T("style.curated"), Tag = null });
        foreach (var style in Enum.GetValues<GalleryStyle>()) box.Items.Add(new ComboBoxItem { Content = L10n.Style(style), Tag = style });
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
        else if (box == SourceCombo) next = old with { Source = EnumValue(SourceCombo, old.Source) };
        else if (box == FitCombo) next = old with { Fit = EnumValue(FitCombo, old.Fit) };
        else if (box == LightWallCombo) next = old with { LightWall = WallValue(LightWallCombo) };
        else if (box == DarkWallCombo) next = old with { DarkWall = WallValue(DarkWallCombo) };
        else if (box == LightingCombo) next = old with { Lighting = EnumValue(LightingCombo, old.Lighting) };
        else if (box == CaptionCombo) next = old with { CaptionPosition = EnumValue(CaptionCombo, old.CaptionPosition) };
        else if (box == IntervalCombo) next = old with { Interval = EnumValue(IntervalCombo, old.Interval) };
        else if (box == BingMarketCombo) next = old with { BingMarket = BingMarketCombo.SelectedItem is ComboBoxItem { Tag: string market } ? market : old.BingMarket, BingMonth = null };
        else if (box == BingMonthCombo) next = old with { BingMonth = BingMonthCombo.SelectedItem is ComboBoxItem { Tag: string month } ? month : null };
        else return;
        var sourceOptionsChanged = next.BingMarket != old.BingMarket || next.BingMonth != old.BingMonth;
        await _controller.ChangeSettingsAsync(next, reloadSource: next.Source != old.Source || (next.Source == SourceID.Bing && sourceOptionsChanged));
        if (box == LightWallCombo || box == DarkWallCombo || box == LightingCombo) PreviewPointerEntered(box.SelectedItem!, null!);
        if (box == BingMarketCombo) FillBingMonths(next.BingMarket, next.BingMonth);
        if (box == UiLanguageCombo && next.ChineseInterface != old.ChineseInterface && Application.Current is App app) app.Main?.ApplyLanguage();
        HookPreview(LightWallCombo);
        HookPreview(DarkWallCombo);
        HookPreview(LightingCombo);
        UpdateBingVisibility();
        if ((Application.Current as App)?.Main is { } main)
        {
            main.SettingsChanged();
            if (box != SourceCombo && box != IntervalCombo && box != TargetCombo) main.RequestRedraw();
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
        var picker = new FolderPicker();
        picker.FileTypeFilter.Add("*");
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(main));
        var folder = await picker.PickSingleFolderAsync();
        if (folder == null) return;
        var folders = _controller.Settings.LocalFolders.Concat([folder.Path]).Distinct().ToArray();
        await _controller.ChangeSettingsAsync(_controller.Settings with { LocalFolders = folders }, reloadSource: true);
        HookPreview(LightWallCombo);
        HookPreview(DarkWallCombo);
        HookPreview(LightingCombo);
        UpdateBingVisibility();
        UpdateLocalFoldersText();
        FillCachePanel();
    }

    private void UpdateLocalFoldersText()
    {
        if (_controller == null) return;
        var folders = _controller.Settings.LocalFolders;
        LocalFoldersText.Text = folders.Count == 0
            ? L10n.Chinese ? "本地文件夹：未添加。" : "No local folders."
            : (L10n.Chinese ? "本地文件夹：" : "Local folders:") + Environment.NewLine + string.Join(Environment.NewLine, folders);
    }

    private void FillCachePanel()
    {
        CachePanel.Children.Clear();
        CachePanel.Children.Add(new TextBlock { Text = L10n.Chinese ? "缓存管理" : "Cache", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        foreach (var usage in CacheManager.Usage())
        {
            var row = new Grid { ColumnSpacing = 10 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var cacheName = usage.Name switch { "thumbnails" => L10n.Chinese ? "缩略图" : "Thumbnails", "originals" => L10n.Chinese ? "原图" : "Originals", "lists" => L10n.Chinese ? "来源列表" : "Source lists", _ => L10n.Chinese ? "渲染壁纸" : "Rendered" };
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
