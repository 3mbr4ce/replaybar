using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace MyRec;

/// <summary>MYSUITE style tokens (dark only).</summary>
public static class Theme
{
    public static readonly Color Bg = Hex(0x121214);
    public static readonly Color Surface = Hex(0x1A1A1E);
    public static readonly Color Surface2 = Hex(0x222227);
    public static readonly Color Hover = Hex(0x2A2A30);
    public static readonly Color Border = Hex(0x2B2D31);
    public static readonly Color BorderHi = Hex(0x3A3C42);
    public static readonly Color Text = Hex(0xF2F3F5);
    public static readonly Color Muted = Hex(0x949BA4);
    public static readonly Color Accent = Hex(0x5865F2);
    public static readonly Color AccentHi = Hex(0x4752C4);
    public static readonly Color AccentBg = Color.FromArgb(51, 88, 101, 242);
    public static readonly Color Dot = Hex(0x8BE5F3);
    public static readonly Color Success = Hex(0x23A559);
    public static readonly Color Warning = Hex(0xFEE75C);
    public static readonly Color Danger = Hex(0xDA373C);

    public const string Version = "1.3.0";
    public const string AppName = "MYREC";

    static Color Hex(int rgb) => Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);

    public static Color Blend(Color c, Color over, float t) => Color.FromArgb(
        (int)(c.R + (over.R - c.R) * t), (int)(c.G + (over.G - c.G) * t), (int)(c.B + (over.B - c.B) * t));

    /// <summary>Disabled look: 50% toward the background.</summary>
    public static Color Disabled(Color c) => Blend(c, Bg, 0.5f);

    public static Font Font(float px, FontStyle style = FontStyle.Regular) =>
        new("Segoe UI", px, style, GraphicsUnit.Pixel);

    public static void Hq(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
    }

    public static GraphicsPath Round(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        rad = Math.Max(0.5f, Math.Min(rad, Math.Min(r.Width, r.Height) / 2));
        float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static void FillRound(Graphics g, Color c, RectangleF r, float rad)
    {
        using var p = Round(r, rad);
        using var b = new SolidBrush(c);
        g.FillPath(b, p);
    }

    public static void DrawRound(Graphics g, Color c, RectangleF r, float rad, float w = 1)
    {
        using var p = Round(r, rad);
        using var pen = new Pen(c, w);
        g.DrawPath(pen, p);
    }

    /// <summary>Text with letter spacing (GDI+ has none built in).</summary>
    public static void DrawSpaced(Graphics g, string s, Font f, Color c, float x, float y, float spacing)
    {
        using var b = new SolidBrush(c);
        var fmt = StringFormat.GenericTypographic;
        foreach (char ch in s)
        {
            var str = ch.ToString();
            g.DrawString(str, f, b, x, y, fmt);
            x += g.MeasureString(str, f, 1000, fmt).Width + spacing + (ch == ' ' ? f.Size * 0.28f : 0);
        }
    }

    public static float MeasureSpaced(Graphics g, string s, Font f, float spacing)
    {
        var fmt = StringFormat.GenericTypographic;
        float w = 0;
        foreach (char ch in s) w += g.MeasureString(ch.ToString(), f, 1000, fmt).Width + spacing + (ch == ' ' ? f.Size * 0.28f : 0);
        return w;
    }

    /// <summary>App logo: rounded square, "MR" mark, brand dot top-right.</summary>
    public static void DrawLogo(Graphics g, RectangleF r)
    {
        FillRound(g, Bg, r, r.Width * 0.22f);
        DrawRound(g, Border, r, r.Width * 0.22f);
        using var f = new Font("Segoe UI", r.Height * 0.36f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var b = new SolidBrush(Text);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString("MR", f, b, new RectangleF(r.X, r.Y + r.Height * 0.05f, r.Width, r.Height), sf);
        float d = r.Width * 0.14f;
        using var db = new SolidBrush(Dot);
        g.FillEllipse(db, r.X + r.Width * 0.8f - d / 2, r.Y + r.Height * 0.2f - d / 2, d, d);
    }

    /// <summary>Footer tag: MYSUITE · MYREC v1.4.0 (app name in dot color).</summary>
    public static void DrawFooter(Graphics g, Rectangle area, float scale)
    {
        using var f = new Font("Segoe UI Semibold", 11 * scale, FontStyle.Regular, GraphicsUnit.Pixel);
        float sp = 11 * scale * 0.06f;
        string a = "MYSUITE · ", app = AppName, v = $" v{Version}";
        float w = MeasureSpaced(g, a, f, sp) + MeasureSpaced(g, app, f, sp) + MeasureSpaced(g, v, f, sp);
        float x = area.X + (area.Width - w) / 2, y = area.Y + (area.Height - f.Height) / 2f;
        DrawSpaced(g, a, f, Muted, x, y, sp); x += MeasureSpaced(g, a, f, sp);
        DrawSpaced(g, app, f, Dot, x, y, sp); x += MeasureSpaced(g, app, f, sp);
        DrawSpaced(g, v, f, Muted, x, y, sp);
    }

    // ------------------------------------------------------------------ window chrome

    public static void DarkTitleBar(IntPtr hwnd)
    {
        try
        {
            int on = 1;
            DwmSetWindowAttribute(hwnd, 20, ref on, 4);             // DWMWA_USE_IMMERSIVE_DARK_MODE
            int caption = ColorRef(Surface), border = ColorRef(Border), text = ColorRef(Text);
            DwmSetWindowAttribute(hwnd, 35, ref caption, 4);        // DWMWA_CAPTION_COLOR (Win11)
            DwmSetWindowAttribute(hwnd, 34, ref border, 4);         // DWMWA_BORDER_COLOR
            DwmSetWindowAttribute(hwnd, 36, ref text, 4);           // DWMWA_TEXT_COLOR
        }
        catch { }
    }

    /// <summary>Dark scrollbars for scrollable panels.</summary>
    public static void DarkScrollbars(Control c)
    {
        try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { }
    }

    static int ColorRef(Color c) => c.R | (c.G << 8) | (c.B << 16);

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string id);
}

/// <summary>Dark context menus (bar, tray, gallery).</summary>
public sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
{
    public DarkMenuRenderer() : base(new DarkColors()) { RoundedEdges = false; }

    public static ContextMenuStrip Menu()
    {
        var m = new ContextMenuStrip
        {
            Renderer = new DarkMenuRenderer(),
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            Font = Theme.Font(14),
            ShowImageMargin = false,
            Padding = new Padding(4),
        };
        return m;
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = !e.Item.Enabled ? Theme.Muted : e.Item.Tag as string == "danger" ? Theme.Danger : Theme.Text;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected || !e.Item.Enabled) return;
        var g = e.Graphics;
        Theme.Hq(g);
        Theme.FillRound(g, Theme.Hover, new RectangleF(2, 0, e.Item.Width - 4, e.Item.Height), 6);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using var pen = new Pen(Theme.Border);
        int y = e.Item.Height / 2;
        e.Graphics.DrawLine(pen, 6, y, e.Item.Width - 6, y);
    }

    sealed class DarkColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Theme.Surface;
        public override Color MenuBorder => Theme.Border;
        public override Color MenuItemBorder => Color.Transparent;
        public override Color MenuItemSelected => Theme.Hover;
        public override Color ImageMarginGradientBegin => Theme.Surface;
        public override Color ImageMarginGradientMiddle => Theme.Surface;
        public override Color ImageMarginGradientEnd => Theme.Surface;
        public override Color SeparatorDark => Theme.Border;
        public override Color SeparatorLight => Theme.Border;
    }
}
