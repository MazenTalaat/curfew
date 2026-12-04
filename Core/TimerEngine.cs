using System;
using System.Windows.Threading;

namespace Curfew;

public enum TimerState { Idle, Running, Paused }

/// <summary>Wall-clock based countdown shared by the window, tray and heads-up popup.</summary>
public sealed class TimerEngine
{
    public static readonly TimeSpan WarnLead = TimeSpan.FromSeconds(60);

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private DateTime _targetUtc;
    private TimeSpan _pausedRemaining;
    private bool _warned;

    public TimerState State { get; private set; }
    public PowerAction Action { get; private set; }
    public bool Force { get; set; }
    public bool Warn { get; set; }
    public TimeSpan Total { get; private set; }

    public event Action? Changed;
    public event Action? Ticked;
    public event Action? WarningDue;
    public event Action<PowerAction, bool>? Fired;

    public TimerEngine() => _timer.Tick += (_, _) => OnTick();

    public bool IsActive => State != TimerState.Idle;

    public TimeSpan Remaining => State switch
    {
        TimerState.Running => Max(TimeSpan.Zero, _targetUtc - DateTime.UtcNow),
        TimerState.Paused => _pausedRemaining,
        _ => TimeSpan.Zero,
    };

    /// <summary>Remaining rounded up to whole seconds, so the display never shows 0 before firing.</summary>
    public int RemainingSeconds => (int)Math.Ceiling(Remaining.TotalSeconds - 0.001);

    public DateTime TargetLocal => State == TimerState.Running
        ? _targetUtc.ToLocalTime()
        : DateTime.Now + _pausedRemaining;

    /// <summary>Fraction of the total that is still left (1 → 0).</summary>
    public double FractionLeft => Total.TotalSeconds <= 0 ? 0
        : Math.Clamp(Remaining.TotalSeconds / Total.TotalSeconds, 0, 1);

    public void Start(TimeSpan duration, PowerAction action, bool force, bool warn)
    {
        if (duration <= TimeSpan.Zero) return;
        Total = duration;
        _targetUtc = DateTime.UtcNow + duration;
        Action = action;
        Force = force;
        Warn = warn;
        _warned = duration <= WarnLead;
        State = TimerState.Running;
        _timer.Start();
        PowerActions.KeepAwake(true);
        Changed?.Invoke();
        Ticked?.Invoke();
    }

    public void TogglePause()
    {
        if (State == TimerState.Running) Pause();
        else if (State == TimerState.Paused) Resume();
    }

    public void Pause()
    {
        if (State != TimerState.Running) return;
        _pausedRemaining = Remaining;
        State = TimerState.Paused;
        _timer.Stop();
        PowerActions.KeepAwake(false);
        Changed?.Invoke();
        Ticked?.Invoke();
    }

    public void Resume()
    {
        if (State != TimerState.Paused) return;
        _targetUtc = DateTime.UtcNow + _pausedRemaining;
        State = TimerState.Running;
        _timer.Start();
        PowerActions.KeepAwake(true);
        Changed?.Invoke();
        Ticked?.Invoke();
    }

    public void Cancel()
    {
        if (State == TimerState.Idle) return;
        Stop();
        Changed?.Invoke();
    }

    public void Extend(TimeSpan by)
    {
        if (State == TimerState.Running) _targetUtc += by;
        else if (State == TimerState.Paused) _pausedRemaining += by;
        else return;
        Total += by;
        if (Remaining > WarnLead) _warned = false;
        Changed?.Invoke();
        Ticked?.Invoke();
    }

    public void FireNow()
    {
        if (State == TimerState.Idle) return;
        Complete();
    }

    private void OnTick()
    {
        var left = Remaining;
        Ticked?.Invoke();
        if (!_warned && Warn && Action != PowerAction.Remind && left <= WarnLead)
        {
            _warned = true;
            WarningDue?.Invoke();
        }
        if (left <= TimeSpan.Zero) Complete();
    }

    private void Complete()
    {
        var action = Action;
        var force = Force;
        Stop();
        Changed?.Invoke();
        Fired?.Invoke(action, force);
    }

    private void Stop()
    {
        _timer.Stop();
        State = TimerState.Idle;
        PowerActions.KeepAwake(false);
    }

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;
}
