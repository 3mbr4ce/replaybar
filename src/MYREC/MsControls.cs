namespace MyRec;

/// <summary>Base for MYSUITE controls: double-buffered, paints its parent's background.</summary>
public abstract class MsControl : Control
{
    protected bool Hot, Down;

    protected MsControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        ForeColor = Theme.Text;
    }

    protected float S => DeviceDpi / 96f;

    protected override void OnMouseEnter(EventArgs e) { Hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { Hot = false; Down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Down = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { Down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Hq(e.Graphics);
        PaintControl(e.Graphics);
    }

    protected abstract void PaintControl(Graphics g);
}

public enum MsButtonKind { Default, Primary, Ghost, Danger }

public sealed class MsButton : MsControl
{
    public MsButtonKind Kind = MsButtonKind.Default;
    public Action<Graphics, RectangleF, Color> Icon;

    public MsButton(string text, MsButtonKind kind = MsButtonKind.Default)
    {
        Text = text;
        Kind = kind;
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
    }

    public Size Preferred(float s)
    {
        using var g = CreateGraphics();
        using var f = Theme.Font(14 * s, FontStyle.Bold);
        int w = (int)(g.MeasureString(Text, f).Width + 28 * s + (Icon != null ? 24 * s : 0));
        return new Size(Math.Max(w, (int)(84 * s)), (int)(36 * s));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space) OnClick(EventArgs.Empty);
        base.OnKeyDown(e);
    }

    protected override void PaintControl(Graphics g)
    {
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        float rad = 8 * S;
        Color bg, border, fg;
        switch (Kind)
        {
            case MsButtonKind.Primary:
                bg = Hot || Down ? Theme.AccentHi : Theme.Accent; border = bg; fg = Color.White; break;
            case MsButtonKind.Danger:
                bg = Hot || Down ? Theme.Blend(Theme.Danger, Color.Black, 0.15f) : Theme.Danger; border = bg; fg = Color.White; break;
            case MsButtonKind.Ghost:
                bg = Hot ? Theme.Surface2 : Color.Transparent; border = Color.Transparent; fg = Hot ? Theme.Text : Theme.Muted; break;
            default:
                bg = Down ? Theme.Hover : Theme.Surface2; border = Hot ? Theme.BorderHi : Theme.Border; fg = Theme.Text; break;
        }
        if (!Enabled) { bg = bg.A == 0 ? bg : Theme.Disabled(bg); border = border.A == 0 ? border : Theme.Disabled(border); fg = Theme.Disabled(fg); }
        if (bg.A > 0) Theme.FillRound(g, bg, r, rad);
        if (border.A > 0) Theme.DrawRound(g, border, r, rad);
        if (Focused && ShowFocusCues) Theme.DrawRound(g, Theme.Accent, RectangleF.Inflate(r, -1.5f, -1.5f), rad - 1, 1.5f);

        using var f = Theme.Font(14 * S, FontStyle.Bold);
        var size = g.MeasureString(Text, f);
        float iconW = Icon != null ? 18 * S + 6 * S : 0;
        float x = (Width - size.Width - iconW) / 2;
        if (Icon != null)
        {
            Icon(g, new RectangleF(x, (Height - 18 * S) / 2, 18 * S, 18 * S), fg);
            x += iconW;
        }
        using var b = new SolidBrush(fg);
        g.DrawString(Text, f, b, x, (Height - size.Height) / 2);
    }
}

/// <summary>Card: surface, 1px border, radius 8, UPPERCASE muted title.</summary>
public sealed class MsCard : Panel
{
    public string Title;
    public string Value;

    public MsCard(string title)
    {
        Title = title;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
    }

    float S => DeviceDpi / 96f;
    public int ContentTop => (int)(40 * S);
    public int Pad => (int)(14 * S);

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Hq(g);
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Theme.FillRound(g, Theme.Surface, r, 8 * S);
        Theme.DrawRound(g, Theme.Border, r, 8 * S);
        using var f = Theme.Font(12 * S, FontStyle.Bold);
        Theme.DrawSpaced(g, Title.ToUpperInvariant(), f, Theme.Muted, Pad, 14 * S, 12 * S * 0.08f);
        if (!string.IsNullOrEmpty(Value))
        {
            using var vf = Theme.Font(13 * S, FontStyle.Bold);
            using var b = new SolidBrush(Theme.Text);
            var sz = g.MeasureString(Value, vf);
            g.DrawString(Value, vf, b, Width - Pad - sz.Width, 12 * S);
        }
    }
}

