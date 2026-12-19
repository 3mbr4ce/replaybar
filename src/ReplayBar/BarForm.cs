using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ReplayBar;

public sealed class BarForm : Form
{
    readonly AppSettings _settings;
    readonly CaptureEngine _engine;
    readonly ToolTip _tip = new() { ShowAlways = true, InitialDelay = 400 };
    readonly System.Windows.Forms.Timer _uiTimer = new() { Interval = 250 };
    readonly NotifyIcon _tray;
    readonly ContextMenuStrip _menu = new();

    BarButton _saveReplay, _rewind, _record, _confirm, _audio, _folder, _cog;
    TimerDisplay _timer;
    string _flash; Color _flashColor; DateTime _flashUntil;
    bool _saving, _blink;
    int _tick;
    SettingsForm _settingsForm;
    CaptureTarget _pendingTarget;
    int _pendingCount;

    const int HK_SAVE = 1, HK_RECORD = 2, HK_CONFIRM = 3;

    public BarForm(AppSettings settings, CaptureEngine engine)
    {
        _settings = settings;
        _engine = engine;

        Text = "ReplayBar";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(22, 22, 27);
        Opacity = 0.94;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        Icon = AppIcon.Get();

        BuildBar();

        _menu.Items.Add("Save replay", null, (_, _) => SaveReplay());
        _menu.Items.Add("Open output folder", null, (_, _) => OpenFolder());
        _menu.Items.Add("Settings…", null, (_, _) => OpenSettings());
        _menu.Items.Add("Open log", null, (_, _) => { try { Process.Start(new ProcessStartInfo(Log.FilePath) { UseShellExecute = true }); } catch { } });
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Exit", null, (_, _) => Close());
        ContextMenuStrip = _menu;

        _tray = new NotifyIcon { Icon = AppIcon.Get(), Text = "ReplayBar", Visible = true, ContextMenuStrip = _menu };
        _tray.DoubleClick += (_, _) => { Show(); ForceTopMost(); };

        _engine.Changed += () => { if (IsHandleCreated) BeginInvoke(new Action(RefreshUi)); };
        _uiTimer.Tick += (_, _) => OnTick();
        _uiTimer.Start();
    }

    // ----------------------------------------------------------------- layout

    void BuildBar()
    {
        float s = DeviceDpi / 96f;
        int H = (int)(46 * s), btn = (int)(40 * s), pad = (int)(4 * s);
        int bigSep = (int)(14 * s), smallSep = (int)(9 * s), timerW = (int)(76 * s);

        var items = new List<(Control c, int w)>();
        BarButton B(string tip, Action<Graphics, RectangleF, Color> icon, Action click)
        {
            var b = new BarButton { DrawIcon = icon };
            b.Click += (_, _) => click();
            _tip.SetToolTip(b, tip);
            return b;
        }

        _saveReplay = B("Save replay buffer (Ctrl+Shift+F9)", Icons.SaveReplay, SaveReplay);
        _timer = new TimerDisplay();
        _rewind = B("Restart recording: discard and record again", Icons.Rewind, RestartRecording);
        _record = B("Start / pause recording (Ctrl+Shift+F10)", (g, r, c) => DrawRecordIcon(g, r, c), ToggleRecord);
        _confirm = B("Stop recording and save MP4 (Ctrl+Shift+F11)", Icons.Check, ConfirmRecording);
        _audio = B("Toggle system audio", (g, r, c) => Icons.Speaker(g, r, c, _settings.RecordAudio), ToggleAudio);
        _folder = B("Open output folder", Icons.Folder, OpenFolder);
        _cog = B("Settings", Icons.Cog, OpenSettings);

        items.Add((_saveReplay, btn));
        items.Add((new BarSeparator { Big = true }, bigSep));
        items.Add((_timer, timerW));
        items.Add((_rewind, btn));
        items.Add((_record, btn));
        items.Add((new BarSeparator(), smallSep));
        items.Add((_confirm, btn));
        items.Add((new BarSeparator(), smallSep));
        items.Add((_audio, btn));
        items.Add((new BarSeparator { Big = true }, bigSep));
        items.Add((_folder, btn));
        items.Add((new BarSeparator(), smallSep));
        items.Add((_cog, btn));

        int x = pad + (int)(4 * s);
        foreach (var (c, w) in items)
        {
            bool isBtn = c is BarButton;
            int ch = isBtn ? btn : H - 2 * pad;
            c.Bounds = new Rectangle(x, (H - ch) / 2, w, ch);
            Controls.Add(c);
            x += w + (isBtn ? (int)(2 * s) : 0);
            if (c is not BarButton) c.MouseDown += DragMouseDown;
        }
        int W = x + pad + (int)(2 * s);
        ClientSize = new Size(W, H);
        MinimumSize = MaximumSize = Size;
        using (var path = BarButton.Rounded(new RectangleF(0, 0, W, H), H * 0.28f))
            Region = new Region(path);
        MouseDown += DragMouseDown;
    }

