using System;
using System.Windows;
using System.Windows.Media.Animation;

namespace Curfew;

/// <summary>Bottom-right popup: the one-minute heads-up, or the "time's up" reminder.</summary>
public partial class HeadsUpWindow : Window
{
    private readonly TimerEngine _t = App.Timer;
    private readonly bool _reminder;

    public HeadsUpWindow(bool reminder)
    {
        InitializeComponent();
        _reminder = reminder;

        if (reminder)
        {
            Heading.Text = "Curfew";
            BigText.Text = "Time's up";
            SubText.Text = $"Your timer finished at {Ui.Clock(DateTime.Now)}.";
            LeftBtn.Content = "Again in 10 min";
            RightBtn.Content = "Dismiss";
        }
        else
        {
            Heading.Text = $"{PowerActions.Progressive(_t.Action)} in";
            SubText.Text = "Save your work, or push it back.";
            LeftBtn.Content = "+10 min";
            RightBtn.Content = "Cancel";
            _t.Ticked += OnTick;
            _t.Changed += OnChanged;
            OnTick();
        }

        Loaded += (_, _) => PlaceAndFadeIn();
        Closed += (_, _) => { _closed = true; _t.Ticked -= OnTick; _t.Changed -= OnChanged; };
    }

    private bool _closed;

    private void SafeClose()
    {
        if (_closed) return;
        _closed = true;
        Close();
    }

    private void OnTick()
    {
        if (_reminder) return;
        BigText.Text = Ui.Hms(_t.RemainingSeconds);
        if (_t.Remaining > TimerEngine.WarnLead + TimeSpan.FromSeconds(1)) SafeClose();
    }

    private void OnChanged()
    {
        if (!_t.IsActive) SafeClose();
        else Heading.Text = _t.State == TimerState.Paused
            ? "Paused"
            : $"{PowerActions.Progressive(_t.Action)} in";
    }

    private void PlaceAndFadeIn()
    {
        var area = SystemParameters.WorkArea;
        Left = area.Right - ActualWidth - 16;
        Top = area.Bottom - ActualHeight - 16;
        Opacity = 0;
        BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(180)));
    }

    private void Left_Click(object sender, RoutedEventArgs e)
    {
        if (_reminder)
        {
            if (!_t.IsActive) _t.Start(TimeSpan.FromMinutes(10), PowerAction.Remind, false, false);
        }
        else _t.Extend(TimeSpan.FromMinutes(10));
        SafeClose();
    }

    private void Right_Click(object sender, RoutedEventArgs e)
    {
        if (!_reminder) _t.Cancel();
        SafeClose();
    }

    private void Hide_Click(object sender, RoutedEventArgs e) => SafeClose();
}
