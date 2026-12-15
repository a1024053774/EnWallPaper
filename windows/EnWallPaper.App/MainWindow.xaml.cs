using EnWallPaper.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Windowing;

namespace EnWallPaper.App;

public sealed partial class MainWindow : Window
{
    private bool _applying;
    private readonly SemaphoreSlim _wallpaperGate = new(1, 1);
    private bool _rerenderCurrent;
    private TrayPanelWindow? _panel;
    internal readonly WallpaperController Controller = new();
    private readonly DispatcherTimer _autoTimer = new() { Interval = TimeSpan.FromMinutes(1) };
    private DateTimeOffset _lastAutomatic = DateTimeOffset.MinValue;
    private string _status = "";
    private ChangeInterval _lastInterval = ChangeInterval.Off;
    private int _redrawVersion;

    public MainWindow()
    {
        InitializeComponent();
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = 1040;
            presenter.PreferredMinimumHeight = 680;
        }
        if (AppWindow.Size.Width < 1040 || AppWindow.Size.Height < 680)
            AppWindow.Resize(new Windows.Graphics.SizeInt32(Math.Max(AppWindow.Size.Width, 1120), Math.Max(AppWindow.Size.Height, 720)));
        L10n.Chinese = Controller.Settings.ChineseInterface;
        ApplyLanguage(reload: false);
        _status = L10n.T("ready");
        _lastAutomatic = Controller.Settings.LastChangeAt != default ? Controller.Settings.LastChangeAt : Controller.History.Count == 0 ? DateTimeOffset.MinValue : Controller.History.Max(h => h.AppliedAt);
        _lastInterval = Controller.Settings.Interval;
        ContentFrame.Navigate(typeof(BrowsePage), Controller);
        var storageWarning = string.Join("；", new[] { SettingsStore.LastLoadError, HistoryStore.LastLoadError }.Where(x => x != null));
        if (storageWarning.Length > 0) SetStatus(storageWarning);
        if (Controller.Settings.OfflinePackWanted) OfflinePack.Shared.Start();
        UpdateCenter.Shared.Start();
        Controller.CurrentChanged += () => DispatcherQueue.TryEnqueue(UpdateDateLine);
        _autoTimer.Tick += async (_, _) => { UpdateDateLine(); await AutomaticTick(); };
        _autoTimer.Start();
    }


    private string _tab = "browse";

    private static Microsoft.UI.Xaml.Media.Brush ThemeBrush(string key, bool light, uint lightRgb, uint darkRgb)
    {
        if (Application.Current.Resources.TryGetValue(key, out var value) && value is Microsoft.UI.Xaml.Media.Brush brush) return brush;
        var rgb = light ? lightRgb : darkRgb;
        return new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
    }

    private static Button InkLink(string label, bool active)
    {
        var light = WindowsIntegration.IsLightTheme();
        return new Button
        {
            Content = label,
            Style = (Style)Application.Current.Resources["QuietButtonStyle"],
            Foreground = ThemeBrush(active ? "InkBrush" : "MutedInkBrush", light, active ? 0x111110u : 0x736F68u, active ? 0xEAE6DCu : 0xA8A297u),
            BorderBrush = ThemeBrush("InkBrush", light, 0x111110u, 0xEAE6DCu),
            BorderThickness = new Thickness(0, 0, 0, active ? 1 : 0),
            Margin = new Thickness(0, 0, 0, active ? 0 : 1),
        };
    }

    internal void TraySourceChanged()
    {
        if (_tab is "browse" or "exhibition" or "settings") Navigate(_tab);
    }

    internal void BrowseAlbums() => Navigate("browse");

    private void UpdateDateLine()
    {
        var now = DateTime.Today;
        Issue.Text = L10n.T("vol") + " · " + L10n.T("no").Replace("%d", now.DayOfYear.ToString());
        DateLine.Text = now.ToString("D", System.Globalization.CultureInfo.GetCultureInfo(L10n.Chinese ? "zh-CN" : "en-US"));
        Today.Text = Controller.Current is { } work ? L10n.T("onTheWall") + "   " + work.Title : "";
    }

    public void ApplyLanguage(bool reload = true)
    {
        L10n.Chinese = Controller.Settings.ChineseInterface;
        PaperName.Text = L10n.T("paperName");
        Motto.Text = L10n.T("paperMotto");
        UpdateDateLine();
        if (reload) Navigate(_tab);
        else RefreshSections();
    }

    internal void RefreshSections()
    {
        Tabs.Children.Clear();
        foreach (var tab in new[] { "browse", "history", "extensions", "settings" })
        {
            var button = InkLink(L10n.T(tab), _tab == tab || (tab == "browse" && _tab == "exhibition"));
            button.Click += (_, _) => Navigate(tab);
            Tabs.Children.Add(button);
        }
        Sections.Children.Clear();
        var settings = Controller.Settings;
        void Add(string name, SourceID source, string? album = null)
        {
            var selected = settings.Source == source && settings.Album == album;
            var button = InkLink(name, selected && _tab is "browse" or "exhibition");
            button.Margin = new Thickness(0, 0, 14, button.Margin.Bottom);
            button.Click += async (_, _) =>
            {
                var current = Controller.Settings;
                if (current.Source != source || current.Album != album)
                    await Controller.ChangeSettingsAsync(current with { Source = source, Album = album }, reloadSource: true);
                Navigate("browse");
            };
            Sections.Children.Add(button);
        }
        var light = WindowsIntegration.IsLightTheme();
        foreach (var group in Enum.GetValues<SourceGroup>())
        {
            if (Sections.Children.Count > 0)
                Sections.Children.Add(new Microsoft.UI.Xaml.Shapes.Rectangle
                {
                    Width = 1,
                    Height = 16,
                    Fill = ThemeBrush("HairlineBrush", light, 0xC6BFB1u, 0x555049u),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(8, 0, 8, 0),
                });
            Sections.Children.Add(new TextBlock
            {
                Text = L10n.T(group switch { SourceGroup.Art => "art", SourceGroup.Photo => "photo", _ => "local" }).ToUpperInvariant(),
                VerticalAlignment = VerticalAlignment.Center,
                FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Georgia, SimSun"),
                FontSize = 9,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                CharacterSpacing = 160,
                Foreground = ThemeBrush("FaintInkBrush", light, 0x8B857Au, 0x8D887E),
                Margin = new Thickness(8, 0, 14, 0),
            });
            foreach (var section in LocalSection.Catalog.Sections.Where(s => s.Group == group))
                Add(section.Title, SourceID.Local, section.Id);
            if (group == SourceGroup.Photo && SwiftAlbum.All.FirstOrDefault() is { } first)
                Add(L10n.T("swiftGallery"), SourceID.Local, SwiftAlbum.All.FirstOrDefault(a => a.Id == settings.Album)?.Id ?? first.Id);
            foreach (var source in SourceIds.All.Where(s => s.Group() == group)) Add(L10n.Source(source), source);
        }
    }

    internal void Navigate(string tab, HistoryEntry? focus = null)
    {
        _tab = tab;
        var type = tab switch
        {
            "exhibition" => typeof(ExhibitionPage),
            "history" => typeof(HistoryPage),
            "extensions" => typeof(ExtensionsPage),
            "settings" => typeof(SettingsPage),
            _ => typeof(BrowsePage),
        };
        RefreshSections();
        ContentFrame.Navigate(type, (object?)focus ?? Controller);
        ContentFrame.BackStack.Clear();
    }

    public async Task ApplyArtworkAsync(Artwork? artwork = null, bool recordHistory = true)
    {
        await _wallpaperGate.WaitAsync();
        _applying = true;
        try
        {
            await ApplyArtworkCoreAsync(artwork, recordHistory);
            if (_rerenderCurrent && Controller.Current != null)
            {
                _rerenderCurrent = false;
                await Controller.RedrawTargetedAsync();
            }
        }
        finally
        {
            _applying = false;
            _wallpaperGate.Release();
        }
    }

    private async Task ApplyArtworkCoreAsync(Artwork? artwork, bool recordHistory)
    {
        SetStatus(L10n.T("downloadingAndHanging"));
        try
        {
            var files = await Controller.ApplyAsync(artwork, recordHistory);
            if (recordHistory || artwork == null)
            {
                _lastAutomatic = DateTimeOffset.Now;
                await Controller.ChangeSettingsAsync(SettingsStore.Load() with { LastChangeAt = _lastAutomatic });
            }
            SetStatus(files.Count == 0 && !Controller.HasConnectedTarget
                ? Controller.DisplayName(Controller.Settings.TargetMonitorId)
                : L10n.F("appliedToMonitors", files.Count));
        }
        catch (Exception ex)
        {
            SetStatus((L10n.T("failed")) + ex.Message);
        }
    }


    public void RequestRedraw()
    {
        var version = Interlocked.Increment(ref _redrawVersion);
        _ = RedrawWhenReadyAsync(version);
    }

    private async Task RedrawWhenReadyAsync(int version)
    {
        await Task.Delay(300);
        if (version != _redrawVersion) return;
        await _wallpaperGate.WaitAsync();
        try
        {
            if (version != _redrawVersion) return;
            _applying = true;
            try
            {
                var files = await Controller.RedrawTargetedAsync();
                SetStatus(files.Count == 0 && !Controller.HasConnectedTarget
                    ? Controller.DisplayName(Controller.Settings.TargetMonitorId)
                    : L10n.F("appliedToMonitors", files.Count));
            }
            catch (Exception ex) { SetStatus((L10n.T("failed")) + ex.Message); }
            finally { _applying = false; }
        }
        finally { _wallpaperGate.Release(); }
    }

    public async Task ApplyCurrentAsync()
    {
        await _wallpaperGate.WaitAsync();
        _applying = true;
        try
        {
            if (Controller.Current != null) await ApplyArtworkCoreAsync(Controller.Current, recordHistory: false);
        }
        finally
        {
            _applying = false;
            _wallpaperGate.Release();
        }
    }

    public Task PreviousAsync() => QueueStep(-1);

    public Task NextAsync() => QueueStep(1);

    private int _pendingStepDelta;
    private int _stepLoopActive;

    /// Coyote-time for wallpaper stepping: clicks that arrive while the previous render is still under way are
    /// accumulated and applied once to the final requested offset, instead of either dropping input or rendering
    /// every intermediate picture.
    private Task QueueStep(int delta)
    {
        Interlocked.Add(ref _pendingStepDelta, delta);
        SetStatus(delta < 0 ? L10n.T("restoringPrevious") : L10n.T("changingToNext"));
        if (Interlocked.CompareExchange(ref _stepLoopActive, 1, 0) == 0) _ = ProcessStepQueueAsync();
        return Task.CompletedTask;
    }

    private async Task ProcessStepQueueAsync()
    {
        try
        {
            while (true)
            {
                var delta = Interlocked.Exchange(ref _pendingStepDelta, 0);
                if (delta == 0) break;
                await _wallpaperGate.WaitAsync();
                try
                {
                    try
                    {
                        var files = await Controller.StepAsync(delta);
                        if (files.Count > 0)
                        {
                            _lastAutomatic = DateTimeOffset.Now;
                            await Controller.ChangeSettingsAsync(SettingsStore.Load() with { LastChangeAt = _lastAutomatic });
                        }
                        SetStatus(L10n.F("appliedToMonitors", files.Count));
                    }
                    catch (Exception ex) { SetStatus((L10n.T("failed")) + ex.Message); }
                }
                finally { _wallpaperGate.Release(); }
            }
        }
        finally
        {
            Interlocked.Exchange(ref _stepLoopActive, 0);
            // A click can land between the last drain and clearing the active flag; restart the loop for it.
            if (Volatile.Read(ref _pendingStepDelta) != 0 && Interlocked.CompareExchange(ref _stepLoopActive, 1, 0) == 0)
                _ = ProcessStepQueueAsync();
        }
    }

    public async Task SaveOriginalAsync()
    {
        try
        {
            var path = await Controller.SaveOriginalAsync();
            SetStatus(path == null ? L10n.T("noCurrentWallpaper") : L10n.T("savedPrefix") + path);
        }
        catch (Exception ex) { SetStatus((L10n.T("saveFailed")) + ex.Message); }
    }

    public async Task RefreshArtworkAsync(Artwork art)
    {
        await _wallpaperGate.WaitAsync();
        _applying = true;
        try
        {
            try
            {
                var files = await Controller.RefreshArtworkAsync(art);
                SetStatus(files.Count == 0
                    ? L10n.T("artworkInformationUpdated")
                    : L10n.F("updatedMonitors", files.Count));
            }
            catch (Exception ex) { SetStatus((L10n.T("failed")) + ex.Message); }
        }
        finally
        {
            _applying = false;
            _wallpaperGate.Release();
        }
    }

    public void SettingsChanged()
    {
        RefreshSections();
        if (Controller.Settings.Interval != _lastInterval)
        {
            _lastAutomatic = DateTimeOffset.Now;
            _lastInterval = Controller.Settings.Interval;
            _ = Controller.ChangeSettingsAsync(SettingsStore.Load() with { LastChangeAt = _lastAutomatic });
        }
    }

    private async Task AutomaticTick()
    {
        var interval = Controller.Settings.Interval;
        if (interval == ChangeInterval.Off || _applying) return;
        var now = DateTimeOffset.Now;
        var due = interval switch
        {
            ChangeInterval.Minutes15 => now - _lastAutomatic >= TimeSpan.FromMinutes(15),
            ChangeInterval.Hour1 => now - _lastAutomatic >= TimeSpan.FromHours(1),
            ChangeInterval.Hours3 => now - _lastAutomatic >= TimeSpan.FromHours(3),
            ChangeInterval.Hours6 => now - _lastAutomatic >= TimeSpan.FromHours(6),
            ChangeInterval.Daily => now - _lastAutomatic >= TimeSpan.FromHours(24),
            _ => false,
        };
        if (!due || !Controller.HasConnectedTarget) return;
        _lastAutomatic = now;
        await ApplyArtworkAsync();
    }

    public void ShowTrayPanel()
    {
        if (_panel == null)
        {
            _panel = new TrayPanelWindow(
                Controller,
                () => _ = ApplyArtworkAsync(),
                () => _ = PreviousAsync(),
                () => _ = NextAsync(),
                () => _ = SaveOriginalAsync(),
                OpenMain,
                Quit,
                _status);
            _panel.Closed += (_, _) => _panel = null;
        }
        _panel.SetStatus(_status);
        _panel.ShowNearCursor();
    }

    private void OpenMain() => Activate();

    private void Quit()
    {
        _panel?.Close();
        (Application.Current as App)?.QuitApplication();
    }

    internal void SetStatus(string text)
    {
        _status = text;
        _panel?.SetStatus(text);
    }

    internal string Status => _status;
}
