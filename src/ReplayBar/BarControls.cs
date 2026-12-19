using System.Runtime.InteropServices;

namespace ReplayBar;

/// <summary>Square icon button on the bar (MYSUITE "icon" button).</summary>
public class BarButton : MsControl
{
    public Action<Graphics, RectangleF, Color> DrawIcon;
    public Color? IconColor;
    public bool Highlight;
    public bool DangerHover;

    public BarButton() { Cursor = Cursors.Hand; }

    protected override void PaintControl(Graphics g)
    {
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        float rad = 8 * S;
        if (Enabled && DangerHover && Hot)
        {
            Theme.FillRound(g, Down ? Theme.Blend(Theme.Danger, Color.Black, 0.15f) : Theme.Danger, r, rad);
            DrawIcon?.Invoke(g, r, Color.White);
            return;
        }
        if (Enabled && (Hot || Down))
        {
            Theme.FillRound(g, Down ? Theme.Hover : Theme.Surface2, r, rad);
            Theme.DrawRound(g, Theme.BorderHi, r, rad);
        }
        else if (Highlight)
        {
            Theme.FillRound(g, Theme.AccentBg, r, rad);
        }
        var col = Enabled ? IconColor ?? Theme.Text : Theme.Disabled(Theme.Muted); // disabled = plain grey
        DrawIcon?.Invoke(g, r, col);
    }
}

/// <summary>Vertical separator. Big = tall, brighter 2px bar; small = short 1px line.</summary>
public class BarSeparator : MsControl
{
    public bool Big;

    protected override void PaintControl(Graphics g)
    {
        if (Big)
        {
            float w = 2 * S, h = Height * 0.72f;
            Theme.FillRound(g, Theme.BorderHi, new RectangleF((Width - w) / 2, (Height - h) / 2, w, h), w / 2);
        }
        else
        {
            using var pen = new Pen(Theme.Border, Math.Max(1f, S));
            g.DrawLine(pen, Width / 2f, Height * 0.3f, Width / 2f, Height * 0.7f);
        }
    }
}

/// <summary>The "timeline timer": time on top, status dot + label below.</summary>
public class TimerDisplay : MsControl
{
    string _time = "00:00", _status = "";
    Color _timeColor = Theme.Text, _dot = Theme.Dot;

    public void Set(string time, Color timeColor, string status, Color dot)
    {
        if (time == _time && timeColor == _timeColor && status == _status && dot == _dot) return;
        _time = time; _timeColor = timeColor; _status = status; _dot = dot;
        Invalidate();
    }

    protected override void PaintControl(Graphics g)
    {
        using var f1 = Theme.Font(17 * S, FontStyle.Bold);
        using var f2 = Theme.Font(11 * S, FontStyle.Bold);
        using var b1 = new SolidBrush(_timeColor);
        using var b2 = new SolidBrush(Theme.Muted);
        var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(_time, f1, b1, new RectangleF(0, 0, Width, Height * 0.6f), center);

        float d = 6 * S;
        var sz = g.MeasureString(_status, f2);
        float total = d + 5 * S + sz.Width;
        float x = (Width - total) / 2, y = Height * 0.58f;
        using (var db = new SolidBrush(_dot)) g.FillEllipse(db, x, y + (sz.Height - d) / 2, d, d);
        g.DrawString(_status, f2, b2, x + d + 5 * S, y);
    }
}

/// <summary>MYSUITE toast shown under the bar: border bg, 4px left bar (accent, or danger for errors).</summary>
public sealed class ToastForm : Form
{
    readonly System.Windows.Forms.Timer _hide = new();
    string _title = "", _text = "";
    bool _error;

    public ToastForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Theme.Border;
        AutoScaleMode = AutoScaleMode.None;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        _hide.Tick += (_, _) => { _hide.Stop(); Hide(); };
        Click += (_, _) => Hide();
    }

    float S => DeviceDpi / 96f;

    public void ShowUnder(Form anchor, string title, string text, bool error = false, int ms = 2600)
    {
        _title = title; _text = text; _error = error;
        float s = S;
        using (var g = CreateGraphics())
        using (var f1 = Theme.Font(14 * s, FontStyle.Bold))
        using (var f2 = Theme.Font(12 * s))
        {
            int w = (int)Math.Max(g.MeasureString(title, f1).Width, g.MeasureString(text, f2).Width) + (int)(36 * s);
            w = Math.Min(w, (int)(520 * s));
            int h = (int)((string.IsNullOrEmpty(text) ? 38 : 56) * s);
            var wa = Screen.FromControl(anchor).WorkingArea;
            int x = anchor.Left + (anchor.Width - w) / 2;
            int y = anchor.Bottom + (int)(8 * s);
            if (y + h > wa.Bottom) y = anchor.Top - h - (int)(8 * s);
            x = Math.Clamp(x, wa.Left, wa.Right - w);
            Bounds = new Rectangle(x, y, w, h);
        }
        using (var path = Theme.Round(new RectangleF(0, 0, Width, Height), 8 * s)) Region = new Region(path);
        if (!Visible) Show();
        SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x40);
        Invalidate();
        _hide.Stop();
        _hide.Interval = ms;
        _hide.Start();
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); NativeMethods.ExcludeFromCapture(Handle); }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x8 | 0x80 | 0x08000000; // topmost, toolwindow, noactivate
            return cp;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Hq(g);
        g.Clear(Theme.Border);
        float s = S;
        using (var bar = new SolidBrush(_error ? Theme.Danger : Theme.Accent)) g.FillRectangle(bar, 0, 0, 4 * s, Height);
        using var f1 = Theme.Font(14 * s, FontStyle.Bold);
        using var f2 = Theme.Font(12 * s);
        using var b1 = new SolidBrush(Theme.Text);
        using var b2 = new SolidBrush(Theme.Muted);
        var fmt = new StringFormat { Trimming = StringTrimming.EllipsisPath, FormatFlags = StringFormatFlags.NoWrap };
        if (string.IsNullOrEmpty(_text))
        {
            g.DrawString(_title, f1, b1, new RectangleF(16 * s, (Height - f1.Height) / 2f, Width - 24 * s, f1.Height + 4), fmt);
        }
        else
        {
            g.DrawString(_title, f1, b1, new RectangleF(16 * s, 9 * s, Width - 24 * s, 20 * s), fmt);
            g.DrawString(_text, f2, b2, new RectangleF(16 * s, 30 * s, Width - 24 * s, 18 * s), fmt);
        }
    }

    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
}
