using Microsoft.UI.Xaml;
using H.NotifyIcon;
using System.Windows.Input;

namespace EnWallPaper.App;

public partial class App : Application
{
    private Window? _window;
    private TaskbarIcon? _trayIcon;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _trayIcon = new TaskbarIcon
        {
            ToolTipText = "EnWallPaper",
            PopupActivation = H.NotifyIcon.Core.PopupActivationMode.None,
            NoLeftClickDelay = true,
            IconSource = new GeneratedIconSource
            {
                Text = "E",
                FontSize = 42,
                Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White),
                Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.DarkGreen),
            },
        };
        _trayIcon.LeftClickCommand = new ActionCommand(() => ((MainWindow)_window).ShowTrayPanel());
        _trayIcon.ForceCreate();
        _window.Closed += (_, _) => _trayIcon.Dispose();
        _window.Activate();
    }

    private sealed class ActionCommand : ICommand
    {
        private readonly Action _action;
        public ActionCommand(Action action) => _action = action;
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => _action();
        public event EventHandler? CanExecuteChanged;
    }
}