/// <summary>Accent slider with a value label on the right.</summary>
public sealed class MsSlider : MsControl
{
    int _value;
    public int Minimum = 0, Maximum = 100, Step = 5;
    public Func<int, string> Format = v => v.ToString();
    public event Action ValueChanged;

    public MsSlider()
    {
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
    }

    public int Value
    {
        get => _value;
        set
        {
            int v = Math.Clamp(value, Minimum, Maximum);
            if (v == _value) return;
            _value = v; Invalidate(); ValueChanged?.Invoke();
        }
    }

    float LabelW => 58 * S;
    RectangleF Track => new(9 * S, Height / 2f - 2 * S, Width - LabelW - 18 * S, 4 * S);

    void SetFromX(int x)
    {
        var t = Track;
        float f = Math.Clamp((x - t.X) / t.Width, 0, 1);
        int v = Minimum + (int)Math.Round(f * (Maximum - Minimum));
        if (Step > 1 && v != Maximum && v != Minimum) v = (int)Math.Round(v / (double)Step) * Step;
        Value = v;
    }

    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); if (e.Button == MouseButtons.Left) SetFromX(e.X); }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (Down) SetFromX(e.X); }
    protected override void OnMouseWheel(MouseEventArgs e) { Value += Math.Sign(e.Delta) * Math.Max(1, Step); base.OnMouseWheel(e); }
    protected override bool IsInputKey(Keys k) => k is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Left or Keys.Down) Value -= 1;
        if (e.KeyCode is Keys.Right or Keys.Up) Value += 1;
        if (e.KeyCode == Keys.PageDown) Value -= Step * 6;
        if (e.KeyCode == Keys.PageUp) Value += Step * 6;
        base.OnKeyDown(e);
    }

    protected override void PaintControl(Graphics g)
    {
        var t = Track;
        Color acc = Enabled ? Theme.Accent : Theme.Disabled(Theme.Accent);
        Theme.FillRound(g, Theme.Border, t, t.Height / 2);
        float f = Maximum == Minimum ? 0 : (Value - Minimum) / (float)(Maximum - Minimum);
        var fill = new RectangleF(t.X, t.Y, Math.Max(t.Height, t.Width * f), t.Height);
        Theme.FillRound(g, acc, fill, t.Height / 2);
        float kx = t.X + t.Width * f, kr = (Hot || Down ? 8 : 7) * S;
        using (var kb = new SolidBrush(Enabled ? Theme.Text : Theme.Muted)) g.FillEllipse(kb, kx - kr, Height / 2f - kr, kr * 2, kr * 2);
        using (var kp = new Pen(acc, 2 * S)) g.DrawEllipse(kp, kx - kr, Height / 2f - kr, kr * 2, kr * 2);
        if (Focused) using (var fp = new Pen(Color.FromArgb(90, Theme.Accent), 3 * S)) g.DrawEllipse(fp, kx - kr - 2 * S, Height / 2f - kr - 2 * S, kr * 2 + 4 * S, kr * 2 + 4 * S);

        var lr = new RectangleF(Width - LabelW, (Height - 28 * S) / 2, LabelW, 28 * S);
        Theme.FillRound(g, Theme.Bg, lr, 6 * S);
        Theme.DrawRound(g, Theme.Border, lr, 6 * S);
        using var font = Theme.Font(14 * S, FontStyle.Bold);
        using var b = new SolidBrush(Enabled ? Theme.Text : Theme.Muted);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(Format(Value), font, b, lr, sf);
    }
}

/// <summary>Checkbox with label (accent fill + white check when on).</summary>
public sealed class MsCheck : MsControl
{
    bool _checked;
    public string Sub;
    public event Action CheckedChanged;

    public MsCheck(string text) { Text = text; Cursor = Cursors.Hand; SetStyle(ControlStyles.Selectable, true); TabStop = true; }

