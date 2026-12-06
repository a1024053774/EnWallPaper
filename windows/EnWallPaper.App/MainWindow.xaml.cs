using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EnWallPaper.App;

public sealed partial class MainWindow : Window
{
    private bool _applying;

    public MainWindow()
    {
        InitializeComponent();
    }

    private async void ApplyClicked(object sender, RoutedEventArgs e)
    {
        if (_applying) return;
        _applying = true;
        if (sender is Button button) button.IsEnabled = false;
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
            if (sender is Button b) b.IsEnabled = true;
        }
    }

    private void OpenClicked(object sender, RoutedEventArgs e)
    {
        Activate();
    }

    private void QuitClicked(object sender, RoutedEventArgs e)
    {
        TrayIcon.Dispose();
        Close();
    }

    private void SetStatus(string text)
    {
        StatusText.Text = text;
        TrayStatus.Text = text;
    }
}
