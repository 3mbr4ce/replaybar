using System.Drawing.Drawing2D;

namespace ReplayBar;

/// <summary>MYSUITE line icons: stroke ~2 at 18px, round caps and joins, no fill
/// (the record dot is the one filled icon, as asked).</summary>
public static class Icons
{
    /// <summary>Icon box: an 18-unit square centered in r, scaled to fit.</summary>
    static (float x, float y, float u) Box(RectangleF r, float frac = 0.5f)
    {
        float s = Math.Min(r.Width, r.Height) * frac;
        return (r.X + (r.Width - s) / 2, r.Y + (r.Height - s) / 2, s / 18f);
    }

    static Pen P(Color c, float u, float w = 2.1f) =>
        new(c, w * u) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

    static PointF Pt(float x, float y, float u, float px, float py) => new(x + px * u, y + py * u);

    /// <summary>Save replay: download arrow into a tray, with a small clock-like replay ring.</summary>
    public static void SaveReplay(Graphics g, RectangleF r, Color c)
    {
        var (x, y, u) = Box(r);
        using var p = P(c, u);
        g.DrawLine(p, Pt(x, y, u, 9, 2), Pt(x, y, u, 9, 11.5f));
        g.DrawLines(p, new[] { Pt(x, y, u, 5, 8), Pt(x, y, u, 9, 12), Pt(x, y, u, 13, 8) });
        g.DrawLines(p, new[] { Pt(x, y, u, 2, 12), Pt(x, y, u, 2, 16), Pt(x, y, u, 16, 16), Pt(x, y, u, 16, 12) });
    }

    /// <summary>Restart: circular arrow going anticlockwise.</summary>
    public static void Restart(Graphics g, RectangleF r, Color c)
    {
        var (x, y, u) = Box(r);
        using var p = P(c, u);
        var ring = new RectangleF(x + 2.5f * u, y + 2.5f * u, 13 * u, 13 * u);
        // Arc drawn from the arrow head (top-left) clockwise around to the top: reads as an anticlockwise arrow.
        g.DrawArc(p, ring, 215, 290);
        // arrow head at the 215° end, pointing anticlockwise (down-left)
        double a = 215 * Math.PI / 180;
        var tip = new PointF(ring.X + ring.Width / 2 + (float)Math.Cos(a) * ring.Width / 2,
                             ring.Y + ring.Height / 2 + (float)Math.Sin(a) * ring.Height / 2);
        g.DrawLines(p, new[] { new PointF(tip.X - 0.2f * u, tip.Y - 4.6f * u), tip, new PointF(tip.X + 4.4f * u, tip.Y + 0.6f * u) });
    }

    public static void RecordDot(Graphics g, RectangleF r, Color c, bool ring)
    {
        var (x, y, u) = Box(r);
        using var b = new SolidBrush(c);
        g.FillEllipse(b, x + 3 * u, y + 3 * u, 12 * u, 12 * u);
        if (ring)
        {
            using var p = P(c, u, 1.6f);
            g.DrawEllipse(p, x + 0.5f * u, y + 0.5f * u, 17 * u, 17 * u);
        }
    }

    public static void Pause(Graphics g, RectangleF r, Color c)
    {
        var (x, y, u) = Box(r);
        using var p = P(c, u, 3f);
        g.DrawLine(p, Pt(x, y, u, 6, 3.5f), Pt(x, y, u, 6, 14.5f));
        g.DrawLine(p, Pt(x, y, u, 12, 3.5f), Pt(x, y, u, 12, 14.5f));
    }

    public static void Check(Graphics g, RectangleF r, Color c)
    {
        var (x, y, u) = Box(r);
        using var p = P(c, u, 2.4f);
        g.DrawLines(p, new[] { Pt(x, y, u, 3, 9.5f), Pt(x, y, u, 7.5f, 14), Pt(x, y, u, 15.5f, 4.5f) });
    }

    public static void Speaker(Graphics g, RectangleF r, Color c, bool on)
    {
        var (x, y, u) = Box(r);
        using var p = P(c, u);
        g.DrawPolygon(p, new[] { Pt(x, y, u, 2, 7), Pt(x, y, u, 5, 7), Pt(x, y, u, 9, 3.5f), Pt(x, y, u, 9, 14.5f), Pt(x, y, u, 5, 11), Pt(x, y, u, 2, 11) });
        if (on)
        {
            g.DrawArc(p, x + 8.5f * u, y + 6 * u, 5 * u, 6 * u, -60, 120);
            g.DrawArc(p, x + 8 * u, y + 2.5f * u, 9 * u, 13 * u, -60, 120);
        }
        else
        {
            g.DrawLine(p, Pt(x, y, u, 12, 6.5f), Pt(x, y, u, 17, 11.5f));
            g.DrawLine(p, Pt(x, y, u, 17, 6.5f), Pt(x, y, u, 12, 11.5f));
        }
    }

    public static void Folder(Graphics g, RectangleF r, Color c)
    {
        var (x, y, u) = Box(r);
        using var p = P(c, u);
        using var path = new GraphicsPath();
        path.AddLines(new[] { Pt(x, y, u, 2, 14.5f), Pt(x, y, u, 2, 3.5f), Pt(x, y, u, 7, 3.5f), Pt(x, y, u, 9, 5.5f), Pt(x, y, u, 16, 5.5f), Pt(x, y, u, 16, 14.5f) });
        path.CloseFigure();
        g.DrawPath(p, path);
    }

