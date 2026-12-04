using System;
using System.Globalization;
using System.Windows;

namespace Curfew;

public static class Ui
{
    public static readonly DependencyProperty GlyphProperty = DependencyProperty.RegisterAttached(
        "Glyph", typeof(string), typeof(Ui), new FrameworkPropertyMetadata(""));

    public static string GetGlyph(DependencyObject o) => (string)o.GetValue(GlyphProperty);
    public static void SetGlyph(DependencyObject o, string v) => o.SetValue(GlyphProperty, v);

    private static readonly bool Use24h =
        !CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains('h');

    /// <summary>"11:42 PM" or "23:42" depending on the user's regional preference; always Latin digits.</summary>
    public static string Clock(DateTime t) =>
        t.ToString(Use24h ? "HH:mm" : "h:mm tt", CultureInfo.InvariantCulture);

    /// <summary>"11:42 PM", "11:42 PM tomorrow", or "Fri 11:42 PM".</summary>
    public static string When(DateTime t)
    {
        var days = (t.Date - DateTime.Today).Days;
        return days switch
        {
            0 => Clock(t),
            1 => Clock(t) + " tomorrow",
            _ => t.ToString("ddd ", CultureInfo.InvariantCulture) + Clock(t),
        };
    }

    public static string Hms(int totalSeconds)
    {
        if (totalSeconds < 0) totalSeconds = 0;
        int h = totalSeconds / 3600, m = totalSeconds % 3600 / 60, s = totalSeconds % 60;
        return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m}:{s:00}";
    }

    public static string Span(TimeSpan span)
    {
        if (span.TotalSeconds < 59.5) return $"{Math.Max(1, (int)Math.Round(span.TotalSeconds))} sec";
        int mins = (int)Math.Ceiling(span.TotalMinutes - 0.0001);
        int h = mins / 60, m = mins % 60;
        if (h == 0) return $"{m} min";
        return m == 0 ? $"{h} h" : $"{h} h {m} min";
    }
}
