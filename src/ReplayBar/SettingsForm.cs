namespace ReplayBar;

public sealed class SettingsForm : Form
{
    readonly CaptureEngine _engine;
    readonly NumericUpDown _buffer;
    readonly TrackBar _bufferSlider;
    readonly ComboBox _res, _fps, _display, _gameExe;
    readonly RadioButton _modeDisplay, _modeAuto, _modeManual;
    readonly TextBox _folder;
    readonly PictureBox _preview;
    readonly Label _previewStatus;
    readonly System.Windows.Forms.Timer _previewTimer = new() { Interval = 1000 };
    readonly string _previewFile = Path.Combine(Path.GetTempPath(), $"replaybar_preview_{Environment.ProcessId}.jpg");
    string _lastPreviewSeg;
    bool _previewBusy;

    static readonly Color Dim = Color.FromArgb(150, 150, 160);

    public AppSettings Result { get; private set; }

    public SettingsForm(AppSettings current, CaptureEngine engine)
    {
        _engine = engine;
        bool recording = engine.State != RecState.Idle;

        Text = "ReplayBar Settings";
        Icon = AppIcon.Get();
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        Font = new Font("Segoe UI", 9f);
        BackColor = Color.FromArgb(32, 32, 38);
        ForeColor = Color.FromArgb(235, 235, 240);
        Padding = new Padding(14);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var grid = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, Dock = DockStyle.Fill };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        int row = 0;