    public bool Checked
    {
        get => _checked;
        set { if (_checked == value) return; _checked = value; Invalidate(); CheckedChanged?.Invoke(); }
    }

    protected override void OnClick(EventArgs e) { Focus(); Checked = !Checked; base.OnClick(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) Checked = !Checked; base.OnKeyDown(e); }

    protected override void PaintControl(Graphics g)
    {
        float s = 18 * S;
        var box = new RectangleF(1, (Height - s) / 2, s, s);
        if (_checked)
        {
            Theme.FillRound(g, Hot ? Theme.AccentHi : Theme.Accent, box, 5 * S);
            using var pen = new Pen(Color.White, 2.2f * S) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round, LineJoin = System.Drawing.Drawing2D.LineJoin.Round };
            g.DrawLines(pen, new[]
            {
                new PointF(box.X + s * 0.25f, box.Y + s * 0.52f),
                new PointF(box.X + s * 0.43f, box.Y + s * 0.7f),
                new PointF(box.X + s * 0.76f, box.Y + s * 0.32f),
            });
        }
        else
        {
            Theme.FillRound(g, Theme.Bg, box, 5 * S);
            Theme.DrawRound(g, Hot ? Theme.BorderHi : Theme.Muted, box, 5 * S, 1.5f * S);
        }
        if (Focused && ShowFocusCues) Theme.DrawRound(g, Color.FromArgb(120, Theme.Accent), RectangleF.Inflate(box, 2 * S, 2 * S), 6 * S, 1.5f * S);
        using var f = Theme.Font(14 * S, FontStyle.Bold);
        using var b = new SolidBrush(Theme.Text);
        float tx = box.Right + 10 * S;
        if (string.IsNullOrEmpty(Sub))
        {
            var sz = g.MeasureString(Text, f);
            g.DrawString(Text, f, b, tx, (Height - sz.Height) / 2);
        }
        else
        {
            using var sfnt = Theme.Font(12 * S);
            using var mb = new SolidBrush(Theme.Muted);
            g.DrawString(Text, f, b, tx, Height / 2f - 19 * S);
            g.DrawString(Sub, sfnt, mb, tx, Height / 2f + 1 * S);
        }
    }
}

/// <summary>Selectable option row (radio): title + muted subtitle, accent-bg when selected.</summary>
public sealed class MsOption : MsControl
{
    bool _selected;
    public string Sub;
    public event Action Selected;

    public MsOption(string title, string sub) { Text = title; Sub = sub; Cursor = Cursors.Hand; SetStyle(ControlStyles.Selectable, true); TabStop = true; }

    public bool IsSelected
    {
        get => _selected;
        set
        {
            if (_selected == value) return;
            _selected = value;
            Invalidate();
            if (value)
            {
                foreach (Control c in Parent?.Controls ?? new ControlCollection(this))
                    if (c is MsOption o && o != this) o.IsSelected = false;
                Selected?.Invoke();
            }
        }
    }

    protected override void OnClick(EventArgs e) { if (Enabled) { Focus(); IsSelected = true; } base.OnClick(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) IsSelected = true; base.OnKeyDown(e); }

    protected override void PaintControl(Graphics g)
    {
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Color bg = _selected ? Theme.AccentBg : Hot ? Theme.Surface2 : Color.Transparent;
        if (bg.A > 0) Theme.FillRound(g, bg, r, 8 * S);
        Theme.DrawRound(g, _selected ? Theme.Accent : Hot ? Theme.BorderHi : Theme.Border, r, 8 * S);

        float d = 16 * S, cx = 12 * S, cy = (Height - d) / 2;
        using (var pen = new Pen(_selected ? Theme.Accent : Theme.Muted, 1.6f * S)) g.DrawEllipse(pen, cx, cy, d, d);
        if (_selected) using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, cx + d * 0.25f, cy + d * 0.25f, d * 0.5f, d * 0.5f);

        Color fg = Enabled ? Theme.Text : Theme.Muted;
        using var f = Theme.Font(14 * S, FontStyle.Bold);
        using var sfnt = Theme.Font(11.5f * S);
        using var tb = new SolidBrush(fg);
        using var mb = new SolidBrush(Theme.Muted);
        float tx = cx + d + 10 * S;
        var fmt = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(Text, f, tb, new RectangleF(tx, Height / 2f - 19 * S, Width - tx - 8 * S, 20 * S), fmt);
        g.DrawString(Sub, sfnt, mb, new RectangleF(tx, Height / 2f + 1 * S, Width - tx - 8 * S, 18 * S), fmt);
    }
}

