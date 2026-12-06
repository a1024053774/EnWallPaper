using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Windowing;
using Microsoft.UI;
using WinRT.Interop;
using Windows.Graphics;
using System.Runtime.InteropServices;

namespace EnWallPaper.App;

/// Small borderless panel opened next to the tray icon. H.NotifyIcon's WinUI TrayPopup path creates an
/// unparented Popup without XamlRoot in unpackaged apps, so the panel is a real borderless window instead.
public sealed class TrayPanelWindow : Window
{
    private readonly Action _apply;
    private readonly Action _open;
    private readonly Action _quit;
    private readonly TextBlock _status;

    public TrayPanelWindow(Action apply, Action open, Action quit, string status)
    {
        _apply = apply; _open = open; _quit = quit;
        Title = "EnWallPaper panel";
        var root = new Border
        {
            Width = 280,
            Padding = new Thickness(16),
            CornerRadius = new CornerRadius(10),
            Background = (Brush)Application.Current.Resources["ApplicationPageBackgroundThemeBrush"],
            BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Gray),
        };
        var stack = new StackPanel { Spacing = 10 };
        stack.Children.Add(new TextBlock { Text = "EnWallPaper", FontSize = 18, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        _status = new TextBlock { Text = status, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Microsoft.UI.Colors.Gray) };
        stack.Children.Add(_status);
        stack.Children.Add(MakeButton("换一幅 / Change", () => _apply()));
        stack.Children.Add(MakeButton("打开主窗口 / Open", () => { HidePanel(); _open(); }));
        stack.Children.Add(MakeButton("退出 / Quit", () => _quit()));
        root.Child = stack;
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
    }

    public void SetStatus(string text) => _status.Text = text;

    public void ShowNearCursor()
    {
        GetCursorPos(out var p);
        var hwnd = WindowNative.GetWindowHandle(this);
        var id = Win32Interop.GetWindowIdFromWindow(hwnd);
        var appWindow = AppWindow.GetFromWindowId(id);
        const int width = 300, height = 210;
        var x = Math.Max(0, p.X - width + 24);
        var y = Math.Max(0, p.Y - height - 16);
        appWindow.MoveAndResize(new RectInt32(x, y, width, height));
        Activate();
    }

    public void HidePanel()
    {
        var hwnd = WindowNative.GetWindowHandle(this);
        ShowWindow(hwnd, 0);
    }

    private static Button MakeButton(string text, Action action)
    {
        var button = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Stretch };
        button.Click += (_, _) => action();
        return button;
    }

    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT lpPoint);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint hWnd, int nCmdShow);
    private struct POINT { public int X; public int Y; }
}