    /// <summary>Gallery: 2×2 grid of rounded tiles.</summary>
    public static void Gallery(Graphics g, RectangleF r, Color c)
    {
        var (x, y, u) = Box(r);
        using var p = P(c, u, 1.9f);
        foreach (var (px, py) in new[] { (2f, 2f), (10f, 2f), (2f, 10f), (10f, 10f) })
        {
            using var path = Theme.Round(new RectangleF(x + px * u, y + py * u, 6 * u, 6 * u), 1.6f * u);
            g.DrawPath(p, path);
        }
    }

    public static void Cog(Graphics g, RectangleF r, Color c)
    {
        var (x, y, u) = Box(r);
        float cx = x + 9 * u, cy = y + 9 * u, ro = 8 * u, ri = 6.1f * u;
        const int teeth = 8;
        var pts = new List<PointF>();
        double step = 2 * Math.PI / teeth;
        for (int i = 0; i < teeth; i++)
        {
            double a0 = i * step - Math.PI / 2;
            pts.Add(Polar(cx, cy, ri, a0 - step * 0.5));
            pts.Add(Polar(cx, cy, ri, a0 - step * 0.26));
            pts.Add(Polar(cx, cy, ro, a0 - step * 0.16));
            pts.Add(Polar(cx, cy, ro, a0 + step * 0.16));
            pts.Add(Polar(cx, cy, ri, a0 + step * 0.26));
        }
        using var p = P(c, u, 1.8f);
        g.DrawPolygon(p, pts.ToArray());
        g.DrawEllipse(p, cx - 2.6f * u, cy - 2.6f * u, 5.2f * u, 5.2f * u);
    }

    /// <summary>Minimize to tray: a bar with an arrow dropping into it.</summary>
    public static void ToTray(Graphics g, RectangleF r, Color c)
    {
        var (x, y, u) = Box(r);
        using var p = P(c, u);
        g.DrawLine(p, Pt(x, y, u, 3, 15.5f), Pt(x, y, u, 15, 15.5f));
        g.DrawLines(p, new[] { Pt(x, y, u, 5.5f, 7.5f), Pt(x, y, u, 9, 11), Pt(x, y, u, 12.5f, 7.5f) });
    }

    /// <summary>Pushpin. Pinned = upright; unpinned = tilted with a slash.</summary>
    public static void Pin(Graphics g, RectangleF r, Color c, bool pinned)
    {
        var (x, y, u) = Box(r);
        using var p = P(c, u, 1.9f);
        var state = g.Save();
        if (!pinned)
        {
            g.TranslateTransform(x + 9 * u, y + 9 * u);
            g.RotateTransform(40);
            g.TranslateTransform(-(x + 9 * u), -(y + 9 * u));
        }
        // head, body, plate, needle
        g.DrawLines(p, new[] { Pt(x, y, u, 6, 2), Pt(x, y, u, 12, 2) });
        g.DrawLines(p, new[] { Pt(x, y, u, 7, 2), Pt(x, y, u, 7, 8), Pt(x, y, u, 4, 11), Pt(x, y, u, 14, 11), Pt(x, y, u, 11, 8), Pt(x, y, u, 11, 2) });
        g.DrawLine(p, Pt(x, y, u, 9, 11), Pt(x, y, u, 9, 16.5f));
        g.Restore(state);
        if (!pinned) g.DrawLine(p, Pt(x, y, u, 2.5f, 2.5f), Pt(x, y, u, 15.5f, 15.5f));
    }

    public static void Close(Graphics g, RectangleF r, Color c)
    {
        var (x, y, u) = Box(r);
        using var p = P(c, u, 2.2f);
        g.DrawLine(p, Pt(x, y, u, 4, 4), Pt(x, y, u, 14, 14));
        g.DrawLine(p, Pt(x, y, u, 14, 4), Pt(x, y, u, 4, 14));
    }

    public static void Chevron(Graphics g, RectangleF r, Color c)
    {
        var (x, y, u) = Box(r, 1f);
        using var p = P(c, u, 2f);
        g.DrawLines(p, new[] { Pt(x, y, u, 4.5f, 7), Pt(x, y, u, 9, 11.5f), Pt(x, y, u, 13.5f, 7) });
    }

    public static void Refresh(Graphics g, RectangleF r, Color c)
    {
        var (x, y, u) = Box(r, 1f);
        using var p = P(c, u, 2f);
        var ring = new RectangleF(x + 3 * u, y + 3 * u, 12 * u, 12 * u);
        g.DrawArc(p, ring, -50, 290);
        double a = -50 * Math.PI / 180;
        var tip = new PointF(ring.X + ring.Width / 2 + (float)Math.Cos(a) * ring.Width / 2,
                             ring.Y + ring.Height / 2 + (float)Math.Sin(a) * ring.Height / 2);
        g.DrawLines(p, new[] { new PointF(tip.X - 4 * u, tip.Y - 0.5f * u), tip, new PointF(tip.X + 0.3f * u, tip.Y + 4 * u) });
    }

    public static void Play(Graphics g, RectangleF r, Color c)
    {
        var (x, y, u) = Box(r, 1f);
        using var b = new SolidBrush(c);
        g.FillPolygon(b, new[] { Pt(x, y, u, 5, 3), Pt(x, y, u, 15, 9), Pt(x, y, u, 5, 15) });
    }

    static PointF Polar(float cx, float cy, float rad, double a) =>
        new(cx + (float)Math.Cos(a) * rad, cy + (float)Math.Sin(a) * rad);
}
