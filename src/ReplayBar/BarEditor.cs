using System.Drawing.Drawing2D;

namespace ReplayBar;

/// <summary>
/// Live replica of the bar for Settings. Click an item to take it off the bar (or put it back),
/// drag to reorder, drag separators in from the palette as often as you like.
/// </summary>
public sealed class BarEditor : MsControl
{
    List<string> _items;
    bool _vertical;
    public event Action Changed;

    // hit-test info, rebuilt on every paint/layout
    Rectangle _barRect;
    List<Rectangle> _itemRects = new();
    Rectangle _paletteRect;
    readonly List<(string id, Rectangle rect, bool source)> _palette = new();

    // drag state
    Point _downAt;
    int _downBarIndex = -1;
    string _downPaletteId;
    bool _downIsSource, _dragging;
    Point _mouse;
    int _hoverBar = -1, _hoverPalette = -1;
    readonly ToolTip _tip = new() { ShowAlways = true, InitialDelay = 300 };
    string _tipText;

    public BarEditor(IEnumerable<string> items, bool vertical)
    {
        _items = items.ToList();
        _vertical = vertical;
        Cursor = Cursors.Hand;
    }

    public List<string> Items => _items.ToList();

    public bool Vertical
    {
        get => _vertical;
        set { _vertical = value; Invalidate(); }
    }

    public void SetItems(IEnumerable<string> items)
    {
        _items = items.ToList();
        Invalidate();
        Changed?.Invoke();
    }

    // ------------------------------------------------------------------ layout

    int P(float v) => (int)Math.Round(v * S);

    /// <summary>Hidden buttons first (default order), then the two separator sources.</summary>
    List<(string id, bool source)> PaletteEntries()
    {
        var list = BarGeometry.AllItems.Where(i => !_items.Contains(i)).Select(i => (i, false)).ToList();
        list.Add((BarGeometry.Big, true));
        list.Add((BarGeometry.Small, true));
        return list;
    }

    static int TileWidth(string id, bool source, float s) =>
        (int)Math.Round((source ? 136 : id == "timer" ? 84 : 36) * s);

    /// <summary>Height of the palette for a given width (for the settings layout).</summary>
    public int PaletteHeight(int width)
    {
        int x = 0, rows = 1, gap = P(8), tile = P(36);
        foreach (var (id, src) in PaletteEntries())
        {
            int w = TileWidth(id, src, S);
            if (x > 0 && x + w > width) { rows++; x = 0; }
            x += w + gap;
        }
        return P(24) + rows * tile + (rows - 1) * gap;
    }

    void ComputeLayout()
    {
        int palH = PaletteHeight(Width);
        _paletteRect = new Rectangle(0, Height - palH, Width, palH);
        var (rects, size) = BarGeometry.Layout(_items, _vertical, S);
        int areaH = _paletteRect.Top - P(12);
        _barRect = new Rectangle((Width - size.Width) / 2, Math.Max(0, (areaH - size.Height) / 2), size.Width, size.Height);
        _itemRects = rects.Select(r => new Rectangle(r.X + _barRect.X, r.Y + _barRect.Y, r.Width, r.Height)).ToList();

        _palette.Clear();
        int x = 0, y = _paletteRect.Top + P(24), gap = P(8), tile = P(36);
        foreach (var (id, src) in PaletteEntries())
        {
            int w = TileWidth(id, src, S);
            if (x > 0 && x + w > Width) { x = 0; y += tile + gap; }
            _palette.Add((id, new Rectangle(x, y, w, tile), src));
            x += w + gap;
        }
    }

    /// <summary>Bar height the editor needs (for the settings layout).</summary>
    public Size BarSize => BarGeometry.Layout(_items, _vertical, S).size;

