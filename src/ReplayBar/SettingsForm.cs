namespace ReplayBar;

/// <summary>Click, then press a key combination. Backspace/Delete clears, Esc cancels.</summary>
public sealed class MsHotkeyBox : MsControl
{
    int _value, _before;
    bool _listening;

    public MsHotkeyBox() { Cursor = Cursors.Hand; SetStyle(ControlStyles.Selectable, true); TabStop = true; }

    public int Value { get => _value; set { _value = value; Invalidate(); } }

    protected override void OnClick(EventArgs e) { base.OnClick(e); Focus(); _before = _value; _listening = true; Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { _listening = false; base.OnLostFocus(e); }
    protected override bool IsInputKey(Keys keyData) => _listening || base.IsInputKey(keyData);

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (!_listening) return base.ProcessCmdKey(ref msg, keyData);
        var code = keyData & Keys.KeyCode;
        if (code is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin) return true; // wait for the real key
        if (code == Keys.Escape) { _value = _before; _listening = false; Invalidate(); return true; }
        if (code is Keys.Back or Keys.Delete && (keyData & Keys.Modifiers) == 0) { _value = 0; _listening = false; Invalidate(); return true; }
        _value = (int)keyData;
        _listening = false;
        Invalidate();
        return true;
    }

    protected override void PaintControl(Graphics g)
    {
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Theme.FillRound(g, Theme.Bg, r, 6 * S);
        Theme.DrawRound(g, _listening ? Theme.Accent : Hot ? Theme.BorderHi : Theme.Border, r, 6 * S);
        string text = _listening ? "Press keys…  (Esc cancels, Backspace clears)" : AppSettings.HotkeyText(_value);
        using var f = Theme.Font(14 * S, _listening || _value == 0 ? FontStyle.Regular : FontStyle.Bold);
        using var b = new SolidBrush(_listening || _value == 0 ? Theme.Muted : Theme.Text);
        var fmt = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(text, f, b, new RectangleF(10 * S, 0, Width - 20 * S, Height), fmt);
    }
}

/// <summary>MYSUITE input: bg fill, 1px border (accent on focus), radius 6.</summary>
public sealed class MsInput : Panel
{
    public readonly TextBox Box;

    public MsInput()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
        Box = new TextBox { BorderStyle = BorderStyle.None, BackColor = Theme.Bg, ForeColor = Theme.Text };
        Box.GotFocus += (_, _) => Invalidate();
        Box.LostFocus += (_, _) => Invalidate();
        Controls.Add(Box);
    }

    float S => DeviceDpi / 96f;

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        Box.Font = Theme.Font(14 * S);
        Box.Bounds = new Rectangle((int)(10 * S), (Height - Box.PreferredHeight) / 2, Width - (int)(20 * S), Box.PreferredHeight);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Hq(g);
        g.Clear(Parent?.BackColor ?? Theme.Surface);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Theme.FillRound(g, Theme.Bg, r, 6 * S);
        Theme.DrawRound(g, Box.Focused ? Theme.Accent : Theme.Border, r, 6 * S);
    }
}

public sealed class SettingsForm : Form
{
    readonly CaptureEngine _engine;
    readonly AppSettings _current;
    readonly float S;

    MsCheck _bufferOn;
    MsSlider _bufferLen;
    MsDropdown _res, _fps, _display, _gameExe;
    MsOption _modeDisplay, _modeAuto, _modeManual;
    MsHotkeyBox _hkSave, _hkRecord, _hkConfirm;
    MsInput _folder;
    PictureBox _preview;
    Label _previewStatus, _sourceLabel;
    MsButton _refreshApps;
    MsTopBar _top;
    MsCard _bufferCard, _captureCard;

    readonly System.Windows.Forms.Timer _previewTimer = new() { Interval = 1000 };
    readonly string _previewFile = Path.Combine(Path.GetTempPath(), $"replaybar_preview_{Environment.ProcessId}.jpg");
    string _lastPreviewSeg;
    bool _previewBusy;

    public AppSettings Result { get; private set; }

