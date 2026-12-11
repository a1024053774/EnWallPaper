using Microsoft.UI.Xaml;
using H.NotifyIcon;
using System.Windows.Input;
using System.Runtime.InteropServices;

namespace EnWallPaper.App;

public partial class App : Application
{
    private Window? _window;
    private TaskbarIcon? _trayIcon;
    private bool _quitting;
    private bool _secondInstance;
    private bool _lastLightTheme = WindowsIntegration.IsLightTheme();
    private bool _lastSystemLightTheme = WindowsIntegration.SystemUsesLightTheme();
    private GeneratedIconSource? _trayGlyph;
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
            if (File.Exists(InstancePidFile) && int.TryParse(File.ReadAllText(InstancePidFile), out var pid))
                AllowSetForegroundWindow(pid);
            _showSignal.Set();
            return;
        }
        Directory.CreateDirectory(EnWallPaper.Core.AppPaths.LocalCache);
        File.WriteAllText(InstancePidFile, Environment.ProcessId.ToString());
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try
            {
                if (File.Exists(InstancePidFile) && File.ReadAllText(InstancePidFile) == Environment.ProcessId.ToString()) File.Delete(InstancePidFile);
            }
            catch { }
        };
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
                dispatcher.TryEnqueue(() =>
                {
                    if (Main == null) return;
                    var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(Main);
                    if (IsIconic(hwnd)) ShowWindow(hwnd, 9);
                    SetForegroundWindow(hwnd);
                    Main.Activate();
                });
            }
        });
        _trayIcon = new TaskbarIcon
        {
            ToolTipText = "EnWallPaper",
            PopupActivation = H.NotifyIcon.Core.PopupActivationMode.None,
            NoLeftClickDelay = true,
            IconSource = _trayGlyph = new GeneratedIconSource
            {
                Text = "",
                FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Segoe MDL2 Assets"),
                FontSize = 36,
                Foreground = TrayForeground(),
                Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
            },
        };
        _trayIcon.LeftClickCommand = new ActionCommand(() => ((MainWindow)_window).ShowTrayPanel());
        _trayIcon.ForceCreate();
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, _) =>
        {
            var light = WindowsIntegration.IsLightTheme();
            var systemLight = WindowsIntegration.SystemUsesLightTheme();
            var appChanged = light != _lastLightTheme;
            var systemChanged = systemLight != _lastSystemLightTheme;
            if (!appChanged && !systemChanged) return;
            _lastLightTheme = light;
            _lastSystemLightTheme = systemLight;
            Main?.DispatcherQueue.TryEnqueue(() =>
            {
                if (systemChanged && _trayGlyph != null) _trayGlyph.Foreground = TrayForeground();
                if (appChanged) Main.RequestRedraw();
            });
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


    private static Microsoft.UI.Xaml.Media.Brush TrayForeground() =>
        new Microsoft.UI.Xaml.Media.SolidColorBrush(WindowsIntegration.SystemUsesLightTheme() ? Microsoft.UI.Colors.Black : Microsoft.UI.Colors.White);

    public void QuitApplication()
    {
        if (_window?.DispatcherQueue is { HasThreadAccess: false } queue)
        {
            queue.TryEnqueue(QuitApplication);
            return;
        }
        _quitting = true;
        _trayIcon?.Dispose();
        _window?.Close();
        Exit();
    }

    private static string InstancePidFile => Path.Combine(EnWallPaper.Core.AppPaths.LocalCache, "instance.pid");

    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int dwProcessId);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hWnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint hWnd, int nCmdShow);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint hWnd);

    private sealed class ActionCommand : ICommand
    {
        private readonly Action _action;
        public ActionCommand(Action action) => _action = action;
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => _action();
        public event EventHandler? CanExecuteChanged;
    }
}
