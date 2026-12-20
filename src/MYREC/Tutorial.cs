using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace MyRec;

/// <summary>One tutorial step: what to highlight (screen rectangle, null = nothing) and what to say.</summary>
public sealed record TutorialStep(string Title, string Text, Func<Rectangle?> Target);

/// <summary>
/// First-start tour. A dark layer covers every screen except a hole around the part being described,
/// and a small card next to it explains it, with "Next step" and "Exit tutorial".
/// </summary>
public sealed class Tutorial
{
    readonly List<TutorialStep> _steps;
    readonly DimForm _dim = new();
    readonly CalloutForm _card;
    int _index = -1;

    public event Action Finished;
    public bool Running { get; private set; }

    public Tutorial(IEnumerable<TutorialStep> steps)
    {
        _steps = steps.ToList();
        _card = new CalloutForm();
        _card.Next += () => Go(_index + 1);
        _card.Exit += End;
    }

    public void Start()
    {
        Running = true;
        _dim.Bounds = SystemInformation.VirtualScreen;
        _dim.Show();
        _card.Show(_dim);
        Go(0);
    }

    internal void GoTo(int i) => Go(i);
    internal int Count => _steps.Count;
    internal Rectangle CardBounds => _card.Bounds;
    internal Rectangle? TargetRect => _index >= 0 ? _steps[_index].Target() : null;
    internal void Stop() => End();

    /// <summary>Re-reads the current target (the bar may have moved or been rebuilt).</summary>
    public void Refresh() { if (Running) Place(); }

    void Go(int i)
    {
        if (i >= _steps.Count) { End(); return; }
        _index = i;
        var st = _steps[i];
        _card.Set(st.Title, st.Text, i + 1, _steps.Count, last: i == _steps.Count - 1);
        Place();
        _card.Activate();
        _card.FocusNext();
    }

    void Place()
    {
        var st = _steps[_index];
        Rectangle? target = st.Target();
        _dim.SetHole(target);
        _card.PlaceNear(target);
    }

    void End()
    {
        if (!Running) return;
        Running = false;
        _card.Hide();
        _dim.Hide();
        _card.Dispose();
        _dim.Dispose();
        Finished?.Invoke();
    }

    /// <summary>Screen rectangle of the taskbar's notification area (where the tray icon sits), or a guess.</summary>
    public static Rectangle TrayArea()
    {
        try
        {
            IntPtr bar = FindWindow("Shell_TrayWnd", null);
            IntPtr notify = bar != IntPtr.Zero ? FindWindowEx(bar, IntPtr.Zero, "TrayNotifyWnd", null) : IntPtr.Zero;
            if (notify != IntPtr.Zero && GetWindowRect(notify, out var r) && r.Right - r.Left > 8 && r.Bottom - r.Top > 8)
                return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
        }
        catch { }
        var b = Screen.PrimaryScreen.Bounds;
        var wa = Screen.PrimaryScreen.WorkingArea;
        int h = Math.Max(40, b.Bottom - wa.Bottom);
        return new Rectangle(b.Right - 320, b.Bottom - h, 320, h);
    }

    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string name);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
}

/// <summary>Black, semi-transparent layer over all screens with a rounded hole and an accent ring.</summary>
sealed class DimForm : Form
{
    Rectangle? _hole; // client coordinates

    public DimForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Color.Black;
        Opacity = 0.62;
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.None;
        Text = Theme.AppName;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x80 /*TOOLWINDOW*/ | 0x8 /*TOPMOST*/; return cp; }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.ExcludeFromCapture(Handle);
    }

    public void SetHole(Rectangle? screenRect)
    {
        _hole = screenRect is Rectangle r ? new Rectangle(r.X - Left, r.Y - Top, r.Width, r.Height) : null;
        var region = new Region(new Rectangle(0, 0, Width, Height));
        if (_hole is Rectangle h)
        {
            using var p = Theme.Round(h, 10);
            region.Exclude(p);
        }
        var old = Region;
        Region = region;
        old?.Dispose();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Color.Black);
        if (_hole is not Rectangle h) return;
        Theme.Hq(g);
        var ring = RectangleF.Inflate(h, 3, 3);
        using var pen = new Pen(Color.FromArgb(255, 0x8B, 0x95, 0xFF), 3f);
        using var p = Theme.Round(ring, 12);
        g.DrawPath(pen, p);
    }
}

/// <summary>The explanation card: step counter, title, text, Exit tutorial and Next step.</summary>
sealed class CalloutForm : Form
{
    readonly MsButton _next, _exit;
    string _title = "", _text = "", _counter = "";
    Rectangle? _target;

    public event Action Next, Exit;

    float S => DeviceDpi / 96f;
    int P(float v) => (int)Math.Round(v * S);