    public SettingsForm(AppSettings current, CaptureEngine engine)
    {
        _engine = engine;
        _current = current;
        S = DeviceDpi / 96f;

        Text = "ReplayBar Settings";
        Icon = AppIcon.Get();
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.Font(14 * S);
        KeyPreview = false;

        Build();

        _previewTimer.Tick += async (_, _) => { UpdateChip(); await UpdatePreviewAsync(); };
        Shown += async (_, _) => { _previewTimer.Start(); UpdateChip(); await UpdatePreviewAsync(); };
        FormClosed += (_, _) =>
        {
            _previewTimer.Stop();
            _preview.Image?.Dispose();
            try { File.Delete(_previewFile); } catch { }
        };
    }

    int P(float v) => (int)Math.Round(v * S);

    Label Lbl(string t, bool muted = true, float size = 12, FontStyle st = FontStyle.Regular) => new()
    {
        Text = t, AutoSize = false, ForeColor = muted ? Theme.Muted : Theme.Text, BackColor = Theme.Surface,
        Font = Theme.Font(size * S, st), TextAlign = ContentAlignment.MiddleLeft,
    };

    void Build()
    {
        int colW = P(420), gap = P(12), margin = P(16);
        _top = new MsTopBar("Settings");
        Controls.Add(_top);
        int top = P(52) + margin;
        int leftX = margin, rightX = margin + colW + gap;

        // ================= left column =================
        int y = top;

        // ---- Replay buffer
        _bufferCard = new MsCard("Replay buffer") { Bounds = new Rectangle(leftX, y, colW, P(128)) };
        _bufferOn = new MsCheck("Replay buffer on") { Sub = "Keeps the last seconds ready to save", Checked = _current.BufferEnabled, Bounds = new Rectangle(P(14), P(40), colW - P(28), P(40)) };
        _bufferLen = new MsSlider { Minimum = 5, Maximum = 300, Step = 5, Format = v => $"{v} s", Bounds = new Rectangle(P(14), P(84), colW - P(28), P(32)) };
        _bufferLen.Value = _current.BufferSeconds;
        _bufferOn.CheckedChanged += () => { _bufferLen.Enabled = _bufferOn.Checked; UpdateBufferValue(); };
        _bufferLen.ValueChanged += UpdateBufferValue;
        _bufferLen.Enabled = _bufferOn.Checked;
        _bufferCard.Controls.AddRange(new Control[] { _bufferOn, _bufferLen });
        UpdateBufferValue();
        Controls.Add(_bufferCard);
        y += _bufferCard.Height + gap;

        // ---- Video
        var video = new MsCard("Video") { Bounds = new Rectangle(leftX, y, colW, P(112)) };
        int half = (colW - P(28) - P(10)) / 2;
        var lr = Lbl("Resolution"); lr.Bounds = new Rectangle(P(14), P(38), half, P(20));
        var lf = Lbl("Frame rate"); lf.Bounds = new Rectangle(P(14) + half + P(10), P(38), half, P(20));
        _res = new MsDropdown { Bounds = new Rectangle(P(14), P(62), half, P(36)) };
        _res.SetItems(AppSettings.Heights.Select(h => ($"{h}p", (object)h)), _current.Height);
        _fps = new MsDropdown { Bounds = new Rectangle(P(14) + half + P(10), P(62), half, P(36)) };
        _fps.SetItems(AppSettings.FpsOptions.Select(f => ($"{f} fps", (object)f)), _current.Fps);
        video.Controls.AddRange(new Control[] { lr, lf, _res, _fps });
        Controls.Add(video);
        y += video.Height + gap;

        // ---- Hotkeys
        var hk = new MsCard("Hotkeys") { Bounds = new Rectangle(leftX, y, colW, P(196)) };
        int lw = P(150);
        int hy = P(40);
        void HkRow(string label, MsHotkeyBox box)
        {
            var l = Lbl(label, muted: false, size: 14); l.Bounds = new Rectangle(P(14), hy, lw, P(36));
            box.Bounds = new Rectangle(P(14) + lw, hy, colW - P(28) - lw, P(36));
            hk.Controls.Add(l); hk.Controls.Add(box);
            hy += P(44);
        }
        _hkSave = new MsHotkeyBox { Value = _current.HotkeySave };
        _hkRecord = new MsHotkeyBox { Value = _current.HotkeyRecord };
        _hkConfirm = new MsHotkeyBox { Value = _current.HotkeyConfirm };
        HkRow("Save replay", _hkSave);
        HkRow("Record / pause", _hkRecord);
        HkRow("Stop and save", _hkConfirm);
        var hkHint = Lbl("Click a box, then press the keys. Backspace clears it.");
        hkHint.Bounds = new Rectangle(P(14), hy - P(4), colW - P(28), P(20));
        hk.Controls.Add(hkHint);
        Controls.Add(hk);
        y += hk.Height + gap;

        // ---- Output
        var output = new MsCard("Output") { Bounds = new Rectangle(leftX, y, colW, P(92)) };
        var browse = new MsButton("Browse") { Icon = Icons.Folder };
        var bs = browse.Preferred(S);
        _folder = new MsInput { Bounds = new Rectangle(P(14), P(40), colW - P(28) - bs.Width - P(8), P(36)) };
        _folder.Box.Text = _current.OutputFolder;
        browse.Bounds = new Rectangle(colW - P(14) - bs.Width, P(40), bs.Width, P(36));
        browse.Click += (_, _) =>
        {
            using var d = new FolderBrowserDialog { SelectedPath = _folder.Box.Text, UseDescriptionForTitle = true, Description = "Where to save MP4 files" };
            if (d.ShowDialog(this) == DialogResult.OK) _folder.Box.Text = d.SelectedPath;
        };
        output.Controls.AddRange(new Control[] { _folder, browse });
        Controls.Add(output);
        int leftBottom = y + output.Height;

        // ================= right column =================
        y = top;

        // ---- Capture
        _captureCard = new MsCard("Capture") { Bounds = new Rectangle(rightX, y, colW, P(300)) };
        int oy = P(40), ow = colW - P(28), oh = P(52);
        _modeDisplay = new MsOption("Whole display", "Records everything on one monitor") { Bounds = new Rectangle(P(14), oy, ow, oh) };
        _modeAuto = new MsOption("Game only: automatic", "Detects the active fullscreen or borderless game") { Bounds = new Rectangle(P(14), oy + oh + P(8), ow, oh) };
        _modeManual = new MsOption("Game only: pick the game", "Choose the game's exe from running apps") { Bounds = new Rectangle(P(14), oy + 2 * (oh + P(8)), ow, oh) };
        int sy = oy + 3 * (oh + P(8)) + P(4);
        _sourceLabel = Lbl("Display"); _sourceLabel.Bounds = new Rectangle(P(14), sy, ow, P(20));
        _display = new MsDropdown { Bounds = new Rectangle(P(14), sy + P(24), ow, P(36)) };
        var screens = Screen.AllScreens;
        _display.SetItems(screens.Select((sc, i) => ($"Display {i + 1}  ·  {sc.Bounds.Width}×{sc.Bounds.Height}{(sc.Primary ? "  ·  main" : "")}", (object)i)),
            Math.Min(_current.Display, screens.Length - 1));
        _refreshApps = new MsButton("") { Icon = Icons.Refresh, Bounds = new Rectangle(colW - P(14) - P(36), sy + P(24), P(36), P(36)) };
        new ToolTip().SetToolTip(_refreshApps, "Refresh the list of running apps");
        _gameExe = new MsDropdown { Bounds = new Rectangle(P(14), sy + P(24), ow - P(44), P(36)), Placeholder = "Pick a running game…" };
        _refreshApps.Click += (_, _) => FillApps(_gameExe.SelectedValue as string ?? _current.GameExe);
        FillApps(_current.GameExe);
        _captureCard.Height = sy + P(24) + P(36) + P(14);
        _captureCard.Controls.AddRange(new Control[] { _modeDisplay, _modeAuto, _modeManual, _sourceLabel, _display, _gameExe, _refreshApps });
        (_current.Capture switch { CaptureMode.GameAuto => _modeAuto, CaptureMode.GameManual => _modeManual, _ => _modeDisplay }).IsSelected = true;
        foreach (var o in new[] { _modeDisplay, _modeAuto, _modeManual }) o.Selected += UpdateMode;
        UpdateMode();
        Controls.Add(_captureCard);
        y += _captureCard.Height + gap;

        // ---- Live preview
        int pw = colW - P(28), ph = pw * 9 / 16;
        var prev = new MsCard("Live preview") { Bounds = new Rectangle(rightX, y, colW, P(40) + ph + P(8) + P(40) + P(10)) };
        int rightBottom = prev.Bottom;
        if (rightBottom > leftBottom) { hk.Height += rightBottom - leftBottom; output.Top += rightBottom - leftBottom; leftBottom = rightBottom; }
        else prev.Height += leftBottom - rightBottom;
        _preview = new PictureBox { Bounds = new Rectangle(P(14), P(40), pw, ph), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Bg };
        _preview.Paint += (_, e) =>
        {
            Theme.Hq(e.Graphics);
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawRectangle(pen, 0, 0, _preview.Width - 1, _preview.Height - 1);
            if (_preview.Image == null)
            {
                using var f = Theme.Font(12 * S);
                using var b = new SolidBrush(Theme.Muted);
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                e.Graphics.DrawString("No picture yet", f, b, _preview.ClientRectangle, sf);
            }
        };
        _previewStatus = Lbl(""); _previewStatus.TextAlign = ContentAlignment.TopLeft;
        _previewStatus.Bounds = new Rectangle(P(14), P(40) + ph + P(8), pw, prev.Height - (P(40) + ph + P(8)) - P(10));
        prev.Controls.AddRange(new Control[] { _preview, _previewStatus });
        Controls.Add(prev);

        // ---- Buttons + footer
        int by = leftBottom + P(16);
        var save = new MsButton("Save", MsButtonKind.Primary);
        var cancel = new MsButton("Cancel");
        var ss = save.Preferred(S); var cs = cancel.Preferred(S);
        int totalW = margin * 2 + colW * 2 + gap;
        save.Bounds = new Rectangle(totalW - margin - ss.Width, by, ss.Width, ss.Height);
        cancel.Bounds = new Rectangle(save.Left - P(8) - cs.Width, by, cs.Width, cs.Height);
        var note = Lbl("The preview shows the current settings. Press Save to apply changes.");
        note.BackColor = Theme.Bg;
        note.Bounds = new Rectangle(margin, by, cancel.Left - margin - P(8), ss.Height);
        Controls.AddRange(new Control[] { note, cancel, save });
        save.Click += (_, _) => Commit();
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        var footer = new MsFooter();
        Controls.Add(footer);
        ClientSize = new Size(totalW, by + ss.Height + P(10) + P(34));
    }