/// <summary>Dropdown: input-styled box that opens a dark menu.</summary>
public sealed class MsDropdown : MsControl
{
    readonly List<(string text, object value)> _items = new();
    int _index = -1;
    public string Placeholder = L.T("Select…");
    public event Action SelectionChanged;

    public MsDropdown() { Cursor = Cursors.Hand; SetStyle(ControlStyles.Selectable, true); TabStop = true; }

    public void SetItems(IEnumerable<(string text, object value)> items, object select)
    {
        _items.Clear();
        _items.AddRange(items);
        _index = _items.FindIndex(i => Equals(i.value, select));
        Invalidate();
    }

    public void AddItem(string text, object value) { _items.Add((text, value)); Invalidate(); }

    public object SelectedValue => _index >= 0 ? _items[_index].value : null;

    public int SelectedIndex
    {
        get => _index;
        set { if (value == _index) return; _index = value; Invalidate(); SelectionChanged?.Invoke(); }
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (!Enabled) return;
        Focus();
        var m = DarkMenuRenderer.Menu();
        m.MinimumSize = new Size(Width, 0);
        m.MaximumSize = new Size(Math.Max(Width, (int)(420 * S)), (int)(420 * S));
        for (int i = 0; i < _items.Count; i++)
        {
            int idx = i;
            var it = new ToolStripMenuItem(_items[i].text) { Font = Theme.Font(14 * S, i == _index ? FontStyle.Bold : FontStyle.Regular) };
            it.Click += (_, _) => SelectedIndex = idx;
            m.Items.Add(it);
        }
        if (_items.Count == 0) m.Items.Add(new ToolStripMenuItem(L.T("(nothing to choose)")) { Enabled = false });
        m.Show(this, new Point(0, Height + 2));
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter or Keys.F4) OnClick(EventArgs.Empty);
        base.OnKeyDown(e);
    }

    protected override void PaintControl(Graphics g)
    {
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Theme.FillRound(g, Theme.Bg, r, 6 * S);
        Theme.DrawRound(g, Focused ? Theme.Accent : Hot ? Theme.BorderHi : Theme.Border, r, 6 * S);
        string text = _index >= 0 ? _items[_index].text : Placeholder;
        using var f = Theme.Font(14 * S);
        using var b = new SolidBrush(!Enabled || _index < 0 ? Theme.Muted : Theme.Text);
        var fmt = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(text, f, b, new RectangleF(10 * S, 0, Width - 40 * S, Height), fmt);
        Icons.Chevron(g, new RectangleF(Width - 28 * S, (Height - 16 * S) / 2, 16 * S, 16 * S), Enabled ? Theme.Muted : Theme.Disabled(Theme.Muted));
    }
}

/// <summary>Status chip: pill with status dot and label.</summary>
public sealed class MsChip : MsControl
{
    Color _dot = Theme.Dot;

    public void Set(string text, Color dot)
    {
        if (text == Text && dot == _dot) return;
        _dot = dot; Text = text;
        Invalidate();
    }

    public bool Pill = true;

    protected override void PaintControl(Graphics g)
    {
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        bool active = Pill && Tag as string == "active";
        Theme.FillRound(g, active ? Theme.AccentBg : Hot && Cursor == Cursors.Hand ? Theme.Hover : Theme.Surface2, r, Height / 2f);
        if (active) Theme.DrawRound(g, Theme.Accent, r, Height / 2f);
        using var f = Theme.Font(12.5f * S, FontStyle.Bold);
        float x = 12 * S;
        if (_dot.A > 0)
        {
            float d = 8 * S;
            using var db = new SolidBrush(_dot);
            g.FillEllipse(db, x, (Height - d) / 2, d, d);
            x += d + 7 * S;
        }
        using var b = new SolidBrush(Theme.Text);
        var fmt = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(Text, f, b, new RectangleF(x, 0, Width - x - 10 * S, Height), fmt);
    }