    void DrawRecordIcon(Graphics g, RectangleF r, Color c)
    {
        if (!_record.Enabled) { Icons.RecordDot(g, r, c, false); return; }
        switch (_engine.State)
        {
            case RecState.Recording:
                Icons.Pause(g, r, Icons.Red);
                break;
            case RecState.Paused:
                Icons.RecordDot(g, r, Icons.Red, true);
                break;
            default:
                Icons.RecordDot(g, r, Icons.Red, false);
                break;
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        var wa = Screen.PrimaryScreen.WorkingArea;
        var pos = new Point(_settings.BarX, _settings.BarY);
        if (_settings.BarX == int.MinValue || !Screen.AllScreens.Any(sc => sc.WorkingArea.IntersectsWith(new Rectangle(pos, Size))))
            pos = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (int)(12 * DeviceDpi / 96f));
        Location = pos;

        NativeMethods.ExcludeFromCapture(Handle);
        RegisterHotKey(Handle, HK_SAVE, MOD_CONTROL | MOD_SHIFT | MOD_NOREPEAT, (uint)Keys.F9);
        RegisterHotKey(Handle, HK_RECORD, MOD_CONTROL | MOD_SHIFT | MOD_NOREPEAT, (uint)Keys.F10);
        RegisterHotKey(Handle, HK_CONFIRM, MOD_CONTROL | MOD_SHIFT | MOD_NOREPEAT, (uint)Keys.F11);

        RefreshUi();
        _ = StartEngine();
    }

    async Task StartEngine()
    {
        Flash("STARTING", Icons.Fg, 30);
        await Task.Run(Ffmpeg.DetectEncoder);
        await _engine.EnsurePipelineAsync();
        _flashUntil = DateTime.MinValue;
        if (_engine.LastError != null) Flash("ERROR", Icons.Red, 5);
        RefreshUi();
    }

    // ----------------------------------------------------------------- actions

    async void SaveReplay()
    {
        if (_saving || _settings.BufferSeconds <= 0) return;
        _saving = true; RefreshUi();
        Flash("SAVING", Icons.Amber, 30);
        try
        {
            var path = await _engine.SaveReplayAsync(_settings.RecordAudio);
            Flash("SAVED", Icons.Green, 2.5);
            _tray.ShowBalloonTip(2000, "Replay saved", Path.GetFileName(path), ToolTipIcon.None);
        }
        catch (Exception ex)
        {
            Log.Write("Replay save error: " + ex);
            Flash("FAILED", Icons.Red, 3);
            _tray.ShowBalloonTip(4000, "Replay not saved", ex.Message, ToolTipIcon.Warning);
        }
        finally { _saving = false; RefreshUi(); }
    }

    async void ToggleRecord()
    {
        try { await _engine.ToggleRecordAsync(); }
        catch (Exception ex) { Log.Write("Record error: " + ex); }
        RefreshUi();
    }

    async void RestartRecording()
    {
        if (_engine.State == RecState.Idle) return;
        try { await _engine.RestartRecordingAsync(); }
        catch (Exception ex) { Log.Write("Restart error: " + ex); }
        Flash("RESTART", Icons.Amber, 1);
        RefreshUi();
    }

