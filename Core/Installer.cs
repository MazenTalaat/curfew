using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;

namespace Curfew;

/// <summary>Per-user install: no admin rights, shows up in Settings → Apps for clean removal.</summary>
public static class Installer
{
    public const string Version = "1.0.0";

    public static string Dir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Curfew");
    public static string ExePath => Path.Combine(Dir, "Curfew.exe");

    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Curfew";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private static string StartMenuLink => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Curfew.lnk");
    private static string DesktopLink => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Curfew.lnk");

    public static bool IsInstalled => File.Exists(ExePath);

    public static bool AutostartEnabled
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue("Curfew") != null;
        }
    }

    public static bool DesktopLinkExists => File.Exists(DesktopLink);

    public static void Install(bool desktopShortcut, bool autostart)
    {
        // a copy that is already running would lock Curfew.exe
        App.Signal(App.ExitEventName);

        Directory.CreateDirectory(Dir);
        var source = Environment.ProcessPath ?? throw new InvalidOperationException("Can't find the setup file.");
        if (!string.Equals(Path.GetFullPath(source), Path.GetFullPath(ExePath), StringComparison.OrdinalIgnoreCase))
            CopyWithRetry(source, ExePath);

        CreateShortcut(StartMenuLink, ExePath);
        if (desktopShortcut) CreateShortcut(DesktopLink, ExePath);
        else TryDelete(DesktopLink);

        using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (autostart) run.SetValue("Curfew", $"\"{ExePath}\" --tray");
            else run.DeleteValue("Curfew", false);
        }

        using var k = Registry.CurrentUser.CreateSubKey(UninstallKey);
        k.SetValue("DisplayName", "Curfew");
        k.SetValue("DisplayVersion", Version);
        k.SetValue("Publisher", "Curfew");
        k.SetValue("DisplayIcon", ExePath + ",0");
        k.SetValue("InstallLocation", Dir);
        k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
        k.SetValue("UninstallString", $"\"{ExePath}\" --uninstall");
        k.SetValue("QuietUninstallString", $"\"{ExePath}\" --uninstall --quiet");
        k.SetValue("NoModify", 1, RegistryValueKind.DWord);
        k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        k.SetValue("EstimatedSize", (int)Math.Max(1, new FileInfo(ExePath).Length / 1024), RegistryValueKind.DWord);
    }

    public static void Uninstall()
    {
        App.Signal(App.ExitEventName);

        TryDelete(StartMenuLink);
        TryDelete(DesktopLink);
        using (var run = Registry.CurrentUser.OpenSubKey(RunKey, writable: true))
            run?.DeleteValue("Curfew", false);
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        try { Directory.Delete(Settings.Dir, true); } catch { }

        // We may be running from the folder we're removing, so let cmd finish the job after we exit.
        var psi = new ProcessStartInfo("cmd.exe",
            $"/c ping 127.0.0.1 -n 3 >nul & rmdir /s /q \"{Dir}\"")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            WorkingDirectory = Path.GetTempPath(),
        };
        Process.Start(psi)?.Dispose();
    }

    public static void LaunchInstalled()
    {
        Process.Start(new ProcessStartInfo(ExePath) { UseShellExecute = true, WorkingDirectory = Dir })?.Dispose();
    }

    private static void CopyWithRetry(string from, string to)
    {
        for (int attempt = 0; ; attempt++)
        {
            try { File.Copy(from, to, overwrite: true); return; }
            catch (IOException) when (attempt < 25) { Thread.Sleep(200); }
            catch (UnauthorizedAccessException) when (attempt < 25) { Thread.Sleep(200); }
        }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    private static void CreateShortcut(string linkPath, string target)
    {
        var type = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("WScript.Shell is unavailable.");
        object shell = Activator.CreateInstance(type)!;
        try
        {
            dynamic sh = shell;
            dynamic link = sh.CreateShortcut(linkPath);
            link.TargetPath = target;
            link.WorkingDirectory = Path.GetDirectoryName(target);
            link.IconLocation = target + ",0";
            link.Description = "Shutdown timer";
            link.Save();
            Marshal.FinalReleaseComObject(link);
        }
        finally
        {
            Marshal.FinalReleaseComObject(shell);
        }
    }
}
