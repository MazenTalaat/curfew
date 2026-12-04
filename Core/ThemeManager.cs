using System;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace Curfew;

public static class ThemeManager
{
    private const string PersonalizeKey =
        @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    public static string Preference { get; private set; } = "system";
    public static bool IsDark { get; private set; }
    public static event Action? Changed;

    public static void Init(string preference)
    {
        Preference = Normalize(preference);
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color)
                Application.Current?.Dispatcher.BeginInvoke(Apply);
        };
        Apply();
    }

    public static string Cycle()
    {
        Preference = Preference switch { "system" => "light", "light" => "dark", _ => "system" };
        Apply();
        return Preference;
    }

    public static bool SystemAppsDark() => ReadDword("AppsUseLightTheme", 1) == 0;
    public static bool TaskbarDark() => ReadDword("SystemUsesLightTheme", 0) == 0;

    public static Color Color(string key) =>
        Application.Current.Resources[key] is Color c ? c : Colors.Magenta;

    private static void Apply()
    {
        bool dark = Preference == "dark" || (Preference == "system" && SystemAppsDark());
        IsDark = dark;
        var dict = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/Theme/{(dark ? "Dark" : "Light")}.xaml", UriKind.Absolute),
        };
        var merged = Application.Current.Resources.MergedDictionaries;
        merged[0] = dict;
        Changed?.Invoke();
    }

    private static string Normalize(string? p) => p is "light" or "dark" ? p : "system";

    private static int ReadDword(string name, int fallback)
    {
        try { return Registry.GetValue(PersonalizeKey, name, fallback) is int v ? v : fallback; }
        catch { return fallback; }
    }
}