    public CalloutForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Theme.Surface;
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.None;
        KeyPreview = true;
        Text = Theme.AppName;
        _next = new MsButton(L.T("Next step"), MsButtonKind.Primary);
        _exit = new MsButton(L.T("Exit tutorial"), MsButtonKind.Ghost);
        _next.Click += (_, _) => Next?.Invoke();
        _exit.Click += (_, _) => Exit?.Invoke();
        Controls.Add(_next);
        Controls.Add(_exit);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.ExcludeFromCapture(Handle);
        Theme.DarkTitleBar(Handle);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) { e.Handled = true; Exit?.Invoke(); return; }
        if (e.KeyCode is Keys.Enter or Keys.Right) { e.Handled = true; Next?.Invoke(); return; }
        base.OnKeyDown(e);
    }

    public void FocusNext() => _next.Focus();

    public void Set(string title, string text, int n, int total, bool last)
    {
        _title = title; _text = text;
        _counter = L.F("Step {0} of {1}", n, total).ToUpper(L.Culture);
        _next.Text = last ? L.T("Finish") : L.T("Next step");
        Layout2();
    }

    void Layout2()
    {
        int w = P(372), pad = P(18);
        using var g = CreateGraphics();
        using var ft = Theme.Font(16 * S, FontStyle.Bold);
        using var fb = Theme.Font(13 * S);
        int th = (int)Math.Ceiling(g.MeasureString(_title, ft, w - 2 * pad).Height);
        int bh = (int)Math.Ceiling(g.MeasureString(_text, fb, w - 2 * pad).Height);
        int y = pad + P(18) + P(6) + th + P(6) + bh + P(16);
        var ns = _next.Preferred(S);
        var es = _exit.Preferred(S);
        _next.Bounds = new Rectangle(w - pad - ns.Width, y, ns.Width, ns.Height);
        _exit.Bounds = new Rectangle(pad - P(10), y, es.Width, es.Height);
        ClientSize = new Size(w, y + ns.Height + pad);
        using (var path = Theme.Round(new RectangleF(0, 0, Width, Height), 8 * S))
        {
            var old = Region;
            Region = new Region(path);
            old?.Dispose();
        }
        Invalidate(true);
    }

    /// <summary>Puts the card next to the highlighted area (below, above, right, left), inside its screen.</summary>
    public void PlaceNear(Rectangle? target)
    {
        _target = target;
        int gap = P(16);
        if (target is not Rectangle t)
        {
            var wa0 = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(wa0.Left + (wa0.Width - Width) / 2, wa0.Top + (wa0.Height - Height) / 2);
            return;
        }
        var wa = Screen.FromRectangle(t).WorkingArea;
        int cx = t.Left + t.Width / 2 - Width / 2, cy = t.Top + t.Height / 2 - Height / 2;
        var tries = new[]
        {
            new Point(cx, t.Bottom + gap),
            new Point(cx, t.Top - gap - Height),
            new Point(t.Right + gap, cy),
            new Point(t.Left - gap - Width, cy),
        };
        foreach (var p in tries)
        {
            var r = new Rectangle(p, Size);
            if (r.Top >= wa.Top && r.Bottom <= wa.Bottom && r.Left >= wa.Left - Width / 2 && r.Right <= wa.Right + Width / 2)
            {
                Location = new Point(Math.Clamp(p.X, wa.Left + P(8), wa.Right - Width - P(8)), p.Y);
                Invalidate();
                return;
            }
        }
        Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Hq(g);
        g.Clear(Theme.Surface);
        float s = S;
        int pad = P(18), w = Width;
        Theme.DrawRound(g, Theme.BorderHi, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 8 * s);
        // accent strip on top
        using (var ab = new SolidBrush(Theme.Accent)) g.FillRectangle(ab, P(18), 0, P(36), P(3));

        float y = pad;
        using (var fc = Theme.Font(11 * s, FontStyle.Bold))
        {
            float d = 6 * s;
            using (var db = new SolidBrush(Theme.Dot)) g.FillEllipse(db, pad, y + P(4), d, d);
            Theme.DrawSpaced(g, _counter, fc, Theme.Muted, pad + d + P(7), y, 11 * s * 0.08f);
        }
        y += P(18) + P(6);
        using var ft = Theme.Font(16 * s, FontStyle.Bold);
        using var fb = Theme.Font(13 * s);
        using var bt = new SolidBrush(Theme.Text);
        using var bm = new SolidBrush(Theme.Muted);
        var th = g.MeasureString(_title, ft, w - 2 * pad);
        g.DrawString(_title, ft, bt, new RectangleF(pad, y, w - 2 * pad, th.Height + 2));
        y += th.Height + P(6);
        var bh = g.MeasureString(_text, fb, w - 2 * pad);
        g.DrawString(_text, fb, bm, new RectangleF(pad, y, w - 2 * pad, bh.Height + 2));
    }

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x80 /*TOOLWINDOW*/; return cp; }
    }
}