    void UpdateBufferValue()
    {
        _bufferCard.Value = _bufferOn.Checked ? $"{_bufferLen.Value} s" : "Off";
        _bufferCard.Invalidate();
    }

    void UpdateMode()
    {
        bool display = _modeDisplay.IsSelected, manual = _modeManual.IsSelected;
        _display.Visible = display;
        _gameExe.Visible = _refreshApps.Visible = manual;
        _sourceLabel.Visible = display || manual;
        _sourceLabel.Text = display ? "Display" : "Game";
        if (manual && _gameExe.SelectedIndex < 0) FillApps(_current.GameExe);
    }

    void FillApps(string selected)
    {
        var items = GameDetector.RunningApps().Select(a => ($"{a.exe}  ·  {a.title}", (object)a.exe)).ToList();
        // Keep the saved game in the list even when it isn't running right now.
        if (!string.IsNullOrEmpty(selected) && !items.Any(i => string.Equals((string)i.Item2, selected, StringComparison.OrdinalIgnoreCase)))
            items.Insert(0, ($"{selected}  ·  not running", selected));
        var match = items.Select(i => (string)i.Item2).FirstOrDefault(v => string.Equals(v, selected, StringComparison.OrdinalIgnoreCase));
        _gameExe.SetItems(items, match);
    }

