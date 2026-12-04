using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shell;
using System.Windows.Threading;

namespace Curfew;

public partial class MainWindow : Window
{
    private const int MaxCountdown = 99 * 3600 + 59 * 60 + 59;

    private readonly TimerEngine _t = App.Timer;
    private readonly Settings _s = App.Settings;
    private int _inTotal;      // countdown mode, seconds
    private int _atMinutes;    // "at a time" mode, minute of day
    private bool _suppress;

    public MainWindow()
    {
        InitializeComponent();

        _inTotal = Math.Clamp(_s.Hours * 3600 + _s.Minutes * 60 + _s.Seconds, 0, MaxCountdown);
        _atMinutes = Math.Clamp(_s.AtHour, 0, 23) * 60 + Math.Clamp(_s.AtMinute, 0, 59);

        foreach (var rb in ActionGrid.Children.OfType<RadioButton>())
        {
            var action = Enum.Parse<PowerAction>((string)rb.Tag);
            if (action == PowerAction.Hibernate && !PowerActions.HibernateAvailable)
            {
                rb.IsEnabled = false;
                ToolTipService.SetShowOnDisabled(rb, true);
                rb.ToolTip = "Hibernation is turned off on this PC";
                if (_s.Action == PowerAction.Hibernate) _s.Action = PowerAction.Shutdown;
            }
            rb.IsChecked = action == _s.Action;
            rb.Checked += Action_Checked;
        }

        (_s.AtMode ? ModeAt : ModeIn).IsChecked = true;
        ForceSwitch.IsChecked = _s.Force;
        WarnSwitch.IsChecked = _s.Warn;
        TraySwitch.IsChecked = _s.StayInTray;

        foreach (var box in new[] { HBox, MBox, SBox }) WireDigitBox(box);

        _t.Changed += SyncState;
        _t.Ticked += Refresh;
        ThemeManager.Changed += UpdateThemeButton;

        // keeps "at 11:42 PM" honest while idle
        var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        clock.Tick += (_, _) => { if (!_t.IsActive) Refresh(); };
        clock.Start();

        PreviewKeyDown += Window_PreviewKeyDown;
        UpdateThemeButton();
        SyncState();
    }

    private PowerAction SelectedAction =>
        ActionGrid.Children.OfType<RadioButton>()
            .Where(r => r.IsChecked == true)
            .Select(r => Enum.Parse<PowerAction>((string)r.Tag))
            .DefaultIfEmpty(PowerAction.Shutdown).First();

    private bool AtMode => ModeAt.IsChecked == true;

    private TimeSpan PlannedDuration()
    {
        if (!AtMode) return TimeSpan.FromSeconds(_inTotal);
        var now = DateTime.Now;
        var target = now.Date.AddMinutes(_atMinutes);
        if (target <= now) target = target.AddDays(1);
        return target - now;
    }

    // ---------------------------------------------------------------- state → UI

    private void SyncState()
    {
        bool active = _t.IsActive;
        bool paused = _t.State == TimerState.Paused;

        StartBtn.Visibility = active ? Visibility.Collapsed : Visibility.Visible;
        RunningPanel.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        PauseBtn.Content = paused ? "Resume" : "Pause";

        ActionGrid.IsEnabled = !active;
        ModeHost.IsEnabled = !active;
        ClearBtn.IsEnabled = !active;
        foreach (var b in new[] { HBox, MBox, SBox })
        {
            b.IsReadOnly = active;
            b.Focusable = !active;
            b.Cursor = active ? Cursors.Arrow : Cursors.IBeam;
        }
        if (active) Keyboard.ClearFocus();

        Ruler.SetResourceReference(TickRuler.LitBrushProperty,
            !active ? "B.Faint" : paused ? "B.Muted" : "B.Accent");

        Taskbar.ProgressState = !active ? TaskbarItemProgressState.None
            : paused ? TaskbarItemProgressState.Paused : TaskbarItemProgressState.Normal;

        UpdateForceAvailability();
        LayoutDigits();
        Refresh();
    }

    private void LayoutDigits()
    {
        bool showSeconds = _t.IsActive || !AtMode;
        var vis = showSeconds ? Visibility.Visible : Visibility.Collapsed;
        SBox.Visibility = SColon.Visibility = SLabel.Visibility = vis;
        bool clockFace = AtMode && !_t.IsActive;
        HLabel.Text = clockFace ? "hour" : "hours";
        MLabel.Text = clockFace ? "minute" : "minutes";
    }

