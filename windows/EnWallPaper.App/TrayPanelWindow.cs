using EnWallPaper.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Windowing;
using Microsoft.UI;
using WinRT.Interop;
using Windows.Graphics;
using System.Runtime.InteropServices;

namespace EnWallPaper.App;

/// Borderless tray panel. H.NotifyIcon's WinUI TrayPopup path creates an unparented Popup without
/// XamlRoot in unpackaged apps, so the panel is a real borderless window instead.
public sealed class TrayPanelWindow : Window
{
    private readonly WallpaperController _controller;
    private readonly Action _apply;
    private readonly Action _previous;
    private readonly Action _next;
    private readonly Action _save;
    private readonly Action _open;
    private readonly Action _quit;
    private readonly TextBlock _status;
    private bool _loading;
    private StackPanel? _upNextPanel;
    private Image? _currentImage;
    private TextBlock? _currentText;
    private int _upNextRun;

    public TrayPanelWindow(WallpaperController controller, Action apply, Action previous, Action next, Action save, Action open, Action quit, string status)
    {
        _controller = controller; _apply = apply; _previous = previous; _next = next; _save = save; _open = open; _quit = quit;
        Title = "EnWallPaper panel";
        var root = new Border
        {
            Width = 320,
            Padding = new Thickness(16),
            CornerRadius = new CornerRadius(10),
            Background = (Brush)Application.Current.Resources["ApplicationPageBackgroundThemeBrush"],
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Gray),
        };
        var stack = new StackPanel { Spacing = 10 };
        stack.Children.Add(new TextBlock { Text = "EnWallPaper", FontSize = 18, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        var currentImage = new Image { Height = 108, Stretch = Stretch.UniformToFill };
        _currentImage = currentImage;
        stack.Children.Add(currentImage);
        var currentText = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
        };
        _currentText = currentText;
        stack.Children.Add(currentText);
        if (_controller.Current is { } current)
        {
            try { currentImage.Source = new BitmapImage(current.ThumbUrl ?? current.ImageUrl); } catch { }
            currentText.Text = CurrentText(current);
        }
        else
        {
            currentImage.Visibility = Visibility.Collapsed;
            currentText.Visibility = Visibility.Collapsed;
        }
        _status = new TextBlock { Text = status, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Microsoft.UI.Colors.Gray) };
        stack.Children.Add(_status);

        var actions = new Grid { ColumnSpacing = 8 };
        actions.ColumnDefinitions.Add(new ColumnDefinition());
        actions.ColumnDefinitions.Add(new ColumnDefinition());
        actions.ColumnDefinitions.Add(new ColumnDefinition());
        actions.ColumnDefinitions.Add(new ColumnDefinition());
        var previousButton = MakeButton("←", () => _previous()); Grid.SetColumn(previousButton, 0); actions.Children.Add(previousButton);
        var nextButton = MakeButton("→", () => _next()); Grid.SetColumn(nextButton, 1); actions.Children.Add(nextButton);
        var random = MakeButton(L10n.T("random"), () => _apply()); Grid.SetColumn(random, 2); actions.Children.Add(random);
        var saveButton = MakeButton(L10n.T("saveOriginal"), () => _save()); Grid.SetColumn(saveButton, 3); actions.Children.Add(saveButton);
        stack.Children.Add(actions);

        stack.Children.Add(MakeButton(L10n.T("openWindow"), () => { HidePanel(); _open(); }));
        stack.Children.Add(MakeButton(L10n.T("quit"), () => _quit()));

        _loading = true;
        if (_controller.GetDisplays().Count > 1 || _controller.Settings.TargetMonitorId != null) stack.Children.Add(MakeTargetCombo());
        var sources = Enum.GetValues<SourceID>().Cast<object>().ToList();
        sources.InsertRange(0, LocalSection.Catalog.Sections);
        if (SwiftAlbum.All.Count > 0) sources.Add(L10n.T("swiftGallery"));
        var albumId = _controller.Settings.Album;
        object? selection = albumId == null ? _controller.Settings.Source :
            albumId.StartsWith("section:", StringComparison.Ordinal) ? LocalSection.Find(albumId) : L10n.T("swiftGallery");
        stack.Children.Add(MakeEnumCombo(L10n.T("sources"), sources.ToArray(), selection,
            v => Change(s => v is SourceID source ? s with { Source = source, Album = null }
                : s with { Source = SourceID.Local, Album = v is LocalSection section ? section.Id : SwiftAlbum.All[0].Id }, true)));
        stack.Children.Add(MakeEnumCombo(L10n.T("display"), Enum.GetValues<FitMode>(), _controller.Settings.Fit, v => Change(s => s with { Fit = (FitMode)v })));
        stack.Children.Add(MakeWallCombo(L10n.T("wall.light"), true));
        stack.Children.Add(MakeWallCombo(L10n.T("wall.dark"), false));
        stack.Children.Add(MakeEnumCombo(L10n.T("lighting"), Enum.GetValues<Lighting>(), _controller.Settings.Lighting, v => Change(s => s with { Lighting = (Lighting)v })));
        stack.Children.Add(MakeEnumCombo(L10n.T("schedule"), Enum.GetValues<ChangeInterval>(), _controller.Settings.Interval, v => Change(s => s with { Interval = (ChangeInterval)v })));
        _loading = false;