    void Commit()
    {
        var r = _current.Clone();
        r.BufferEnabled = _bufferOn.Checked;
        r.BufferSeconds = _bufferLen.Value;
        r.Height = _res.SelectedValue is int h ? h : _current.Height;
        r.Fps = _fps.SelectedValue is int f ? f : _current.Fps;
        r.Display = _display.SelectedValue is int d ? d : _current.Display;
        r.Capture = _modeAuto.IsSelected ? CaptureMode.GameAuto : _modeManual.IsSelected ? CaptureMode.GameManual : CaptureMode.Display;
        r.GameExe = _gameExe.SelectedValue as string ?? _current.GameExe;
        if (r.Capture == CaptureMode.GameManual && string.IsNullOrEmpty(r.GameExe))
        {
            MsDialog.Show(this, "ReplayBar", "Pick the game from the list first (start the game, then press the refresh button).", new[] { "OK" });
            return;
        }
        r.HotkeySave = _hkSave.Value;
        r.HotkeyRecord = _hkRecord.Value;
        r.HotkeyConfirm = _hkConfirm.Value;
        var hks = new[] { r.HotkeySave, r.HotkeyRecord, r.HotkeyConfirm }.Where(k => k != 0).ToList();
        if (hks.Count != hks.Distinct().Count())
        {
            MsDialog.Show(this, "ReplayBar", "Two actions use the same hotkey. Give each one its own.", new[] { "OK" });
            return;
        }
        r.OutputFolder = _folder.Box.Text.Trim();
        r.Normalize();
        Result = r;
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.DarkTitleBar(Handle);
        NativeMethods.ExcludeFromCapture(Handle);
    }