    // ------------------------------------------------------------------ input

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        ComputeLayout();
        _downAt = e.Location;
        _dragging = false;
        _downBarIndex = _itemRects.FindIndex(r => r.Contains(e.Location));
        _downPaletteId = null;
        if (_downBarIndex < 0)
        {
            var hit = _palette.FindIndex(p => p.rect.Contains(e.Location));
            if (hit >= 0) { _downPaletteId = _palette[hit].id; _downIsSource = _palette[hit].source; }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _mouse = e.Location;
        if (Down && !_dragging && (_downBarIndex >= 0 || _downPaletteId != null) &&
            (Math.Abs(e.X - _downAt.X) > P(4) || Math.Abs(e.Y - _downAt.Y) > P(4)))
            _dragging = true;
        if (!_dragging)
        {
            ComputeLayout();
            int hb = _itemRects.FindIndex(r => r.Contains(e.Location));
            int hp = _palette.FindIndex(p => p.rect.Contains(e.Location));
            if (hb != _hoverBar || hp != _hoverPalette)
            {
                _hoverBar = hb; _hoverPalette = hp;
                string tip = hb >= 0 ? $"{BarGeometry.Name(_items[hb])}: click to remove, drag to move"
                           : hp >= 0 ? (_palette[hp].source ? $"{BarGeometry.Name(_palette[hp].id)}: click or drag onto the bar to add" : $"{BarGeometry.Name(_palette[hp].id)}: click or drag onto the bar to add")
                           : null;
                if (tip != _tipText) { _tipText = tip; _tip.SetToolTip(this, tip); }
            }
        }
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hoverBar = _hoverPalette = -1;
        base.OnMouseLeave(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        bool wasDown = Down;
        base.OnMouseUp(e);
        if (!wasDown || e.Button != MouseButtons.Left) return;
        ComputeLayout();

        if (!_dragging)
        {
            // click: toggle on/off the bar
            if (_downBarIndex >= 0 && _itemRects[_downBarIndex].Contains(e.Location)) RemoveAt(_downBarIndex);
            else if (_downPaletteId != null) Commit(_items.Append(_downPaletteId));
        }
        else
        {
            bool overBar = DropZone().Contains(e.Location);
            if (_downBarIndex >= 0)
            {
                if (overBar)
                {
                    var rest = _items.ToList();
                    string id = rest[_downBarIndex];
                    rest.RemoveAt(_downBarIndex);
                    rest.Insert(InsertIndex(e.Location, _downBarIndex), id);
                    Commit(rest);
                }
                else RemoveAt(_downBarIndex);
            }
            else if (_downPaletteId != null && overBar)
            {
                var list = _items.ToList();
                list.Insert(InsertIndex(e.Location, -1), _downPaletteId);
                Commit(list);
            }
        }
        _dragging = false;
        _downBarIndex = -1;
        _downPaletteId = null;
        Invalidate();
    }

    void RemoveAt(int i)
    {
        var list = _items.ToList();
        list.RemoveAt(i);
        if (!list.Any(x => !BarGeometry.IsSep(x))) { System.Media.SystemSounds.Beep.Play(); return; } // keep at least one item
        Commit(list);
    }

    void Commit(IEnumerable<string> list)
    {
        _items = list.ToList();
        Invalidate();
        Changed?.Invoke();
    }

    /// <summary>Area that counts as "on the bar" when dropping: the bar plus a margin.</summary>
    Rectangle DropZone()
    {
        var z = _barRect;
        z.Inflate(P(40), P(30));
        if (_vertical) z.Inflate(P(30), 0);
        z.Intersect(new Rectangle(0, 0, Width, _paletteRect.Top));
        return z;
    }

    /// <summary>Insert position along the bar for point p, ignoring the item being dragged.</summary>
    int InsertIndex(Point p, int skip)
    {
        int idx = 0;
        for (int i = 0; i < _itemRects.Count; i++)
        {
            if (i == skip) continue;
            var r = _itemRects[i];
            float center = _vertical ? r.Top + r.Height / 2f : r.Left + r.Width / 2f;
            float v = _vertical ? p.Y : p.X;
            if (v > center) idx++;
        }
        return idx;
    }

    // ------------------------------------------------------------------ painting

    protected override void PaintControl(Graphics g)
    {
        g.Clear(Parent?.BackColor ?? Theme.Surface);
        ComputeLayout();
        float s = S;

        // drop-zone hint while dragging
        bool overBar = _dragging && DropZone().Contains(_mouse);
        if (_dragging)
        {
            var z = DropZone();
            using var pen = new Pen(overBar ? Theme.Accent : Theme.BorderHi, 1.5f * s) { DashStyle = DashStyle.Dash };
            using var path = Theme.Round(new RectangleF(z.X + 1, z.Y + 1, z.Width - 2, z.Height - 2), 10 * s);
            g.DrawPath(pen, path);
        }

        // the bar
        BarGeometry.PaintBarBackground(g, new RectangleF(_barRect.X + 0.5f, _barRect.Y + 0.5f, _barRect.Width - 1, _barRect.Height - 1), s);
        for (int i = 0; i < _items.Count; i++)
        {
            bool beingDragged = _dragging && i == _downBarIndex;
            PaintItem(g, _items[i], _itemRects[i], hover: !_dragging && i == _hoverBar, ghost: beingDragged, removeHint: !_dragging && i == _hoverBar);
        }

        // insertion marker
        if (overBar)
        {
            int idx = InsertIndex(_mouse, _downBarIndex);
            var others = _itemRects.Where((r, i) => i != _downBarIndex).ToList();
            float pos;
            if (others.Count == 0) pos = _vertical ? _barRect.Top + P(8) : _barRect.Left + P(8);
            else if (idx >= others.Count) pos = _vertical ? others[^1].Bottom + P(1) : others[^1].Right + P(1);
            else pos = _vertical ? others[idx].Top - P(1) : others[idx].Left - P(1);
            using var b = new SolidBrush(Theme.Accent);
            if (_vertical) g.FillRectangle(b, _barRect.Left + P(4), pos - P(1.5f), _barRect.Width - P(8), P(3));
            else g.FillRectangle(b, pos - P(1.5f), _barRect.Top + P(4), P(3), _barRect.Height - P(8));
        }

        // palette
        using (var f = Theme.Font(12 * s, FontStyle.Bold))
            Theme.DrawSpaced(g, "NOT ON THE BAR", f, Theme.Muted, 0, _paletteRect.Top + P(2), 12 * s * 0.08f);
        for (int i = 0; i < _palette.Count; i++)
        {
            var (id, r, src) = _palette[i];
            bool hot = !_dragging && i == _hoverPalette;
            var rf = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1);
            Theme.FillRound(g, hot ? Theme.Hover : Theme.Surface2, rf, 8 * s);
            using (var pen = new Pen(hot ? Theme.BorderHi : Theme.Border) { DashStyle = src ? DashStyle.Solid : DashStyle.Dash })
            using (var path = Theme.Round(rf, 8 * s)) g.DrawPath(pen, path);
            if (src)
            {
                BarGeometry.PaintSeparator(g, new RectangleF(r.X + P(6), r.Y + P(4), P(16), r.Height - P(8)), id == BarGeometry.Big, s);
                using var tf = Theme.Font(12.5f * s, FontStyle.Bold);
                using var tb = new SolidBrush(Theme.Text);
                g.DrawString("+ " + BarGeometry.Name(id), tf, tb, new RectangleF(r.X + P(24), r.Y, r.Width - P(26), r.Height),
                    new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter });
            }
            else PaintItem(g, id, r, hover: false, ghost: false, removeHint: false, inPalette: true);
        }
        if (_palette.Count(p => !p.source) == 0)
        {
            using var f = Theme.Font(12 * s);
            using var b = new SolidBrush(Theme.Muted);
            var last = _palette[^1].rect;
            if (last.Right + P(180) < Width)
                g.DrawString("All buttons are on the bar", f, b, last.Right + P(12), last.Top + P(10));
        }

