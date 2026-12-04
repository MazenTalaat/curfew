using System;
using System.Windows;
using System.Windows.Media;

namespace Curfew;

/// <summary>A row of ruler ticks. Lit ticks show how much time is left; they burn down right-to-left.</summary>
public sealed class TickRuler : FrameworkElement
{
    public static readonly DependencyProperty FractionProperty = DependencyProperty.Register(
        nameof(Fraction), typeof(double), typeof(TickRuler),
        new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LitBrushProperty = DependencyProperty.Register(
        nameof(LitBrush), typeof(Brush), typeof(TickRuler),
        new FrameworkPropertyMetadata(Brushes.OrangeRed, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty DimBrushProperty = DependencyProperty.Register(
        nameof(DimBrush), typeof(Brush), typeof(TickRuler),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    public double Fraction { get => (double)GetValue(FractionProperty); set => SetValue(FractionProperty, value); }
    public Brush LitBrush { get => (Brush)GetValue(LitBrushProperty); set => SetValue(LitBrushProperty, value); }
    public Brush DimBrush { get => (Brush)GetValue(DimBrushProperty); set => SetValue(DimBrushProperty, value); }

    public int Count { get; set; } = 61;

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;

        var dpi = VisualTreeHelper.GetDpi(this);
        double px = 1 / dpi.DpiScaleX;

        int n = Count;
        int lit = (int)Math.Ceiling(Fraction * n - 1e-9);
        double step = (w - 2) / (n - 1);

        var litMajor = new Pen(LitBrush, 2 * px * Math.Round(dpi.DpiScaleX));
        var litMinor = new Pen(LitBrush, Math.Max(1, Math.Round(dpi.DpiScaleX)) * px);
        var dimMajor = new Pen(DimBrush, litMajor.Thickness);
        var dimMinor = new Pen(DimBrush, litMinor.Thickness);
        foreach (var p in new[] { litMajor, litMinor, dimMajor, dimMinor }) p.Freeze();

        for (int i = 0; i < n; i++)
        {
            bool major = i % 10 == 0;
            bool mid = !major && i % 5 == 0;
            double len = major ? h : mid ? h * 0.62 : h * 0.4;
            double x = Snap(1 + i * step, px);
            bool on = i < lit;
            var pen = on ? (major ? litMajor : litMinor) : (major ? dimMajor : dimMinor);
            double top = (h - len) / 2;
            dc.DrawLine(pen, new Point(x, top), new Point(x, top + len));
        }
    }

    private static double Snap(double v, double px) => Math.Round(v / px) * px + px / 2;
}