    void UpdateChip()
    {
        var game = _engine.GameTarget;
        if (_engine.State == RecState.Recording) _top.Chip.Set("Recording", Theme.Danger);
        else if (_engine.State == RecState.Paused) _top.Chip.Set("Paused", Theme.Warning);
        else if (_engine.LastError != null) _top.Chip.Set("Capture error", Theme.Danger);
        else if (_engine.PipelineRunning) _top.Chip.Set(_engine.GameMode && game != null ? $"Capturing {game.Name}" : "Buffering", Theme.Success);
        else if (_engine.GameMode) _top.Chip.Set("Waiting for game", Theme.Warning);
        else _top.Chip.Set("Idle", Theme.Muted);
        _top.PerformLayout();
        _top.Invalidate();
    }

    /// <summary>Shows a frame from the newest finished buffer segment: exactly what is being recorded.</summary>
    async Task UpdatePreviewAsync()
    {
        if (_previewBusy || IsDisposed) return;
        _previewBusy = true;
        try
        {
            var game = _engine.GameTarget;
            string status;
            if (!_engine.PipelineRunning)
            {
                status = _engine.LastError ?? (_engine.GameMode
                    ? "Waiting for the game. Nothing is captured right now. Switch to your game, then come back to see it here."
                    : "Capture is idle (replay buffer is off and nothing is recording).");
            }
            else
            {
                status = _engine.GameMode && game != null
                    ? $"Capturing {game.Name}  ·  {game.Region.Width}×{game.Region.Height}"
                    : "Capturing the whole display.";
            }
            _previewStatus.Text = status;

            string seg = _engine.LatestSegmentPath;
            if (seg == null || seg == _lastPreviewSeg) return;
            _lastPreviewSeg = seg;
            var r = await Task.Run(() => Ffmpeg.Run(
                $"-hide_banner -loglevel error -y -i \"{seg}\" -frames:v 1 -vf scale=640:-2 -q:v 4 \"{_previewFile}\"", 8000));
            if (r.exitCode != 0 || !File.Exists(_previewFile) || IsDisposed) return;
            Image img;
            using (var fs = new FileStream(_previewFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var tmp = Image.FromStream(fs))
                img = new Bitmap(tmp);
            var old = _preview.Image;
            _preview.Image = img;
            old?.Dispose();
        }
        catch (Exception ex) { Log.Write("Preview error: " + ex.Message); }
        finally { _previewBusy = false; }
    }
}