        // dragged item follows the cursor
        if (_dragging)
        {
            string id = _downBarIndex >= 0 ? _items[_downBarIndex] : _downPaletteId;
            var size = BarGeometry.IsSep(id) ? (_vertical ? new Size(P(36), P(16)) : new Size(P(16), P(36)))
                     : id == "timer" ? new Size(P(84), P(36)) : new Size(P(36), P(36));
            var r = new Rectangle(_mouse.X - size.Width / 2, _mouse.Y - size.Height / 2, size.Width, size.Height);
            var state = g.Save();
            Theme.FillRound(g, Color.FromArgb(230, Theme.Surface2), new RectangleF(r.X - P(4), r.Y - P(4), r.Width + P(8), r.Height + P(8)), 8 * s);
            Theme.DrawRound(g, Theme.Accent, new RectangleF(r.X - P(4), r.Y - P(4), r.Width + P(8), r.Height + P(8)), 8 * s, 1.5f * s);
            PaintItem(g, id, r, false, false, false);
            g.Restore(state);
        }
    }

    void PaintItem(Graphics g, string id, Rectangle r, bool hover, bool ghost, bool removeHint, bool inPalette = false)
    {
        float s = S;
        if (ghost)
        {
            using var pen = new Pen(Theme.BorderHi, 1.2f * s) { DashStyle = DashStyle.Dot };
            using var path = Theme.Round(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), 6 * s);
            g.DrawPath(pen, path);
            return;
        }
        if (hover)
        {
            Theme.FillRound(g, Theme.Surface2, new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), 8 * s);
            Theme.DrawRound(g, Theme.BorderHi, new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), 8 * s);
        }
        if (BarGeometry.IsSep(id)) BarGeometry.PaintSeparator(g, r, id == BarGeometry.Big, s);
        else if (id == "timer") BarGeometry.PaintTimer(g, r, "00:00", Theme.Text, inPalette ? "Timer" : "Buffer 60s", Theme.Success, s);
        else
        {
            var icon = BarGeometry.Icon(id);
            icon?.Invoke(g, r, Theme.Text);
        }
        if (removeHint)
        {
            // small "×" badge: clicking removes it
            float d = 14 * s;
            var c = new RectangleF(r.Right - d * 0.7f, r.Top - d * 0.3f, d, d);
            using (var b = new SolidBrush(Theme.Danger)) g.FillEllipse(b, c);
            Icons.Close(g, RectangleF.Inflate(c, -1.5f * s, -1.5f * s), Color.White);
        }
    }
}
