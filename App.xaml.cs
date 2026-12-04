using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;

namespace Curfew;

public partial class App : Application
{
    private const string Id = "Curfew-7f3c2a91";
    public const string ShowEventName = Id + ".show";
    public const string ExitEventName = Id + ".exit";

    public static Settings Settings { get; private set; } = new();
    public static TimerEngine Timer { get; } = new();
    public static bool IsExiting { get; private set; }

    private Mutex? _mutex;
    private EventWaitHandle? _showEvent, _exitEvent;
    private MainWindow? _main;
    private Tray? _tray;
    private HeadsUpWindow? _popup;
    private bool _toldAboutTray;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, ex) =>
        {
            // a timer app that silently dies is worse than one that logs and carries on
            try
            {
                System.IO.Directory.CreateDirectory(Settings.Dir);
                System.IO.File.AppendAllText(Path.Combine(Settings.Dir, "error.log"),
                    $"[{DateTime.Now:u}] {ex.Exception}\n\n");
            }
            catch { }
            ex.Handled = true;
        };
        var args = e.Args.Select(a => a.ToLowerInvariant()).ToArray();
        var exe = Path.GetFileNameWithoutExtension(Environment.ProcessPath ?? "").ToLowerInvariant();

        Settings = Settings.Load();
        ThemeManager.Init(Settings.Theme);

        if (args.Contains("--uninstall") && args.Contains("--quiet"))
        {
            Installer.Uninstall();
            Shutdown();
            return;
        }

        if (args.Contains("--uninstall") || args.Contains("--install") || exe.Contains("setup"))
        {
            var setup = new SetupWindow(uninstall: args.Contains("--uninstall"));
            setup.Closed += (_, _) => Shutdown();
            setup.Show();
            return;
        }

        _mutex = new Mutex(true, Id + ".mutex", out bool firstInstance);
        if (!firstInstance)
        {
            Signal(ShowEventName);
            Shutdown();
            return;
        }

        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        _exitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ExitEventName);
        ThreadPool.RegisterWaitForSingleObject(_showEvent, (_, _) => Dispatcher.BeginInvoke(ShowMain), null, -1, false);
        ThreadPool.RegisterWaitForSingleObject(_exitEvent, (_, _) => Dispatcher.BeginInvoke(ExitApp), null, -1, true);

        Timer.WarningDue += ShowHeadsUp;
        Timer.Fired += OnFired;

        _main = new MainWindow();
        MainWindow = _main;

        _tray = new Tray(Timer);
        _tray.OpenRequested += ShowMain;
        _tray.ExitRequested += ExitApp;
        _tray.QuickStartRequested += d => Timer.Start(d, Settings.Action, Settings.Force, Settings.Warn);

        if (!args.Contains("--tray")) _main.Show();

#if DEBUG
        var dev = Environment.GetEnvironmentVariable("CURFEW_DEV_TRAY");
        if (!string.IsNullOrEmpty(dev))
        {
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            t.Tick += (_, _) => { t.Stop(); _tray.DebugPreview(dev); };
            t.Start();
        }
#endif
    }

    /// <summary>Sets a named event in another running Curfew process, if there is one.</summary>
    public static bool Signal(string name)
    {
        try
        {
            using var ev = EventWaitHandle.OpenExisting(name);
            ev.Set();
            return true;
        }
        catch { return false; }
    }

    public void ShowMain()
    {
        if (_main == null) return;
        _main.Show();
        if (_main.WindowState == WindowState.Minimized) _main.WindowState = WindowState.Normal;
        _main.Activate();
        _main.Topmost = true;
        _main.Topmost = false;
        _main.Focus();
    }

    public void OnMainWindowCloseRequested()
    {
        if (Timer.IsActive || Settings.StayInTray)
        {
            _main?.Hide();
            if (!_toldAboutTray && _tray != null)
            {
                _toldAboutTray = true;
                _tray.ShowBalloon("Curfew is still running",
                    Timer.IsActive
                        ? $"{PowerActions.Progressive(Timer.Action)} at {Ui.When(Timer.TargetLocal)}. Click the tray icon to open it."
                        : "Click the tray icon to open it again.");
            }
            return;
        }
        ExitApp();
    }

    private void ShowHeadsUp()
    {
        _popup?.Close();
        _popup = new HeadsUpWindow(reminder: false);
        _popup.Closed += (s, _) => { if (ReferenceEquals(_popup, s)) _popup = null; };
        _popup.Show();
    }

    private void OnFired(PowerAction action, bool force)
    {
        if (action == PowerAction.Remind)
        {
            var w = new HeadsUpWindow(reminder: true);
            w.Show();
            return;
        }
        try
        {
            PowerActions.Execute(action, force);
        }
        catch (Exception ex)
        {
            ShowMain();
            MessageBox.Show($"Couldn't {PowerActions.Verb(action).ToLowerInvariant()}:\n{ex.Message}", "Curfew",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public void ExitApp()
    {
        if (IsExiting) return;
        IsExiting = true;
        Timer.Cancel();
        Settings.Save();
        _tray?.Dispose();
        _tray = null;
        try { _mutex?.ReleaseMutex(); } catch { }
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _tray = null;
        base.OnExit(e);
    }
}
