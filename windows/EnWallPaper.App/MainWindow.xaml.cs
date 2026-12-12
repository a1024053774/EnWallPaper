using EnWallPaper.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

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
        _autoTimer.Tick += async (_, _) => await AutomaticTick();
        _autoTimer.Start();
    }


    internal void BrowseAlbums() => Nav.SelectedItem = BrowseItem;

    public void ApplyLanguage(bool reload = true)
    {
        L10n.Chinese = Controller.Settings.ChineseInterface;
        BrowseItem.Content = L10n.T("browse");
        ExhibitionItem.Content = L10n.T("exhibition");
        HistoryItem.Content = L10n.T("history");
        ExtensionsItem.Content = L10n.T("extensions");
        SettingsItem.Content = L10n.T("settings");
        if (!reload) return;
        var tag = (Nav.SelectedItem as NavigationViewItem)?.Tag as string ?? "browse";
        var type = tag switch
        {
            "exhibition" => typeof(ExhibitionPage),
            "history" => typeof(HistoryPage),
            "extensions" => typeof(ExtensionsPage),
            "settings" => typeof(SettingsPage),
            _ => typeof(BrowsePage),
        };
        ContentFrame.Navigate(type, Controller);
    }

    private void NavSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem item) return;
        var type = (item.Tag as string) switch
        {
            "exhibition" => typeof(ExhibitionPage),
            "history" => typeof(HistoryPage),
            "extensions" => typeof(ExtensionsPage),
            "settings" => typeof(SettingsPage),
            _ => typeof(BrowsePage),
        };
        ContentFrame.Navigate(type, Controller);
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