    public int PreferredWidth(float s)
    {
        using var g = CreateGraphics();
        using var f = Theme.Font(12.5f * s, FontStyle.Bold);
        return (int)(g.MeasureString(Text, f).Width + (_dot.A > 0 ? 39 : 26) * s);
    }
}

/// <summary>Top bar: logo, brand name, optional title, status chip on the right.</summary>
public sealed class MsTopBar : Panel
{
    public string Title;
    public readonly MsChip Chip = new();

    public MsTopBar(string title)
    {
        Title = title;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Surface;
        Dock = DockStyle.Top;
        Controls.Add(Chip);
    }

    float S => DeviceDpi / 96f;

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        Height = (int)(52 * S);
        int w = Math.Min(Chip.PreferredWidth(S), (int)(300 * S));
        Chip.Bounds = new Rectangle(Width - w - (int)(12 * S), (Height - (int)(28 * S)) / 2, w, (int)(28 * S));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Hq(g);
        g.Clear(Theme.Surface);
        using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        float s = S;
        Theme.DrawLogo(g, new RectangleF(12 * s, (Height - 26 * s) / 2, 26 * s, 26 * s));
        using var f = Theme.Font(15 * s, FontStyle.Bold);
        float x = 48 * s, y = (Height - f.Height) / 2f;
        Theme.DrawSpaced(g, Theme.AppName, f, Theme.Text, x, y, 15 * s * 0.08f);
        x += Theme.MeasureSpaced(g, Theme.AppName, f, 15 * s * 0.08f) + 10 * s;
        if (!string.IsNullOrEmpty(Title))
        {
            using var tf = Theme.Font(14 * s);
            using var mb = new SolidBrush(Theme.Muted);
            g.DrawString("·  " + Title, tf, mb, x, (Height - tf.Height) / 2f);
        }
    }
}

/// <summary>Centered footer tag.</summary>
public sealed class MsFooter : Control
{
    public MsFooter()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Bottom;
        BackColor = Theme.Bg;
    }

    protected override void OnLayout(LayoutEventArgs e) { base.OnLayout(e); Height = (int)(34 * DeviceDpi / 96f); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Hq(e.Graphics);
        e.Graphics.Clear(Theme.Bg);
        Theme.DrawFooter(e.Graphics, ClientRectangle, DeviceDpi / 96f);
    }
}

/// <summary>Styled confirm dialog. Returns the index of the clicked button, or -1.</summary>
public sealed class MsDialog : Form
{
    int _result = -1;

    MsDialog(string title, string message, string[] buttons, int primary, int danger)
    {
        float s = DeviceDpi / 96f;
        Text = title;
        Icon = AppIcon.Get();
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = false;
        BackColor = Theme.Bg;
        AutoScaleMode = AutoScaleMode.None;

        int W = (int)(440 * s), pad = (int)(16 * s);
        var lbl = new Label
        {
            Text = message,
            ForeColor = Theme.Text,
            Font = Theme.Font(14 * s),
            Location = new Point(pad, pad),
            MaximumSize = new Size(W - 2 * pad, 0),
            AutoSize = true,
            BackColor = Theme.Bg,
        };
        Controls.Add(lbl);
        int y = pad + lbl.PreferredSize.Height + (int)(20 * s);
        int x = W - pad;
        for (int i = buttons.Length - 1; i >= 0; i--)
        {
            int idx = i;
            var b = new MsButton(buttons[i], i == primary ? MsButtonKind.Primary : i == danger ? MsButtonKind.Danger : MsButtonKind.Default);
            var sz = b.Preferred(s);
            x -= sz.Width;
            b.Bounds = new Rectangle(x, y, sz.Width, sz.Height);
            b.Click += (_, _) => { _result = idx; Close(); };
            Controls.Add(b);
            x -= (int)(8 * s);
        }
        ClientSize = new Size(W, y + (int)(36 * s) + pad);
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkTitleBar(Handle); }

    public static int Show(IWin32Window owner, string title, string message, string[] buttons, int primary = 0, int danger = -1)
    {
        using var d = new MsDialog(title, message, buttons, primary, danger);
        d.ShowDialog(owner);
        return d._result;
    }
}
