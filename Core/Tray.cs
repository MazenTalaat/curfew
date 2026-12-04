using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using WF = System.Windows.Forms;
using WMColor = System.Windows.Media.Color;

namespace Curfew;

/// <summary>Tray icon whose ring drains as the timer runs, plus a themed right-click menu.</summary>
public sealed class Tray : IDisposable
{
    private readonly TimerEngine _t;
    private readonly WF.NotifyIcon _icon;
    private readonly WF.ContextMenuStrip _menu;
    private IntPtr _hIcon;
    private string _lastIconKey = "";

    public event Action? OpenRequested;
    public event Action? ExitRequested;
    public event Action<TimeSpan>? QuickStartRequested;

    public Tray(TimerEngine timer)
    {
        _t = timer;
        _menu = new WF.ContextMenuStrip
        {
            ShowImageMargin = false,
            ShowCheckMargin = false,
            Padding = new WF.Padding(0, 4, 0, 4),
            Font = new Font("Segoe UI", 9.5f),
            DropShadowEnabled = true,
        };
        _menu.Opening += (_, _) => BuildMenu();

        _icon = new WF.NotifyIcon { ContextMenuStrip = _menu, Visible = true, Text = "Curfew" };
        _icon.MouseUp += (_, e) => { if (e.Button == WF.MouseButtons.Left) OpenRequested?.Invoke(); };

        _t.Changed += Update;
        _t.Ticked += Update;
        ThemeManager.Changed += () => { _lastIconKey = ""; Update(); };
        Update();
    }

    public void ShowBalloon(string title, string text) =>
        _icon.ShowBalloonTip(4000, title, text, WF.ToolTipIcon.None);

    // ------------------------------------------------------------ icon

    private void Update()
    {
        string tip = "Curfew";
        if (_t.IsActive)
        {
            tip = _t.State == TimerState.Paused
                ? $"Curfew · paused, {Ui.Hms(_t.RemainingSeconds)} left"
                : $"Curfew · {PowerActions.Verb(_t.Action)} in {Ui.Hms(_t.RemainingSeconds)}";
        }
        if (tip.Length > 127) tip = tip[..127];
        _icon.Text = tip;

        // only redraw when the picture actually changes
        int steps = (int)Math.Ceiling(_t.FractionLeft * 48);
        string key = $"{_t.State}|{steps}|{ThemeManager.TaskbarDark()}";
        if (key == _lastIconKey) return;
        _lastIconKey = key;

        var newHandle = Render(_t.State, _t.FractionLeft);
        _icon.Icon = Icon.FromHandle(newHandle);
        if (_hIcon != IntPtr.Zero) DestroyIcon(_hIcon);
        _hIcon = newHandle;
    }

    private static IntPtr Render(TimerState state, double fraction)
    {
        int size = Math.Max(16, WF.SystemInformation.SmallIconSize.Width);
        bool darkBar = ThemeManager.TaskbarDark();
        Color fg = darkBar ? Color.FromArgb(236, 234, 229) : Color.FromArgb(28, 27, 25);
        Color accent = Color.FromArgb(255, 122, 61);

        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Transparent);

            float stroke = size * 0.15f;
            float inset = stroke / 2 + size * 0.04f;
            var r = new RectangleF(inset, inset, size - 2 * inset, size - 2 * inset);

            if (state == TimerState.Idle)
            {
                using var pen = new Pen(fg, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawArc(pen, r, -50, 280);
                float cx = size / 2f;
                g.DrawLine(pen, cx, size * 0.1f + stroke / 2, cx, size * 0.5f);
            }
            else
            {
                using var track = new Pen(Color.FromArgb(darkBar ? 70 : 60, fg), stroke);
                g.DrawEllipse(track, r);
                var arcColor = state == TimerState.Paused ? fg : accent;
                using var arc = new Pen(arcColor, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                float sweep = (float)(360 * Math.Max(fraction, 0.02));
                if (sweep >= 359.5f) g.DrawEllipse(arc, r);
                else g.DrawArc(arc, r, -90, sweep);
                if (state == TimerState.Paused)
                {
                    using var bar = new SolidBrush(fg);
                    float bw = size * 0.11f, bh = size * 0.32f, cy = size / 2f - bh / 2;
                    g.FillRectangle(bar, size / 2f - bw * 1.6f, cy, bw, bh);
                    g.FillRectangle(bar, size / 2f + bw * 0.6f, cy, bw, bh);
                }
            }
        }
        return bmp.GetHicon();
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

#if DEBUG
    /// <summary>Dev aid: dump icon states to PNG and pop the menu where it can be screenshotted.</summary>
    public void DebugPreview(string dir)
    {
        foreach (var (name, state, frac) in new[] { ("idle", TimerState.Idle, 1.0), ("run70", TimerState.Running, 0.7),
                                                     ("run25", TimerState.Running, 0.25), ("paused", TimerState.Paused, 0.5) })
        {
            var h = Render(state, frac);
            using (var ico = Icon.FromHandle(h))
            using (var bmp = ico.ToBitmap())
            using (var big = new Bitmap(bmp.Width * 4, bmp.Height * 4))
            using (var g = Graphics.FromImage(big))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.Clear(ThemeManager.TaskbarDark() ? Color.FromArgb(32, 32, 32) : Color.FromArgb(230, 230, 230));
                g.DrawImage(bmp, 0, 0, big.Width, big.Height);
                big.Save(System.IO.Path.Combine(dir, $"trayicon_{name}.png"));
            }
            DestroyIcon(h);
        }
        SaveMenu(System.IO.Path.Combine(dir, "traymenu_idle.png"));
        try
        {
            _t.Start(TimeSpan.FromMinutes(10), PowerAction.Remind, false, false);
            SaveMenu(System.IO.Path.Combine(dir, "traymenu_running.png"));
            _t.Cancel();
        }
        catch (Exception ex) { System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "traymenu_err.txt"), ex.ToString()); }
    }

    private void SaveMenu(string path)
    {
        _menu.Show(new Point(-4000, -4000));
        _menu.PerformLayout();
        using var bmp = new Bitmap(_menu.Width, _menu.Height);
        _menu.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
        bmp.Save(path);
        _menu.Close();
    }