    async void ConfirmRecording()
    {
        if (_engine.State == RecState.Idle || _saving) return;
        _saving = true; RefreshUi();
        Flash("SAVING", Icons.Amber, 30);
        try
        {
            var path = await _engine.ConfirmRecordingAsync(_settings.RecordAudio);
            Flash("SAVED", Icons.Green, 2.5);
            if (path != null) _tray.ShowBalloonTip(2000, "Recording saved", Path.GetFileName(path), ToolTipIcon.None);
        }
        catch (Exception ex)
        {
            Log.Write("Recording save error: " + ex);
            Flash("FAILED", Icons.Red, 3);
            _tray.ShowBalloonTip(4000, "Recording not saved", ex.Message, ToolTipIcon.Warning);
        }
        finally { _saving = false; RefreshUi(); }
    }

    void ToggleAudio()
    {
        _settings.RecordAudio = !_settings.RecordAudio;
        _settings.Save();
        Flash(_settings.RecordAudio ? "AUDIO ON" : "MUTED", Icons.Fg, 1.2);
        RefreshUi();
    }

    void OpenFolder()
    {
        try
        {
            Directory.CreateDirectory(_settings.OutputFolder);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_settings.OutputFolder}\"") { UseShellExecute = true });
        }
        catch (Exception ex) { Log.Write("Open folder failed: " + ex.Message); }
    }

    void OpenSettings()
    {
        if (_settingsForm != null && !_settingsForm.IsDisposed) { _settingsForm.Activate(); return; }
        _settingsForm = new SettingsForm(_settings, _engine);
        _settingsForm.FormClosed += async (_, _) =>
        {
            if (_settingsForm.DialogResult == DialogResult.OK)
            {
                var n = _settingsForm.Result;
                _settings.BufferSeconds = n.BufferSeconds;
                _settings.Height = n.Height;
                _settings.Fps = n.Fps;
                _settings.Display = n.Display;
                _settings.Capture = n.Capture;
                _settings.GameExe = n.GameExe;
                _settings.OutputFolder = n.OutputFolder;
                _settings.Normalize();
                _settings.Save();
                RefreshUi();
                await _engine.ApplySettingsAsync(_settings);
                RefreshUi();
            }
            _settingsForm = null;
        };
        _settingsForm.Show();
        _settingsForm.Activate();
    }

    // ----------------------------------------------------------------- UI state

    void Flash(string text, Color c, double seconds)
    {
        _flash = text; _flashColor = c; _flashUntil = DateTime.UtcNow.AddSeconds(seconds);
        RefreshUi();
    }

    void OnTick()
    {
        _tick++;
        _blink = (_tick / 2) % 2 == 0;
        if (_tick % 4 == 0) ForceTopMost();
        if (_tick % 2 == 0) TrackGame();
        RefreshUi();
    }

    /// <summary>Game modes: follow the active game; a change must hold for two checks (~1 s)
    /// so a quick alt-tab flicker doesn't restart capture.</summary>
    async void TrackGame()
    {
        if (_settings.Capture == CaptureMode.Display) return;
        CaptureTarget t;
        try { t = GameDetector.Detect(_settings); }
        catch (Exception ex) { Log.Write("Game detection error: " + ex.Message); return; }
        if (t == _engine.GameTarget) { _pendingCount = 0; return; }
        if (t == _pendingTarget) _pendingCount++;
        else { _pendingTarget = t; _pendingCount = 1; }
        if (_pendingCount < 2) return;
        _pendingCount = 0;
        try { await _engine.SetGameTargetAsync(t); }
        catch (Exception ex) { Log.Write("Game target error: " + ex.Message); }
        RefreshUi();
    }

    void RefreshUi()
    {
        var st = _engine.State;
        bool hasBuffer = _settings.BufferSeconds > 0;
        _saveReplay.Enabled = hasBuffer && !_saving && (_engine.PipelineRunning || _engine.BufferHasData);
        _rewind.Enabled = st != RecState.Idle && !_saving;
        _record.Enabled = !_saving;
        _confirm.Enabled = st != RecState.Idle && !_saving;
        _confirm.IconColor = Icons.Green;
        _audio.Highlight = _settings.RecordAudio;
        _audio.IconColor = _settings.RecordAudio ? Icons.Fg : Color.FromArgb(150, 150, 160);
        _tip.SetToolTip(_saveReplay, hasBuffer ? $"Save last {_settings.BufferSeconds} s (Ctrl+Shift+F9)" : "Replay buffer is off (set it in Settings)");
        _tip.SetToolTip(_audio, _settings.RecordAudio ? "System audio: ON (click to mute)" : "System audio: OFF (click to record audio)");
        _tip.SetToolTip(_record, st == RecState.Recording ? "Pause recording (Ctrl+Shift+F10)" : st == RecState.Paused ? "Resume recording (Ctrl+Shift+F10)" : "Start recording (Ctrl+Shift+F10)");

        var el = _engine.RecordingElapsed;
        string time = el.TotalHours >= 1 ? el.ToString(@"h\:mm\:ss") : el.ToString(@"mm\:ss");
        string sub = st switch
        {
            RecState.Recording => "● REC",
            RecState.Paused => "PAUSED",
            _ => !hasBuffer ? "buffer off"
                : _engine.GameMode && _engine.GameTarget == null ? "no game"
                : _engine.PipelineRunning ? $"buffer {_settings.BufferSeconds}s" : "buffer starting",
        };
        if (st == RecState.Recording && _engine.GameMode && _engine.GameTarget == null) sub = "no game";
        var game = _engine.GameTarget;
        _tip.SetToolTip(_timer, _engine.GameMode
            ? (game != null ? $"Capturing {game.Name}" : "Game-only mode: waiting for a game")
            : "Capturing the whole display");
        if (_engine.LastError != null && st == RecState.Idle) sub = "capture error";

        if (DateTime.UtcNow < _flashUntil)
            _timer.Set(_flash, _flashColor, sub);
        else if (st == RecState.Recording)
            _timer.Set(time, _blink ? Icons.Red : Color.FromArgb(255, 120, 120), sub);
        else if (st == RecState.Paused)
            _timer.Set(time, Icons.Amber, sub);
        else
            _timer.Set(time, Icons.Fg, sub);

        foreach (Control c in Controls) c.Invalidate();
    }

    // ----------------------------------------------------------------- window behaviour

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override bool ShowWithoutActivation => true;

    void ForceTopMost()
    {
        if (!IsHandleCreated || !Visible) return;
        SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
    }

    void DragMouseDown(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture();
        SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
        _settings.BarX = Left; _settings.BarY = Top;
        _settings.Save();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_MOUSEACTIVATE)
        {
            m.Result = (IntPtr)MA_NOACTIVATE;
            return;
        }
        if (m.Msg == WM_HOTKEY)
        {
            switch (m.WParam.ToInt32())
            {
                case HK_SAVE: SaveReplay(); break;
                case HK_RECORD: ToggleRecord(); break;
                case HK_CONFIRM: ConfirmRecording(); break;
            }
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_engine.State != RecState.Idle && e.CloseReason == CloseReason.UserClosing)
        {
            var r = MessageBox.Show(this, "A recording is in progress and has not been saved. Exit anyway?",
                "ReplayBar", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r != DialogResult.Yes) { e.Cancel = true; return; }
        }
        _settings.BarX = Left; _settings.BarY = Top;
        _settings.Save();
        UnregisterHotKey(Handle, HK_SAVE);
        UnregisterHotKey(Handle, HK_RECORD);
        UnregisterHotKey(Handle, HK_CONFIRM);
        _uiTimer.Stop();
        _tray.Visible = false;
        _tray.Dispose();
        base.OnFormClosing(e);
    }

    const int WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
    const int WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3, WM_HOTKEY = 0x312;
    const int WM_NCLBUTTONDOWN = 0xA1, HTCAPTION = 2;
    const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;
    const uint MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_NOREPEAT = 0x4000;
    static readonly IntPtr HWND_TOPMOST = new(-1);

    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
}
