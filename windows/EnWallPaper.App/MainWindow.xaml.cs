using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EnWallPaper.App;

public sealed partial class MainWindow : Window
{
    private bool _applying;
    private TrayPanelWindow? _panel;

    public MainWindow()
    {
        InitializeComponent();
    }

    private async void ApplyClicked(object sender, RoutedEventArgs e)
    {
        if (sender is Button button) await ApplyAsync(button);
        else await ApplyAsync(null);
    }

    private async Task ApplyAsync(Button? button)
    {
        if (_applying) return;
        _applying = true;
        if (button != null) button.IsEnabled = false;
        SetStatus("正在下载并装裱……");
        try
        {
            var files = await WindowsWallpaper.ApplyMasterpieceAsync();
            SetStatus($"已设置到 {files.Count} 块显示器。");
        }
        catch (Exception ex)
        {
            SetStatus("失败：" + ex.Message);
        }
        finally
        {
            _applying = false;
            if (button != null) button.IsEnabled = true;
        }
    }

    private void OpenClicked(object sender, RoutedEventArgs e) => OpenMain();

    private void QuitClicked(object sender, RoutedEventArgs e) => Quit();

    public void ShowTrayPanel()
    {
        _panel ??= new TrayPanelWindow(
            () => _ = ApplyAsync(null),
            OpenMain,
            Quit,
            StatusText.Text);
        _panel.SetStatus(StatusText.Text);
        _panel.ShowNearCursor();
    }

    private void OpenMain() => Activate();

    private void Quit()
    {
        _panel?.Close();
        Close();
    }

    private void SetStatus(string text)
    {
        StatusText.Text = text;
        _panel?.SetStatus(text);
    }
}