#endif

    // ------------------------------------------------------------ menu

    private void BuildMenu()
    {
        var p = Palette.Current();
        _menu.Renderer = new FlatRenderer(p);
        _menu.BackColor = p.Surface;
        _menu.ForeColor = p.Text;
        var old = new WF.ToolStripItem[_menu.Items.Count];
        _menu.Items.CopyTo(old, 0);
        _menu.Items.Clear();
        foreach (var item in old) item.Dispose();

        if (_t.IsActive)
        {
            var status = _t.State == TimerState.Paused
                ? $"Paused · {Ui.Hms(_t.RemainingSeconds)} left"
                : $"{PowerActions.Progressive(_t.Action)} at {Ui.When(_t.TargetLocal)}";
            _menu.Items.Add(new WF.ToolStripLabel(status) { ForeColor = p.Muted, Padding = new WF.Padding(8, 5, 8, 5) });
            _menu.Items.Add(new WF.ToolStripSeparator());
        }

        Add("Open Curfew", () => OpenRequested?.Invoke(), bold: true);
        _menu.Items.Add(new WF.ToolStripSeparator());

        if (_t.IsActive)
        {
            Add(_t.State == TimerState.Paused ? "Resume" : "Pause", _t.TogglePause);
            Add("Add 10 minutes", () => _t.Extend(TimeSpan.FromMinutes(10)));
            Add("Cancel timer", _t.Cancel);
        }
        else
        {
            var verb = PowerActions.Verb(App.Settings.Action);
            foreach (var (label, mins) in new[] { ("30 min", 30), ("1 hour", 60), ("2 hours", 120) })
                Add($"{verb} in {label}", () => QuickStartRequested?.Invoke(TimeSpan.FromMinutes(mins)));
        }

        _menu.Items.Add(new WF.ToolStripSeparator());
        Add("Exit", () => ExitRequested?.Invoke());

        void Add(string text, Action onClick, bool bold = false)
        {
            var item = new WF.ToolStripMenuItem(text) { ForeColor = p.Text, Padding = new WF.Padding(8, 4, 8, 4) };
            if (bold) item.Font = new Font(_menu.Font, System.Drawing.FontStyle.Bold);
            item.Click += (_, _) => onClick();
            _menu.Items.Add(item);
        }
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
        if (_hIcon != IntPtr.Zero) DestroyIcon(_hIcon);
    }

    // ------------------------------------------------------------ theming

    private sealed record Palette(Color Surface, Color Hover, Color Line, Color Text, Color Muted)
    {
        public static Palette Current()
        {
            static Color C(string key)
            {
                WMColor c = ThemeManager.Color(key);
                return Color.FromArgb(c.A, c.R, c.G, c.B);
            }
            return new Palette(C("C.Surface"), C("C.Surface2"), C("C.Line"), C("C.Text"), C("C.Muted"));
        }
    }

    private sealed class FlatRenderer(Palette p) : WF.ToolStripRenderer
    {
        protected override void OnRenderToolStripBackground(WF.ToolStripRenderEventArgs e) =>
            e.Graphics.Clear(p.Surface);

        protected override void OnRenderToolStripBorder(WF.ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(p.Line);
            var r = e.AffectedBounds;
            e.Graphics.DrawRectangle(pen, 0, 0, r.Width - 1, r.Height - 1);
        }

        protected override void OnRenderMenuItemBackground(WF.ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            using var b = new SolidBrush(p.Hover);
            e.Graphics.FillRectangle(b, new Rectangle(4, 0, e.Item.Width - 8, e.Item.Height));
        }

        protected override void OnRenderSeparator(WF.ToolStripSeparatorRenderEventArgs e)
        {
            using var pen = new Pen(p.Line);
            int y = e.Item.Height / 2;
            e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
        }

        protected override void OnRenderItemText(WF.ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item is WF.ToolStripLabel ? p.Muted : p.Text;
            base.OnRenderItemText(e);
        }
    }
}