    private void Refresh()
    {
        RenderDigits(false);
        var verb = PowerActions.Verb(_t.IsActive ? _t.Action : SelectedAction);

        if (_t.IsActive)
        {
            int left = _t.RemainingSeconds;
            Ruler.Fraction = _t.FractionLeft;
            Taskbar.ProgressValue = 1 - _t.FractionLeft;
            InfoText.Text = _t.State == TimerState.Paused
                ? $"Paused with {Ui.Hms(left)} left"
                : $"{PowerActions.Progressive(_t.Action)} at {Ui.When(_t.TargetLocal)}";
            Title = $"{Ui.Hms(left)} · Curfew";
            return;
        }

        Title = "Curfew";
        Ruler.Fraction = 1;
        var d = PlannedDuration();
        bool ok = d.TotalSeconds >= 1;
        StartBtn.IsEnabled = ok;
        if (!ok)
        {
            StartBtn.Content = "Set a time";
            InfoText.Text = "Scroll or type on the numbers";
        }
        else if (AtMode)
        {
            StartBtn.Content = $"{verb} at {Ui.When(DateTime.Now + d)}";
            InfoText.Text = $"That's in {Ui.Span(d)}";
        }
        else
        {
            StartBtn.Content = $"{verb} in {Ui.Span(d)}";
            InfoText.Text = $"Ends at {Ui.When(DateTime.Now + d)}";
        }
    }

    private void RenderDigits(bool includeFocused)
    {
        int h, m, s;
        if (_t.IsActive)
        {
            int left = _t.RemainingSeconds;
            h = left / 3600; m = left % 3600 / 60; s = left % 60;
        }
        else if (AtMode)
        {
            h = _atMinutes / 60; m = _atMinutes % 60; s = 0;
        }
        else
        {
            h = _inTotal / 3600; m = _inTotal % 3600 / 60; s = _inTotal % 60;
        }

        _suppress = true;
        Set(HBox, h); Set(MBox, m); Set(SBox, s);
        _suppress = false;

        void Set(TextBox box, int v)
        {
            if (!includeFocused && box.IsKeyboardFocused) return;
            var text = v.ToString("00");
            box.MaxLength = Math.Max(2, text.Length);
            if (box.Text != text) box.Text = text;
        }
    }

    private void UpdateForceAvailability()
    {
        var a = _t.IsActive ? _t.Action : SelectedAction;
        ForceSwitch.IsEnabled = PowerActions.SupportsForce(a);
        WarnSwitch.IsEnabled = a != PowerAction.Remind;
    }

    // ---------------------------------------------------------------- digit boxes