        var upNextPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        _upNextPanel = upNextPanel;
        stack.Children.Add(new TextBlock { Text = L10n.T("upNext"), FontSize = 11, Foreground = new SolidColorBrush(Microsoft.UI.Colors.Gray) });
        stack.Children.Add(upNextPanel);
        _ = FillUpNext(upNextPanel);

        root.Child = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Content = root;

        var hwnd = WindowNative.GetWindowHandle(this);
        var id = Win32Interop.GetWindowIdFromWindow(hwnd);
        var appWindow = AppWindow.GetFromWindowId(id);
        appWindow.IsShownInSwitchers = false;
        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.IsResizable = false;
            presenter.IsAlwaysOnTop = true;
            presenter.SetBorderAndTitleBar(false, false);
        }
        Activated += (_, args) =>
        {
            if (args.WindowActivationState == WindowActivationState.Deactivated) HidePanel();
        };
        _controller.CurrentChanged += ControllerCurrentChanged;
        Closed += (_, _) => _controller.CurrentChanged -= ControllerCurrentChanged;
    }

    private void ControllerCurrentChanged() => DispatcherQueue.TryEnqueue(RefreshCurrent);

    private static string CurrentText(Artwork current) =>
        ((L10n.Chinese ? current.ArtistZh ?? current.Artist : current.Artist) ?? "") + Environment.NewLine + (L10n.Chinese ? current.TitleZh ?? current.Title : current.Title);

    private void RefreshCurrent()
    {
        if (_controller.Current is not { } current)
        {
            if (_currentImage != null) _currentImage.Visibility = Visibility.Collapsed;
            if (_currentText != null) _currentText.Visibility = Visibility.Collapsed;
            _ = FillUpNext(_upNextPanel ?? new StackPanel());
            return;
        }
        if (_currentImage != null) _currentImage.Visibility = Visibility.Visible;
        if (_currentText != null) _currentText.Visibility = Visibility.Visible;
        if (_currentText != null) _currentText.Text = CurrentText(current);
        if (_currentImage != null) try { _currentImage.Source = new BitmapImage(current.ThumbUrl ?? current.ImageUrl); } catch { }
        _ = FillUpNext(_upNextPanel ?? new StackPanel());
    }

    private async Task FillUpNext(StackPanel panel)
    {
        var run = ++_upNextRun;
        var source = _controller.Settings.Source;
        var album = _controller.Settings.Album;
        try { await _controller.EnsureArtworksAsync(); } catch { return; }
        if (run != _upNextRun || source != _controller.Settings.Source || album != _controller.Settings.Album) return;
        panel.Children.Clear();
        foreach (var art in _controller.UpNext(4))
        {
            var button = new Button { Width = 68, Height = 48, Padding = new Thickness(0), Background = null, BorderThickness = new Thickness(0) };
            var image = new Image { Stretch = Stretch.UniformToFill };
            try { var remote = art.ThumbUrl ?? art.ImageUrl; image.Source = new BitmapImage(ThumbStore.Cached(remote) ?? remote); } catch { }
            button.Content = image;
            button.Click += (_, _) =>
            {
                if ((Application.Current as App)?.Main is { } main) _ = main.ApplyArtworkAsync(art);
            };
            panel.Children.Add(button);
        }
    }


    private ComboBox MakeTargetCombo()
    {
        var box = new ComboBox { Header = L10n.T("applyTo"), HorizontalAlignment = HorizontalAlignment.Stretch };
        box.Items.Add(new ComboBoxItem { Content = L10n.T("allScreens"), Tag = "" });
        var displays = _controller.GetDisplays();
        foreach (var display in displays) box.Items.Add(new ComboBoxItem { Content = display.Name, Tag = display.Id });
        var target = _controller.Settings.TargetMonitorId;
        if (target != null && displays.All(d => d.Id != target)) box.Items.Add(new ComboBoxItem { Content = _controller.DisplayName(target), Tag = target });
        box.SelectedItem = box.Items.OfType<ComboBoxItem>().FirstOrDefault(i => Equals(i.Tag, target ?? "")) ?? box.Items[0];
        box.SelectionChanged += async (_, _) =>
        {
            if (_loading || box.SelectedItem is not ComboBoxItem { Tag: string id }) return;
            await _controller.ChangeSettingsAsync(_controller.Settings with { TargetMonitorId = id.Length == 0 ? null : id });
        };
        return box;
    }

    private ComboBox MakeEnumCombo(string label, Array values, object? selected, Func<object, Task> changed)
    {
        var box = new ComboBox { Header = label, HorizontalAlignment = HorizontalAlignment.Stretch };
        if (selected == null) box.PlaceholderText = L10n.T("unavailableSection");
        foreach (var value in values) box.Items.Add(new ComboBoxItem { Content = value switch { SourceID id => L10n.Source(id), Lighting lamp => L10n.Lighting(lamp), FitMode fit => L10n.Fit(fit), ChangeInterval interval => L10n.Interval(interval), _ => value.ToString() }, Tag = value });
        box.SelectedItem = box.Items.OfType<ComboBoxItem>().FirstOrDefault(i => Equals(i.Tag, selected));
        box.SelectionChanged += async (_, _) =>
        {
            if (!_loading && box.SelectedItem is ComboBoxItem { Tag: { } tag }) await changed(tag);
        };
        return box;
    }

    private ComboBox MakeWallCombo(string label, bool light)
    {
        var box = new ComboBox { Header = label, HorizontalAlignment = HorizontalAlignment.Stretch };
        box.Items.Add(new ComboBoxItem { Content = L10n.T("style.curated"), Tag = null });
        foreach (var value in GalleryStyles.Styles(light ? WallTone.Light : WallTone.Dark)) box.Items.Add(new ComboBoxItem { Content = L10n.Style(value), Tag = value });
        var current = light ? _controller.Settings.LightWall : _controller.Settings.DarkWall;
        box.SelectedItem = current is { } selectedWall
            ? box.Items.OfType<ComboBoxItem>().FirstOrDefault(i => Equals(i.Tag, selectedWall))
            : box.Items[0];
        box.SelectionChanged += async (_, _) =>
        {
            if (_loading) return;
            GalleryStyle? wall = box.SelectedItem is ComboBoxItem { Tag: GalleryStyle style } ? style : null;
            await Change(s => light ? s with { LightWall = wall } : s with { DarkWall = wall });
        };
        return box;
    }

    private async Task Change(Func<AppSettings, AppSettings> update, bool reloadSource = false)
    {
        await _controller.ChangeSettingsAsync(update(_controller.Settings), reloadSource);
        if (reloadSource && _upNextPanel != null)
        {
            _upNextPanel.Children.Clear();
            _ = FillUpNext(_upNextPanel);
        }
        if ((Application.Current as App)?.Main is { } main)
        {
            main.SettingsChanged();
            if (reloadSource) main.TraySourceChanged();
            else main.RequestRedraw();
        }
    }

    public void SetStatus(string text) => _status.Text = text;

    public void ShowNearCursor()
    {
        GetCursorPos(out var p);
        var hwnd = WindowNative.GetWindowHandle(this);
        var id = Win32Interop.GetWindowIdFromWindow(hwnd);
        var appWindow = AppWindow.GetFromWindowId(id);
        var dpi = GetDpiForWindow(hwnd);
        var scale = Math.Max(1.0, dpi / 96.0);
        var width = (int)Math.Ceiling(340 * scale);
        var height = (int)Math.Ceiling(620 * scale);
        var x = Math.Max(0, p.X - width + (int)(24 * scale));
        var y = Math.Max(0, p.Y - height - (int)(16 * scale));
        appWindow.MoveAndResize(new RectInt32(x, y, width, height));
        Activate();
    }

    public void HidePanel() => Close();

    private static Button MakeButton(string text, Action action)
    {
        var button = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(4, 0, 4, 0) };
        button.Click += (_, _) => action();
        return button;
    }

    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT lpPoint);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint hWnd, int nCmdShow);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint hWnd);
    private struct POINT { public int X; public int Y; }
}
