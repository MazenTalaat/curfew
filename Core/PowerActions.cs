using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Curfew;

public enum PowerAction { Shutdown, Restart, Sleep, Hibernate, SignOut, Lock, ScreenOff, Remind }

public static class PowerActions
{
    [DllImport("powrprof.dll", SetLastError = true)]
    private static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

    [DllImport("powrprof.dll")]
    private static extern bool IsPwrHibernateAllowed();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool LockWorkStation();

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    public static bool HibernateAvailable
    {
        get { try { return IsPwrHibernateAllowed(); } catch { return false; } }
    }

    /// <summary>Whether "force apps to close" means anything for this action.</summary>
    public static bool SupportsForce(PowerAction a) =>
        a is PowerAction.Shutdown or PowerAction.Restart or PowerAction.SignOut;

    public static string Verb(PowerAction a) => a switch
    {
        PowerAction.Shutdown => "Shut down",
        PowerAction.Restart => "Restart",
        PowerAction.Sleep => "Sleep",
        PowerAction.Hibernate => "Hibernate",
        PowerAction.SignOut => "Sign out",
        PowerAction.Lock => "Lock",
        PowerAction.ScreenOff => "Screen off",
        _ => "Remind me",
    };

    public static string Progressive(PowerAction a) => a switch
    {
        PowerAction.Shutdown => "Shutting down",
        PowerAction.Restart => "Restarting",
        PowerAction.Sleep => "Going to sleep",
        PowerAction.Hibernate => "Hibernating",
        PowerAction.SignOut => "Signing out",
        PowerAction.Lock => "Locking",
        PowerAction.ScreenOff => "Turning the screen off",
        _ => "Reminding you",
    };

    public static void Execute(PowerAction a, bool force)
    {
        string f = force ? " /f" : "";
        switch (a)
        {
            case PowerAction.Shutdown: Run("shutdown", "/s /t 0" + f); break;
            case PowerAction.Restart: Run("shutdown", "/r /t 0" + f); break;
            case PowerAction.SignOut: Run("shutdown", "/l" + f); break;
            case PowerAction.Sleep: SetSuspendState(false, false, false); break;
            case PowerAction.Hibernate: SetSuspendState(true, false, false); break;
            case PowerAction.Lock: LockWorkStation(); break;
            case PowerAction.ScreenOff:
                // HWND_BROADCAST, WM_SYSCOMMAND, SC_MONITORPOWER, 2 = off
                PostMessage(new IntPtr(0xFFFF), 0x0112, new IntPtr(0xF170), new IntPtr(2));
                break;
        }
    }

    private static void Run(string file, string args)
    {
        var psi = new ProcessStartInfo(file, args) { CreateNoWindow = true, UseShellExecute = false };
        Process.Start(psi)?.Dispose();
    }

    // ---- keep the PC awake while a timer is pending, so idle-sleep can't eat the timer ----
    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);
    private const uint ES_CONTINUOUS = 0x80000000, ES_SYSTEM_REQUIRED = 0x00000001;

    public static void KeepAwake(bool on) =>
        SetThreadExecutionState(on ? ES_CONTINUOUS | ES_SYSTEM_REQUIRED : ES_CONTINUOUS);
}
