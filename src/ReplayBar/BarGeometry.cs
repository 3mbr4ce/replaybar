namespace ReplayBar;

/// <summary>Bar item ids, presets and the shared layout math used by the real bar and the editor replica.</summary>
public static class BarGeometry
{
    public const string Big = "big", Small = "small";

    public static readonly string[] Default =
    {
        "save", Big, "timer", "restart", "record", Small, "confirm", Small, "audio", Big,
        "folder", Small, "gallery", Small, "settings", Small, "tray", "pin", Small, "close",
    };

    /// <summary>v1.2 default (before the pin button), upgraded to the new default on load.</summary>
    static readonly string[] OldDefault =
    {
        "save", Big, "timer", "restart", "record", Small, "confirm", Small, "audio", Big,
        "folder", Small, "gallery", Small, "settings", Small, "tray", Small, "close",
    };

    public static readonly string[] Minimal = { "save", Big, "timer", "record", Small, "confirm", Big, "settings" };

    /// <summary>Every non-separator item, in default order.</summary>
    public static readonly string[] AllItems = Default.Where(i => !IsSep(i)).ToArray();

    public static bool IsSep(string id) => id is Big or Small;
    public static bool IsButton(string id) => !IsSep(id) && id != "timer";

    public static string Name(string id) => id switch
    {
        "save" => "Save replay",
        "timer" => "Timer",
        "restart" => "Restart recording",
        "record" => "Record / pause",
        "confirm" => "Stop and save",
        "audio" => "System audio",
        "folder" => "Output folder",
        "gallery" => "Gallery",
        "settings" => "Settings",
        "tray" => "Minimize to tray",
        "pin" => "Keep bar on top",
        "close" => "Exit",
        Big => "Big separator",
        Small => "Small separator",
        _ => id,
    };

    public static List<string> Clean(IEnumerable<string> items)
    {
        var list = new List<string>();
        var seen = new HashSet<string>();
        foreach (var raw in items ?? Enumerable.Empty<string>())
        {
            var id = (raw ?? "").Trim().ToLowerInvariant();
            if (IsSep(id)) list.Add(id);
            else if (AllItems.Contains(id) && seen.Add(id)) list.Add(id);
        }
        if (!list.Any(i => !IsSep(i)) || list.SequenceEqual(OldDefault)) list = Default.ToList();
        return list;
    }

    /// <summary>Positions of each item and the bar size. Horizontal: 52 px tall. Vertical: 52 px wide (92 with the timer).</summary>
    public static (List<Rectangle> rects, Size size) Layout(IList<string> items, bool vertical, float s)
    {
        int P(float v) => (int)Math.Round(v * s);
        int pad = P(8), btn = P(36), gap = P(2);
        int cross = vertical && items.Contains("timer") ? P(92) : P(52);
        var rects = new List<Rectangle>();
        int pos = pad;
        string last = null;
        foreach (var id in items)
        {
            int len = id switch
            {
                "timer" => vertical ? P(46) : P(84),
                Big => P(16),
                Small => P(9),
                _ => btn,
            };
            int across = IsButton(id) ? btn : cross - 2 * pad;
            rects.Add(vertical
                ? new Rectangle((cross - across) / 2, pos, across, len)
                : new Rectangle(pos, (cross - across) / 2, len, across));
            pos += len + (IsButton(id) ? gap : 0);
            last = id;
        }
        int total = pos + pad - (last != null && IsButton(last) ? gap : 0);
        return (rects, vertical ? new Size(cross, total) : new Size(total, cross));
    }

    // ------------------------------------------------------------------ shared painting

    public static Action<Graphics, RectangleF, Color> Icon(string id) => id switch
    {
        "save" => Icons.SaveReplay,
        "restart" => Icons.Restart,
        "record" => (g, r, c) => Icons.RecordDot(g, r, Theme.Danger, false),
        "confirm" => (g, r, c) => Icons.Check(g, r, Theme.Success),
        "audio" => (g, r, c) => Icons.Speaker(g, r, c, true),
        "folder" => Icons.Folder,
        "gallery" => Icons.Gallery,
        "settings" => Icons.Cog,
        "tray" => Icons.ToTray,
        "pin" => (g, r, c) => Icons.Pin(g, r, c, true),
        "close" => Icons.Close,
        _ => null,
    };

    public static void PaintSeparator(Graphics g, RectangleF r, bool big, float s)
    {
        bool horizontalLine = r.Width > r.Height; // vertical bar → separators are horizontal lines
        if (big)
        {
            float t = 2 * s;
            float len = (horizontalLine ? r.Width : r.Height) * 0.72f;
            var rr = horizontalLine
                ? new RectangleF(r.X + (r.Width - len) / 2, r.Y + (r.Height - t) / 2, len, t)
                : new RectangleF(r.X + (r.Width - t) / 2, r.Y + (r.Height - len) / 2, t, len);
            Theme.FillRound(g, Theme.BorderHi, rr, t / 2);
        }
        else
        {
            using var pen = new Pen(Theme.Border, Math.Max(1f, s));
            if (horizontalLine) g.DrawLine(pen, r.X + r.Width * 0.3f, r.Y + r.Height / 2f, r.X + r.Width * 0.7f, r.Y + r.Height / 2f);
            else g.DrawLine(pen, r.X + r.Width / 2f, r.Y + r.Height * 0.3f, r.X + r.Width / 2f, r.Y + r.Height * 0.7f);
        }
    }

    public static void PaintTimer(Graphics g, RectangleF r, string time, Color timeColor, string status, Color dot, float s)
    {
        using var f1 = Theme.Font(17 * s, FontStyle.Bold);
        using var f2 = Theme.Font(11 * s, FontStyle.Bold);
        using var b1 = new SolidBrush(timeColor);
        using var b2 = new SolidBrush(Theme.Muted);
        var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(time, f1, b1, new RectangleF(r.X, r.Y, r.Width, r.Height * 0.6f), center);
        float d = 6 * s;
        var sz = g.MeasureString(status, f2);
        float total = d + 5 * s + sz.Width;
        float x = r.X + (r.Width - total) / 2, y = r.Y + r.Height * 0.56f;
        using (var db = new SolidBrush(dot)) g.FillEllipse(db, x, y + (sz.Height - d) / 2, d, d);
        g.DrawString(status, f2, b2, x + d + 5 * s, y);
    }

    public static void PaintBarBackground(Graphics g, RectangleF r, float s)
    {
        Theme.FillRound(g, Theme.Surface, r, 8 * s);
        Theme.DrawRound(g, Theme.Border, r, 8 * s);
    }
}