    private void WireDigitBox(TextBox box)
    {
        box.PreviewTextInput += (_, e) => e.Handled = !e.Text.All(char.IsAsciiDigit);
        DataObject.AddPastingHandler(box, (_, e) => e.CancelCommand());
        box.GotKeyboardFocus += (_, _) => box.Dispatcher.BeginInvoke(box.SelectAll);
        box.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (box.IsReadOnly || box.IsKeyboardFocusWithin) return;
            box.Focus();
            e.Handled = true;
        };
        box.LostKeyboardFocus += (_, _) => RenderDigits(true);
        box.TextChanged += (_, _) => { if (!_suppress) ReadDigits(); };
        box.PreviewMouseWheel += (_, e) =>
        {
            if (_t.IsActive) return;
            int step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 5 : 1;
            Adjust(box, e.Delta > 0 ? step : -step);
            e.Handled = true;
        };
        box.PreviewKeyDown += (_, e) =>
        {
            if (_t.IsActive) return;
            int step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 5 : 1;
            switch (e.Key)
            {
                case Key.Up: Adjust(box, step); box.SelectAll(); e.Handled = true; break;
                case Key.Down: Adjust(box, -step); box.SelectAll(); e.Handled = true; break;
                case Key.Space: e.Handled = true; break;
            }
        };
    }

    private void ReadDigits()
    {
        if (_t.IsActive) return;
        int P(TextBox b) => int.TryParse(b.Text, out var v) ? v : 0;
        if (AtMode)
            _atMinutes = Math.Clamp(P(HBox), 0, 23) * 60 + Math.Clamp(P(MBox), 0, 59);
        else
            _inTotal = Math.Clamp(P(HBox), 0, 99) * 3600 + Math.Clamp(P(MBox), 0, 59) * 60 + Math.Clamp(P(SBox), 0, 59);
        SaveTime();
        Refresh();
    }

    private void Adjust(TextBox box, int delta)
    {
        if (AtMode)
        {
            int unit = box == HBox ? 60 : 1;
            _atMinutes = ((_atMinutes + delta * unit) % 1440 + 1440) % 1440;
        }
        else
        {
            int unit = box == HBox ? 3600 : box == MBox ? 60 : 1;
            _inTotal = Math.Clamp(_inTotal + delta * unit, 0, MaxCountdown);
        }
        SaveTime();
        RenderDigits(true);
        Refresh();
    }

    private void SaveTime()
    {
        _s.Hours = _inTotal / 3600; _s.Minutes = _inTotal % 3600 / 60; _s.Seconds = _inTotal % 60;
        _s.AtHour = _atMinutes / 60; _s.AtMinute = _atMinutes % 60;
    }

    // ---------------------------------------------------------------- handlers

    private void Action_Checked(object sender, RoutedEventArgs e)
    {
        _s.Action = SelectedAction;
        _s.Save();
        UpdateForceAvailability();
        Refresh();
    }

    private void Mode_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized || HBox == null) return;
        _s.AtMode = AtMode;
        _s.Save();
        Keyboard.ClearFocus();
        LayoutDigits();
        RenderDigits(true);
        Refresh();
    }

    private void Preset_Click(object sender, RoutedEventArgs e)
    {
        int secs = int.Parse((string)((Button)sender).Tag);
        if (_t.IsActive) { _t.Extend(TimeSpan.FromSeconds(secs)); return; }
        Keyboard.ClearFocus();
        if (AtMode) _atMinutes = (_atMinutes + secs / 60) % 1440;
        else _inTotal = Math.Clamp(_inTotal + secs, 0, MaxCountdown);
        SaveTime();
        RenderDigits(true);
        Refresh();
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        Keyboard.ClearFocus();
        if (AtMode) _atMinutes = NowMinute();
        else _inTotal = 0;
        SaveTime();
        RenderDigits(true);
        Refresh();
    }

    private static int NowMinute()
    {
        var n = DateTime.Now;
        return (n.Hour * 60 + n.Minute + 1) % 1440;
    }

    private void Option_Click(object sender, RoutedEventArgs e)
    {
        _s.Force = ForceSwitch.IsChecked == true;
        _s.Warn = WarnSwitch.IsChecked == true;
        _s.StayInTray = TraySwitch.IsChecked == true;
        _t.Force = _s.Force;
        _t.Warn = _s.Warn;
        _s.Save();
    }

    private void Start_Click(object sender, RoutedEventArgs e) => StartTimer();

    private void StartTimer()
    {
        if (_t.IsActive) return;
        Keyboard.ClearFocus();
        ReadDigitsIfFocused();
        var d = PlannedDuration();
        if (d.TotalSeconds < 1) return;
        _s.Save();
        _t.Start(d, SelectedAction, _s.Force, _s.Warn);
    }

    private void ReadDigitsIfFocused()
    {
        if (HBox.IsKeyboardFocused || MBox.IsKeyboardFocused || SBox.IsKeyboardFocused) ReadDigits();
    }

    private void Pause_Click(object sender, RoutedEventArgs e) => _t.TogglePause();
    private void Snooze_Click(object sender, RoutedEventArgs e) => _t.Extend(TimeSpan.FromMinutes(10));
    private void Cancel_Click(object sender, RoutedEventArgs e) => _t.Cancel();

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        bool inBox = Keyboard.FocusedElement is TextBox;
        switch (e.Key)
        {
            case Key.Enter when !_t.IsActive:
                ReadDigits();
                StartTimer();
                e.Handled = true;
                break;
            case Key.Escape when _t.IsActive:
                _t.Cancel();
                e.Handled = true;
                break;
            case Key.Escape when inBox:
                Keyboard.ClearFocus();
                e.Handled = true;
                break;
            case Key.Space when _t.IsActive && !inBox:
                _t.TogglePause();
                e.Handled = true;
                break;
        }
    }

    // ---------------------------------------------------------------- chrome

    private void ThemeBtn_Click(object sender, RoutedEventArgs e)
    {
        _s.Theme = ThemeManager.Cycle();
        _s.Save();
    }

    private void UpdateThemeButton()
    {
        (ThemeBtn.Content, ThemeBtn.ToolTip) = ThemeManager.Preference switch
        {
            "light" => ("", "Theme: light"),
            "dark" => ("", "Theme: dark"),
            _ => ("", "Theme: follows Windows"),
        };
        Ruler.InvalidateVisual();
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!App.IsExiting)
        {
            e.Cancel = true;
            ((App)Application.Current).OnMainWindowCloseRequested();
        }
        base.OnClosing(e);
    }
}
