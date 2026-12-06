using Microsoft.UI.Xaml;
using H.NotifyIcon;
using System.Windows.Input;

namespace EnWallPaper.App;

public partial class App : Application
{
    private Window? _window;
    private TaskbarIcon? _trayIcon;
    private bool _quitting;
    private bool _secondInstance;
    private static Mutex? _instanceMutex;
    private static EventWaitHandle? _showSignal;
    internal MainWindow? Main => _window as MainWindow;

    public App()
    {
        _instanceMutex = new Mutex(true, "Local\\EnWallPaper.App.SingleInstance", out var created);
        _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "EnWallPaper.App.ShowMain");
        if (!created)
        {
            _secondInstance = true;
            _showSignal.Set();
            return;
        }
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        if (_secondInstance)
        {
            Exit();
            return;
        }
        _window = new MainWindow();
        var dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        Task.Run(() =>
        {
            while (true)
            {
                _showSignal!.WaitOne();
                dispatcher.TryEnqueue(() => Main?.Activate());
            }
        });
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
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, _) =>
        {
            if (Main != null) _ = Main.ApplyCurrentAsync();
        };
        _window.Closed += (_, args) =>
        {
            if (!_quitting)
            {
                args.Handled = true;
                ((MainWindow)_window).Hide();
            }
            else _trayIcon.Dispose();
        };
        _window.Activate();
    }

    public void QuitApplication()
    {
        _quitting = true;
        _trayIcon?.Dispose();
        _window?.Close();
        Environment.Exit(0);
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