        Label L(string t) => new() { Text = t, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 12, 8) };
        Label Hint(string t) => new() { Text = t, AutoSize = true, ForeColor = Dim, Margin = new Padding(3, 0, 0, 8), MaximumSize = new Size(380, 0) };
        void Span(Control c, int r, int col = 1, int span = 2) { grid.Controls.Add(c, col, r); grid.SetColumnSpan(c, span); }

        // ---- Replay buffer length
        _buffer = new NumericUpDown { Minimum = 0, Maximum = 300, Value = current.BufferSeconds, Width = 70, Anchor = AnchorStyles.Left };
        _bufferSlider = new TrackBar { Minimum = 0, Maximum = 300, TickFrequency = 30, SmallChange = 5, LargeChange = 30, Value = current.BufferSeconds, Dock = DockStyle.Fill, AutoSize = false, Height = 32 };
        _buffer.ValueChanged += (_, _) => { if (_bufferSlider.Value != (int)_buffer.Value) _bufferSlider.Value = (int)_buffer.Value; };
        _bufferSlider.ValueChanged += (_, _) => { if (_buffer.Value != _bufferSlider.Value) _buffer.Value = _bufferSlider.Value; };
        grid.Controls.Add(L("Replay buffer (seconds)"), 0, row);
        grid.Controls.Add(_bufferSlider, 1, row);
        grid.Controls.Add(_buffer, 2, row++);
        Span(Hint("0 turns the replay buffer off."), row++);

        // ---- Resolution / fps
        _res = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120, Anchor = AnchorStyles.Left };
        foreach (var h in AppSettings.Heights) _res.Items.Add($"{h}p");
        _res.SelectedIndex = Array.IndexOf(AppSettings.Heights, current.Height);
        grid.Controls.Add(L("Resolution"), 0, row);
        grid.Controls.Add(_res, 1, row++);

        _fps = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120, Anchor = AnchorStyles.Left };
        foreach (var f in AppSettings.FpsOptions) _fps.Items.Add($"{f} fps");
        _fps.SelectedIndex = Array.IndexOf(AppSettings.FpsOptions, current.Fps);
        grid.Controls.Add(L("Frame rate"), 0, row);
        grid.Controls.Add(_fps, 1, row++);

        // ---- Capture source
        grid.Controls.Add(L("Capture"), 0, row);
        _modeDisplay = new RadioButton { Text = "Whole display", AutoSize = true, Margin = new Padding(3, 8, 3, 2) };
        _modeAuto = new RadioButton { Text = "Game only: detect fullscreen game automatically", AutoSize = true, Margin = new Padding(3, 2, 3, 2) };
        _modeManual = new RadioButton { Text = "Game only: pick the game's exe", AutoSize = true, Margin = new Padding(3, 2, 3, 2) };
        var modes = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        modes.Controls.AddRange(new Control[] { _modeDisplay, _modeAuto, _modeManual });
        Span(modes, row++);
        (current.Capture switch { CaptureMode.GameAuto => _modeAuto, CaptureMode.GameManual => _modeManual, _ => _modeDisplay }).Checked = true;

        _display = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280, Anchor = AnchorStyles.Left };
        var screens = Screen.AllScreens;
        for (int i = 0; i < screens.Length; i++)
            _display.Items.Add($"Display {i + 1}  ({screens[i].Bounds.Width}×{screens[i].Bounds.Height}{(screens[i].Primary ? ", main" : "")})");
        _display.SelectedIndex = Math.Min(current.Display, screens.Length - 1);
        grid.Controls.Add(L("Display"), 0, row);
        grid.Controls.Add(_display, 1, row++);

        _gameExe = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Dock = DockStyle.Fill };
        var refresh = new Button { Text = "↻", Width = 34, FlatStyle = FlatStyle.Flat, Anchor = AnchorStyles.Left };
        new ToolTip().SetToolTip(refresh, "Refresh the list of running apps");
        refresh.Click += (_, _) => FillApps(_gameExe.Text);
        grid.Controls.Add(L("Game exe"), 0, row);
        grid.Controls.Add(_gameExe, 1, row);
        grid.Controls.Add(refresh, 2, row++);
        FillApps(current.GameExe);
        var modeHint = Hint("");
        Span(modeHint, row++);

        void UpdateMode()
        {
            _display.Enabled = _modeDisplay.Checked && !recording;
            _gameExe.Enabled = refresh.Enabled = _modeManual.Checked && !recording;
            modeHint.Text = _modeDisplay.Checked
                ? "Records everything on the chosen display."
                : _modeAuto.Checked
                    ? "Records only while a fullscreen (or borderless) game is the active window. Alt-tab pauses it."
                    : "Records only that game's window while it is the active window. Alt-tab pauses it.";
        }
        foreach (var rb in new[] { _modeDisplay, _modeAuto, _modeManual }) rb.CheckedChanged += (_, _) => UpdateMode();
        UpdateMode();

        // ---- Output folder
        _folder = new TextBox { Text = current.OutputFolder, Dock = DockStyle.Fill };
        var browse = new Button { Text = "…", Width = 34, FlatStyle = FlatStyle.Flat, Anchor = AnchorStyles.Left };
        browse.Click += (_, _) =>
        {
            using var d = new FolderBrowserDialog { SelectedPath = _folder.Text, UseDescriptionForTitle = true, Description = "Where to save MP4 files" };
            if (d.ShowDialog(this) == DialogResult.OK) _folder.Text = d.SelectedPath;
        };
        grid.Controls.Add(L("Output folder"), 0, row);
        grid.Controls.Add(_folder, 1, row);
        grid.Controls.Add(browse, 2, row++);

        // ---- Live preview
        grid.Controls.Add(L("Live preview"), 0, row);
        _preview = new PictureBox
        {
            Size = new Size(320, 180),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Black,
            Margin = new Padding(3, 8, 3, 2),
        };
        Span(_preview, row++);
        _previewStatus = Hint("");
        Span(_previewStatus, row++);

        var info = new Label
        {
            AutoSize = true,
            ForeColor = Dim,
            Margin = new Padding(0, 10, 0, 4),
            Text = $"Encoder: {Ffmpeg.EncoderDisplayName}   ·   Files are saved as MP4 (H.264 + AAC)." +
                   (recording ? "\nResolution, frame rate and capture source can't change while recording." : ""),
        };
        grid.Controls.Add(info, 0, row);
        grid.SetColumnSpan(info, 3);
        row++;

        if (recording)
            _res.Enabled = _fps.Enabled = _modeDisplay.Enabled = _modeAuto.Enabled = _modeManual.Enabled = false;

        var ok = new Button { Text = "Save", DialogResult = DialogResult.OK, Width = 90, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(60, 120, 220) };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 90, FlatStyle = FlatStyle.Flat };
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 12, 0, 0) };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        grid.Controls.Add(buttons, 0, row);
        grid.SetColumnSpan(buttons, 3);

        Controls.Add(grid);
        AcceptButton = ok;
        CancelButton = cancel;

        ok.Click += (_, _) =>
        {
            var r = current.Clone();
            r.BufferSeconds = (int)_buffer.Value;
            r.Height = AppSettings.Heights[Math.Max(0, _res.SelectedIndex)];
            r.Fps = AppSettings.FpsOptions[Math.Max(0, _fps.SelectedIndex)];
            r.Display = Math.Max(0, _display.SelectedIndex);
            r.Capture = _modeAuto.Checked ? CaptureMode.GameAuto : _modeManual.Checked ? CaptureMode.GameManual : CaptureMode.Display;
            r.GameExe = ExeFromItem(_gameExe.Text);
            r.OutputFolder = _folder.Text.Trim();
            r.Normalize();
            Result = r;
            DialogResult = DialogResult.OK;
            Close();
        };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        _previewTimer.Tick += async (_, _) => await UpdatePreviewAsync();
        Shown += async (_, _) => { _previewTimer.Start(); await UpdatePreviewAsync(); };
        FormClosed += (_, _) =>
        {
            _previewTimer.Stop();
            _preview.Image?.Dispose();
            try { File.Delete(_previewFile); } catch { }
        };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.ExcludeFromCapture(Handle);
    }

    void FillApps(string selected)
    {
        _gameExe.Items.Clear();
        foreach (var (exe, title) in GameDetector.RunningApps())
            _gameExe.Items.Add($"{exe}  —  {title}");
        _gameExe.Text = selected ?? "";
        for (int i = 0; i < _gameExe.Items.Count; i++)
            if (ExeFromItem((string)_gameExe.Items[i]).Equals(selected, StringComparison.OrdinalIgnoreCase))
            {
                _gameExe.SelectedIndex = i;
                break;
            }
    }

    static string ExeFromItem(string item)
    {
        item = (item ?? "").Trim();
        int dash = item.IndexOf("  —  ", StringComparison.Ordinal);
        if (dash >= 0) item = item[..dash];
        item = item.Trim();
        if (item.Length > 0 && !item.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) item += ".exe";
        return item;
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
                status = _engine.GameMode
                    ? "Waiting for the game: nothing is being captured right now. Switch to your game and come back to see it here."
                    : "Capture is idle (replay buffer is off and nothing is recording).";
                if (_engine.LastError != null) status = _engine.LastError;
            }
            else
            {
                status = _engine.GameMode && game != null
                    ? $"Capturing {game.Name}  ({game.Region.Width}×{game.Region.Height})"
                    : "Capturing the whole display.";
            }
            status += "\nThe preview shows the saved settings; press Save to apply changes.";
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
