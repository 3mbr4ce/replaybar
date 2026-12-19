using System.Drawing.Drawing2D;

namespace ReplayBar;

/// <summary>Vector icons drawn with GDI+, so the exe needs no image files.</summary>
public static class Icons
{
    public static readonly Color Fg = Color.FromArgb(235, 235, 240);
    public static readonly Color Red = Color.FromArgb(235, 52, 52);
    public static readonly Color Green = Color.FromArgb(70, 200, 110);
    public static readonly Color Amber = Color.FromArgb(240, 180, 40);

    static Pen P(Color c, float w) => new(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

    static RectangleF Square(RectangleF r, float frac)
    {
        float s = Math.Min(r.Width, r.Height) * frac;
        return new RectangleF(r.X + (r.Width - s) / 2, r.Y + (r.Height - s) / 2, s, s);
    }

    /// <summary>Replay save: circular "replay" arrow around a download arrow.</summary>
    public static void SaveReplay(Graphics g, RectangleF r, Color c)
    {
        var b = Square(r, 0.66f);
        float w = b.Width * 0.09f;
        using var pen = P(c, w);
        // replay ring, open at the top-left with an arrow head
        g.DrawArc(pen, b, -60, 300);
        double ang = -60 * Math.PI / 180;
        var tip = new PointF(b.X + b.Width / 2 + (float)Math.Cos(ang) * b.Width / 2,
                             b.Y + b.Height / 2 + (float)Math.Sin(ang) * b.Height / 2);
        float ah = b.Width * 0.22f;
        g.DrawLines(pen, new[] { new PointF(tip.X - ah, tip.Y - ah * 0.15f), tip, new PointF(tip.X - ah * 0.1f, tip.Y + ah) });
        // download arrow inside
        float cx = b.X + b.Width / 2, top = b.Y + b.Height * 0.27f, bot = b.Y + b.Height * 0.66f;
        g.DrawLine(pen, cx, top, cx, bot);
        float hw = b.Width * 0.16f;
        g.DrawLines(pen, new[] { new PointF(cx - hw, bot - hw), new PointF(cx, bot), new PointF(cx + hw, bot - hw) });
        g.DrawLine(pen, cx - b.Width * 0.2f, b.Y + b.Height * 0.78f, cx + b.Width * 0.2f, b.Y + b.Height * 0.78f);
    }

    /// <summary>Rewind: two left-pointing triangles.</summary>
    public static void Rewind(Graphics g, RectangleF r, Color c)
    {
        var b = Square(r, 0.56f);
        using var br = new SolidBrush(c);
        float h = b.Height * 0.8f, y0 = b.Y + (b.Height - h) / 2, half = b.Width / 2;
        g.FillPolygon(br, new[] { new PointF(b.X, y0 + h / 2), new PointF(b.X + half, y0), new PointF(b.X + half, y0 + h) });
        g.FillPolygon(br, new[] { new PointF(b.X + half, y0 + h / 2), new PointF(b.Right, y0), new PointF(b.Right, y0 + h) });
    }

    public static void RecordDot(Graphics g, RectangleF r, Color c, bool ring)
    {
        var b = Square(r, 0.56f);
        using var br = new SolidBrush(c);
        g.FillEllipse(br, b);
        if (ring)
        {
            using var pen = new Pen(Color.FromArgb(200, 255, 255, 255), b.Width * 0.08f);
            var o = b; o.Inflate(b.Width * 0.12f, b.Width * 0.12f);
            g.DrawEllipse(pen, o);
        }
    }

    public static void Pause(Graphics g, RectangleF r, Color c)
    {
        var b = Square(r, 0.5f);
        using var br = new SolidBrush(c);
        float bw = b.Width * 0.32f;
        g.FillRectangle(br, b.X + b.Width * 0.08f, b.Y, bw, b.Height);
        g.FillRectangle(br, b.Right - b.Width * 0.08f - bw, b.Y, bw, b.Height);
    }

    public static void Check(Graphics g, RectangleF r, Color c)
    {
        var b = Square(r, 0.6f);
        using var pen = P(c, b.Width * 0.14f);
        g.DrawLines(pen, new[]
        {
            new PointF(b.X + b.Width * 0.08f, b.Y + b.Height * 0.52f),
            new PointF(b.X + b.Width * 0.38f, b.Y + b.Height * 0.82f),
            new PointF(b.X + b.Width * 0.94f, b.Y + b.Height * 0.2f),
        });
    }

    public static void Speaker(Graphics g, RectangleF r, Color c, bool on)
    {
        var b = Square(r, 0.62f);
        using var br = new SolidBrush(c);
        float x = b.X, y = b.Y, w = b.Width, h = b.Height;
        g.FillPolygon(br, new[]
        {
            new PointF(x, y + h * 0.35f), new PointF(x + w * 0.22f, y + h * 0.35f),
            new PointF(x + w * 0.5f, y + h * 0.1f), new PointF(x + w * 0.5f, y + h * 0.9f),
            new PointF(x + w * 0.22f, y + h * 0.65f), new PointF(x, y + h * 0.65f),
        });
        using var pen = P(c, w * 0.08f);
        if (on)
        {
            g.DrawArc(pen, x + w * 0.38f, y + h * 0.3f, w * 0.3f, h * 0.4f, -50, 100);
            g.DrawArc(pen, x + w * 0.3f, y + h * 0.12f, w * 0.6f, h * 0.76f, -50, 100);
        }
        else
        {
            g.DrawLine(pen, x + w * 0.66f, y + h * 0.33f, x + w * 0.98f, y + h * 0.67f);
            g.DrawLine(pen, x + w * 0.98f, y + h * 0.33f, x + w * 0.66f, y + h * 0.67f);
        }
    }

    public static void Folder(Graphics g, RectangleF r, Color c)
    {
        var b = Square(r, 0.62f);
        float x = b.X, y = b.Y + b.Height * 0.12f, w = b.Width, h = b.Height * 0.76f;
        using var path = new GraphicsPath();
        path.AddLines(new[]
        {
            new PointF(x, y + h), new PointF(x, y), new PointF(x + w * 0.38f, y),
            new PointF(x + w * 0.48f, y + h * 0.16f), new PointF(x + w, y + h * 0.16f), new PointF(x + w, y + h),
        });
        path.CloseFigure();
        using var pen = P(c, w * 0.09f);
        g.DrawPath(pen, path);
        g.DrawLine(pen, x, y + h * 0.36f, x + w, y + h * 0.36f);
    }

    public static void Cog(Graphics g, RectangleF r, Color c)
    {
        var b = Square(r, 0.62f);
        float cx = b.X + b.Width / 2, cy = b.Y + b.Height / 2;
        float ro = b.Width / 2, ri = ro * 0.72f;
        const int teeth = 8;
        var pts = new List<PointF>();
        for (int i = 0; i < teeth; i++)
        {
            double a0 = (i - 0.25) * 2 * Math.PI / teeth;
            double step = 2 * Math.PI / teeth;
            // tooth top
            pts.Add(Pt(cx, cy, ro, a0 - step * 0.16));
            pts.Add(Pt(cx, cy, ro, a0 + step * 0.16));
            // valley
            pts.Add(Pt(cx, cy, ri, a0 + step * 0.3));
            pts.Add(Pt(cx, cy, ri, a0 + step * 0.7));
        }
        using var path = new GraphicsPath(FillMode.Alternate);
        path.AddPolygon(pts.ToArray());
        float hr = ro * 0.36f;
        path.AddEllipse(cx - hr, cy - hr, hr * 2, hr * 2);
        using var br = new SolidBrush(c);
        g.FillPath(br, path);
    }

    static PointF Pt(float cx, float cy, float rad, double a) =>
        new(cx + (float)Math.Cos(a) * rad, cy + (float)Math.Sin(a) * rad);
}
