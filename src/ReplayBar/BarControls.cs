using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace ReplayBar;

public class BarButton : Control
{
    bool _hover, _down;
    public Action<Graphics, RectangleF, Color> DrawIcon;
    public Color? IconColor;
    public bool Highlight;

    public BarButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var rect = new RectangleF(1, 1, Width - 2, Height - 2);
        int alpha = !Enabled ? 0 : _down ? 70 : _hover ? 40 : Highlight ? 28 : 0;
        if (alpha > 0)
        {
            using var path = Rounded(rect, Height * 0.22f);
            using var br = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255));
            g.FillPath(br, path);
        }
        var col = Enabled ? (IconColor ?? Icons.Fg) : Color.FromArgb(90, 90, 98);
        DrawIcon?.Invoke(g, rect, col);
    }

    public static GraphicsPath Rounded(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

/// <summary>Vertical separator. Big = full-height bright bar, small = short dim line.</summary>
public class BarSeparator : Control
{
    public bool Big;

    public BarSeparator()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (Big)
        {
            float w = Math.Max(3f, Width * 0.4f);
            using var br = new SolidBrush(Color.FromArgb(200, 210, 210, 220));
            using var path = BarButton.Rounded(new RectangleF((Width - w) / 2, Height * 0.06f, w, Height * 0.88f), w / 2);
            g.FillPath(br, path);
        }
        else
        {
            using var pen = new Pen(Color.FromArgb(110, 200, 200, 210), Math.Max(1f, Width * 0.15f));
            g.DrawLine(pen, Width / 2f, Height * 0.25f, Width / 2f, Height * 0.75f);
        }
    }
}

/// <summary>The "timeline timer": recording time, or a short status message.</summary>
public class TimerDisplay : Control
{
    string _text = "00:00";
    Color _color = Icons.Fg;
    string _sub = "";

    public TimerDisplay()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    public void Set(string text, Color color, string sub = "")
    {
        if (text == _text && color == _color && sub == _sub) return;
        _text = text; _color = color; _sub = sub;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        float big = Height * 0.36f, small = Height * 0.19f;
        using var f1 = new Font("Segoe UI Semibold", big, FontStyle.Regular, GraphicsUnit.Pixel);
        using var f2 = new Font("Segoe UI", small, FontStyle.Regular, GraphicsUnit.Pixel);
        using var b1 = new SolidBrush(_color);
        using var b2 = new SolidBrush(Color.FromArgb(150, 200, 200, 210));
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        if (string.IsNullOrEmpty(_sub))
        {
            g.DrawString(_text, f1, b1, new RectangleF(0, 0, Width, Height), sf);
        }
        else
        {
            g.DrawString(_text, f1, b1, new RectangleF(0, 0, Width, Height * 0.64f), sf);
            g.DrawString(_sub, f2, b2, new RectangleF(0, Height * 0.56f, Width, Height * 0.4f), sf);
        }
    }
}
