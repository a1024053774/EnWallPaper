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
        _status = L10n.Chinese ? "就绪" : "Ready";
        _lastAutomatic = Controller.Settings.LastChangeAt != default ? Controller.Settings.LastChangeAt : Controller.History.Count == 0 ? DateTimeOffset.MinValue : Controller.History.Max(h => h.AppliedAt);
        _lastInterval = Controller.Settings.Interval;
        ContentFrame.Navigate(typeof(BrowsePage), Controller);
        var storageWarning = string.Join("；", new[] { SettingsStore.LastLoadError, HistoryStore.LastLoadError }.Where(x => x != null));
        if (storageWarning.Length > 0) SetStatus(storageWarning);
        if (Controller.Settings.OfflinePackWanted) OfflinePack.Shared.Start();
        _autoTimer.Tick += async (_, _) => await AutomaticTick();
        _autoTimer.Start();
    }


    public void ApplyLanguage(bool reload = true)
    {
        L10n.Chinese = Controller.Settings.ChineseInterface;
        BrowseItem.Content = L10n.T("browse");
        ExhibitionItem.Content = L10n.Chinese ? "展厅" : "Exhibition";
        HistoryItem.Content = L10n.T("history");
        SettingsItem.Content = L10n.T("settings");
        if (!reload) return;
        var tag = (Nav.SelectedItem as NavigationViewItem)?.Tag as string ?? "browse";
        var type = tag switch
        {
            "exhibition" => typeof(ExhibitionPage),
            "history" => typeof(HistoryPage),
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
        SetStatus(L10n.Chinese ? "正在下载并装裱……" : "Downloading and hanging…");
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
                : L10n.Chinese ? $"已设置到 {files.Count} 块显示器。" : $"Applied to {files.Count} monitor(s)");
        }
        catch (Exception ex)
        {
            SetStatus((L10n.Chinese ? "失败：" : "Failed: ") + ex.Message);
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
                    : L10n.Chinese ? $"已设置到 {files.Count} 块显示器。" : $"Applied to {files.Count} monitor(s)");
            }
            catch (Exception ex) { SetStatus((L10n.Chinese ? "失败：" : "Failed: ") + ex.Message); }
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

    public async Task PreviousAsync() => await StepAsync(-1);

    public async Task NextAsync() => await StepAsync(1);

    private async Task StepAsync(int delta)
    {
        await _wallpaperGate.WaitAsync();
        try
        {
            SetStatus(delta < 0 ? (L10n.Chinese ? "正在恢复上一张……" : "Restoring previous…") : (L10n.Chinese ? "正在切换下一张……" : "Changing to next…"));
            try
            {
                var files = await Controller.StepAsync(delta);
                if (files.Count > 0)
                {
                    _lastAutomatic = DateTimeOffset.Now;
                    await Controller.ChangeSettingsAsync(SettingsStore.Load() with { LastChangeAt = _lastAutomatic });
                }
                SetStatus(L10n.Chinese ? $"已设置到 {files.Count} 块显示器。" : $"Applied to {files.Count} monitor(s)");
            }
            catch (Exception ex) { SetStatus((L10n.Chinese ? "失败：" : "Failed: ") + ex.Message); }
        }
        finally { _wallpaperGate.Release(); }
    }

    public async Task SaveOriginalAsync()
    {
        try
        {
            var path = await Controller.SaveOriginalAsync();
            SetStatus(path == null ? L10n.Chinese ? "还没有当前壁纸" : "No current wallpaper" : (L10n.Chinese ? "已保存：" : "Saved: ") + path);
        }
        catch (Exception ex) { SetStatus((L10n.Chinese ? "保存失败：" : "Save failed: ") + ex.Message); }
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
                    ? L10n.Chinese ? "作品信息已更新。" : "Artwork information updated."
                    : L10n.Chinese ? $"已更新 {files.Count} 块显示器。" : $"Updated {files.Count} monitor(s)");
            }
            catch (Exception ex) { SetStatus((L10n.Chinese ? "失败：" : "Failed: ") + ex.Message); }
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
