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
    readonly ContextMenuStrip _menu;
    readonly ToastForm _toast = new();
    ToolStripMenuItem _miShow, _miRecord, _miConfirm, _miRestart, _miAudio, _miPin;

    BarButton _saveReplay, _restart, _record, _confirm, _audio, _folder, _gallery, _cog, _toTray, _pin, _close;
    TimerDisplay _timer;
    string _flash; Color _flashColor; DateTime _flashUntil;
    bool _saving, _blink, _exiting, _trayHintShown;
    int _tick;
    SettingsForm _settingsForm;
    GalleryForm _galleryForm;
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
        TopMost = settings.BarOnTop;
        StartPosition = FormStartPosition.Manual;
        BackColor = Theme.Surface;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        Icon = AppIcon.Get();

        BuildBar();
        MouseDown += DragMouseDown;

        _menu = DarkMenuRenderer.Menu();
        _miShow = new ToolStripMenuItem("Hide to tray", null, (_, _) => ToggleVisible());
        _menu.Items.Add(_miShow);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Save replay", null, (_, _) => SaveReplay());
        _miRecord = new ToolStripMenuItem("Start recording", null, (_, _) => ToggleRecord());
        _menu.Items.Add(_miRecord);
        _miConfirm = new ToolStripMenuItem("Stop and save recording", null, (_, _) => ConfirmRecording());
        _menu.Items.Add(_miConfirm);
        _miRestart = new ToolStripMenuItem("Restart recording", null, (_, _) => RestartRecording());
        _menu.Items.Add(_miRestart);
        _miAudio = new ToolStripMenuItem("System audio", null, (_, _) => ToggleAudio());
        _menu.Items.Add(_miAudio);
        _miPin = new ToolStripMenuItem("Keep bar on top", null, (_, _) => TogglePin());
        _menu.Items.Add(_miPin);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add("Gallery", null, (_, _) => OpenGallery());
        _menu.Items.Add("Open output folder", null, (_, _) => OpenFolder());
        _menu.Items.Add("Settings", null, (_, _) => OpenSettings());
        _menu.Items.Add("Open log", null, (_, _) => { try { Process.Start(new ProcessStartInfo(Log.FilePath) { UseShellExecute = true }); } catch { } });
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(new ToolStripMenuItem("Exit ReplayBar", null, (_, _) => ExitApp()) { Tag = "danger" });
        _menu.Opening += (_, _) =>
        {
            _miShow.Text = Visible ? "Hide to tray" : "Show bar";
            _miRecord.Text = _engine.State switch { RecState.Recording => "Pause recording", RecState.Paused => "Resume recording", _ => "Start recording" };
            _miConfirm.Enabled = _miRestart.Enabled = _engine.State != RecState.Idle;
            _miPin.Text = _settings.BarOnTop ? "Keep bar on top: on (turn off)" : "Keep bar on top: off (turn on)";
            _miAudio.Text = _settings.RecordAudio ? "System audio: on (turn off)" : "System audio: off (turn on)";
        };
        ContextMenuStrip = _menu;

        _tray = new NotifyIcon { Icon = AppIcon.Get(), Text = "ReplayBar", Visible = true, ContextMenuStrip = _menu };
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ToggleVisible(); };

        _engine.Changed += () => { if (IsHandleCreated) BeginInvoke(new Action(RefreshUi)); };
        _uiTimer.Tick += (_, _) => OnTick();
        _uiTimer.Start();
    }

    // ----------------------------------------------------------------- layout

    Dictionary<string, Control> _items;
    List<string> _builtLayout;
    bool _builtVertical;

    void CreateItems()
    {
        BarButton B(string tip, Action<Graphics, RectangleF, Color> icon, Action click)
        {
            var b = new BarButton { DrawIcon = icon };
            b.Click += (_, _) => click();
            _tip.SetToolTip(b, tip);
            return b;
        }

        _saveReplay = B("Save replay", Icons.SaveReplay, SaveReplay);
        _timer = new TimerDisplay();
        _timer.MouseDown += DragMouseDown;
        _restart = B("Restart recording: discard and record again", Icons.Restart, RestartRecording);
        _record = B("Start recording", DrawRecordIcon, ToggleRecord);
        _confirm = B("Stop recording and save MP4", Icons.Check, ConfirmRecording);
        _audio = B("Toggle system audio", (g, r, c) => Icons.Speaker(g, r, c, _settings.RecordAudio), ToggleAudio);
        _folder = B("Open output folder", Icons.Folder, OpenFolder);
        _gallery = B("Gallery", Icons.Gallery, OpenGallery);
        _cog = B("Settings", Icons.Cog, OpenSettings);
        _toTray = B("Minimize to tray", Icons.ToTray, () => ToggleVisible());
        _pin = B("Keep bar on top", (g, r, c) => Icons.Pin(g, r, c, _settings.BarOnTop), TogglePin);
        _close = B("Exit ReplayBar", Icons.Close, ExitApp);
        _close.DangerHover = true;
        _items = new Dictionary<string, Control>
        {
            ["save"] = _saveReplay, ["timer"] = _timer, ["restart"] = _restart, ["record"] = _record,
            ["confirm"] = _confirm, ["audio"] = _audio, ["folder"] = _folder, ["gallery"] = _gallery,
            ["settings"] = _cog, ["tray"] = _toTray, ["pin"] = _pin, ["close"] = _close,
        };
    }

    /// <summary>(Re)builds the bar from the layout in settings. Keeps the bar's center where it was.</summary>
    void BuildBar()
    {
        if (_items == null) CreateItems();
        var layout = _settings.BarItems.ToList();
        bool vertical = _settings.BarVertical;
        if (_builtLayout != null && _builtVertical == vertical && _builtLayout.SequenceEqual(layout)) return;

        var oldCenter = IsHandleCreated ? new Point(Left + Width / 2, Top + Height / 2) : (Point?)null;
        SuspendLayout();
        foreach (Control c in Controls.Cast<Control>().ToList())
        {
            Controls.Remove(c);
            if (c is BarSeparator) c.Dispose();
        }
        float s = DeviceDpi / 96f;
        var (rects, size) = BarGeometry.Layout(layout, vertical, s);
        for (int i = 0; i < layout.Count; i++)
        {
            Control c = BarGeometry.IsSep(layout[i]) ? new BarSeparator { Big = layout[i] == BarGeometry.Big } : _items[layout[i]];
            if (c is BarSeparator) c.MouseDown += DragMouseDown;
            c.Bounds = rects[i];
            Controls.Add(c);
        }
        MinimumSize = MaximumSize = Size.Empty;
        ClientSize = size;
        MinimumSize = MaximumSize = Size;
        using (var path = Theme.Round(new RectangleF(0, 0, size.Width, size.Height), 8 * s))
            Region = new Region(path);
        ResumeLayout();
        _builtLayout = layout;
        _builtVertical = vertical;

        if (oldCenter is Point c0)
        {
            var wa = Screen.FromPoint(c0).WorkingArea;
            Location = new Point(Math.Clamp(c0.X - Width / 2, wa.Left, wa.Right - Width), Math.Clamp(c0.Y - Height / 2, wa.Top, wa.Bottom - Height));
            _settings.BarX = Left; _settings.BarY = Top;
        }
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Hq(g);
        g.Clear(Theme.Surface);
        float s = DeviceDpi / 96f;
        Theme.DrawRound(g, Theme.Border, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 8 * s);
    }

    void DrawRecordIcon(Graphics g, RectangleF r, Color c)
    {
        bool en = _record.Enabled;
        Color red = en ? Theme.Danger : Theme.Disabled(Theme.Danger);
        switch (_engine.State)
        {
            case RecState.Recording: Icons.Pause(g, r, red); break;
            case RecState.Paused: Icons.RecordDot(g, r, red, true); break;
            default: Icons.RecordDot(g, r, red, false); break;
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
        RegisterHotkeys(showErrors: true);
        RefreshUi();
        _ = StartEngine();
    }

    async Task StartEngine()
    {
        Flash("Starting", Theme.Muted, 30);
        await Task.Run(Ffmpeg.DetectEncoder);
        await _engine.EnsurePipelineAsync();
        _flashUntil = DateTime.MinValue;
        if (_engine.LastError != null) Toast("Capture could not start", "Right-click the bar, then Open log", true);
        RefreshUi();
    }

    // ----------------------------------------------------------------- hotkeys

    void RegisterHotkeys(bool showErrors)
    {
        UnregisterHotKey(Handle, HK_SAVE);
        UnregisterHotKey(Handle, HK_RECORD);
        UnregisterHotKey(Handle, HK_CONFIRM);
        var failed = new List<string>();
        foreach (var (id, k) in new[] { (HK_SAVE, _settings.HotkeySave), (HK_RECORD, _settings.HotkeyRecord), (HK_CONFIRM, _settings.HotkeyConfirm) })
        {
            if (k == 0) continue;
            var keys = (Keys)k;
            uint mods = MOD_NOREPEAT;
            if (keys.HasFlag(Keys.Control)) mods |= MOD_CONTROL;
            if (keys.HasFlag(Keys.Shift)) mods |= MOD_SHIFT;
            if (keys.HasFlag(Keys.Alt)) mods |= MOD_ALT;
            if (!RegisterHotKey(Handle, id, mods, (uint)(keys & Keys.KeyCode)))
                failed.Add(AppSettings.HotkeyText(k));
        }
        if (failed.Count > 0)
        {
            Log.Write("Hotkeys in use by another app: " + string.Join(", ", failed));
            if (showErrors) Toast("Hotkey already in use", string.Join(", ", failed) + " is taken by another app. Pick another in Settings.", true, 5000);
        }
    }

    // ----------------------------------------------------------------- actions

    async void SaveReplay()
    {
        if (_saving) return;
        if (_settings.EffectiveBufferSeconds <= 0) { Toast("Replay buffer is off", "Turn it on in Settings", true); return; }
        _saving = true; RefreshUi();
        Flash("Saving", Theme.Warning, 30);
        try
        {
            var path = await _engine.SaveReplayAsync(_settings.RecordAudio);
            Flash("Saved", Theme.Success, 2);
            Toast("Replay saved", Path.GetFileName(path));
            _galleryForm?.Reload();
        }
        catch (Exception ex)
        {
            Log.Write("Replay save error: " + ex);
            Flash("Failed", Theme.Danger, 3);
            Toast("Replay not saved", ex.Message, true);
        }
        finally { _saving = false; RefreshUi(); }
    }

    async void ToggleRecord()
    {
        var before = _engine.State;
        try { await _engine.ToggleRecordAsync(); }
        catch (Exception ex) { Log.Write("Record error: " + ex); }
        if (before == RecState.Idle && _engine.GameMode && _engine.GameTarget == null)
            Toast("Recording started", "Waiting for your game: nothing is captured until it is active");
        RefreshUi();
    }

    async void RestartRecording()
    {
        if (_engine.State == RecState.Idle) return;
        try { await _engine.RestartRecordingAsync(); }
        catch (Exception ex) { Log.Write("Restart error: " + ex); }
        Toast("Recording restarted", "");
        RefreshUi();
    }

    async void ConfirmRecording()
    {
        if (_engine.State == RecState.Idle || _saving) return;
        await SaveRecordingCore();
    }

    async Task SaveRecordingCore()
    {
        _saving = true; RefreshUi();
        Flash("Saving", Theme.Warning, 30);
        try
        {
            var path = await _engine.ConfirmRecordingAsync(_settings.RecordAudio);
            Flash("Saved", Theme.Success, 2);
            if (path != null) Toast("Recording saved", Path.GetFileName(path));
            _galleryForm?.Reload();
        }
        catch (Exception ex)
        {
            Log.Write("Recording save error: " + ex);
            Flash("Failed", Theme.Danger, 3);
            Toast("Recording not saved", ex.Message, true);
        }
        finally { _saving = false; RefreshUi(); }
    }

    void TogglePin()
    {
        _settings.BarOnTop = !_settings.BarOnTop;
        _settings.Save();
        ApplyOnTop();
        Toast(_settings.BarOnTop ? "Bar stays on top" : "Bar no longer on top", _settings.BarOnTop ? "" : "Other windows can cover it now");
        RefreshUi();
    }

    void ApplyOnTop()
    {
        TopMost = _settings.BarOnTop;
        if (IsHandleCreated)
            SetWindowPos(Handle, _settings.BarOnTop ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    void ToggleAudio()
    {
        _settings.RecordAudio = !_settings.RecordAudio;
        _settings.Save();
        Toast(_settings.RecordAudio ? "System audio on" : "System audio off", "");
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

    void OpenGallery()
    {
        if (_galleryForm != null && !_galleryForm.IsDisposed)
        {
            if (_galleryForm.WindowState == FormWindowState.Minimized) _galleryForm.WindowState = FormWindowState.Normal;
            _galleryForm.Activate();
            return;
        }
        _galleryForm = new GalleryForm(_settings);
        _galleryForm.FormClosed += (_, _) => _galleryForm = null;
        _galleryForm.Show();
        _galleryForm.Activate();
    }

    void OpenSettings()
    {
        if (_settingsForm != null && !_settingsForm.IsDisposed) { _settingsForm.Activate(); return; }
        _settingsForm = new SettingsForm(_settings, _engine);
        // Free the global hotkeys while Settings is open so the hotkey boxes can capture them.
        UnregisterHotKey(Handle, HK_SAVE);
        UnregisterHotKey(Handle, HK_RECORD);
        UnregisterHotKey(Handle, HK_CONFIRM);
        _settingsForm.FormClosed += async (_, _) =>
        {
            var form = _settingsForm;
            _settingsForm = null;
            if (form == null || form.DialogResult != DialogResult.OK || form.Result == null)
            {
                RegisterHotkeys(showErrors: false);
                return;
            }
            await ApplySettings(form.Result);
        };
        _settingsForm.Show();
        _settingsForm.Activate();
    }

    async Task ApplySettings(AppSettings n)
    {
        if (_engine.State != RecState.Idle && n.CaptureDiffers(_settings))
        {
            int choice = MsDialog.Show(this, "ReplayBar",
                "Changing resolution, frame rate or capture source ends the current recording. What should happen to it?",
                new[] { "Cancel", "Discard recording", "Save recording" }, primary: 2, danger: 1);
            if (choice is -1 or 0) { RegisterHotkeys(showErrors: false); return; }
            if (choice == 2) await SaveRecordingCore();
            else await _engine.DiscardRecordingAsync();
        }
        _settings.BufferEnabled = n.BufferEnabled;
        _settings.BufferSeconds = n.BufferSeconds;
        _settings.Height = n.Height;
        _settings.Fps = n.Fps;
        _settings.Display = n.Display;
        _settings.Capture = n.Capture;
        _settings.GameExe = n.GameExe;
        _settings.OutputFolder = n.OutputFolder;
        _settings.HotkeySave = n.HotkeySave;
        _settings.HotkeyRecord = n.HotkeyRecord;
        _settings.HotkeyConfirm = n.HotkeyConfirm;
        _settings.BarItems = n.BarItems.ToList();
        _settings.BarVertical = n.BarVertical;
        _settings.BarOnTop = n.BarOnTop;
        ApplyOnTop();
        _settings.Normalize();
        BuildBar();
        _settings.Save();
        RegisterHotkeys(showErrors: true);
        RefreshUi();
        await _engine.ApplySettingsAsync(_settings);
        _galleryForm?.Reload();
        RefreshUi();
    }

    void ToggleVisible()
    {
        if (Visible)
        {
            _toast.Hide();
            Hide();
            if (!_trayHintShown)
            {
                _trayHintShown = true;
                _tray.ShowBalloonTip(2500, "ReplayBar is still running", "Click the tray icon to bring the bar back. Hotkeys keep working.", ToolTipIcon.None);
            }
        }
        else
        {
            Show();
            ForceTopMost();
        }
    }

    void ExitApp()
    {
        if (_engine.State != RecState.Idle)
        {
            if (!Visible) Show();
            int c = MsDialog.Show(this, "ReplayBar", "A recording is in progress and has not been saved. Exit anyway?",
                new[] { "Cancel", "Exit without saving" }, primary: -1, danger: 1);
            if (c != 1) return;
        }
        _exiting = true;
        Close();
    }

    // ----------------------------------------------------------------- UI state

    void Toast(string title, string text, bool error = false, int ms = 2600)
    {
        if (Visible) _toast.ShowUnder(this, title, text, error, ms);
        else _tray.ShowBalloonTip(ms, title, string.IsNullOrEmpty(text) ? " " : text, error ? ToolTipIcon.Warning : ToolTipIcon.None);
    }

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
        int buf = _settings.EffectiveBufferSeconds;
        bool hasBuffer = buf > 0;
        _saveReplay.Enabled = hasBuffer && !_saving && (_engine.PipelineRunning || _engine.BufferHasData);
        _restart.Enabled = st != RecState.Idle && !_saving;
        _record.Enabled = !_saving;
        _confirm.Enabled = st != RecState.Idle && !_saving;
        _confirm.IconColor = Theme.Success;
        _audio.Highlight = _settings.RecordAudio;
        _audio.IconColor = _settings.RecordAudio ? Theme.Text : Theme.Muted;
        _pin.Highlight = _settings.BarOnTop;
        _pin.IconColor = _settings.BarOnTop ? Theme.Text : Theme.Muted;
        _tip.SetToolTip(_pin, _settings.BarOnTop ? "Bar stays on top of all windows (click to unpin)" : "Bar can be covered by other windows (click to keep it on top)");

        string hk(int k) => k == 0 ? "" : $" ({AppSettings.HotkeyText(k)})";
        _tip.SetToolTip(_saveReplay, hasBuffer ? $"Save the last {buf} s{hk(_settings.HotkeySave)}" : "Replay buffer is off (turn it on in Settings)");
        _tip.SetToolTip(_audio, _settings.RecordAudio ? "System audio: on (click to mute)" : "System audio: off (click to record audio)");
        _tip.SetToolTip(_record, (st == RecState.Recording ? "Pause recording" : st == RecState.Paused ? "Resume recording" : "Start recording") + hk(_settings.HotkeyRecord));
        _tip.SetToolTip(_confirm, st == RecState.Idle ? "Stop and save (start a recording first)" : "Stop recording and save MP4" + hk(_settings.HotkeyConfirm));

        var el = _engine.RecordingElapsed;
        string time = el.TotalHours >= 1 ? el.ToString(@"h\:mm\:ss") : el.ToString(@"mm\:ss");
        bool noGame = _engine.GameMode && _engine.GameTarget == null;
        string status; Color dot;
        switch (st)
        {
            case RecState.Recording:
                status = noGame ? "No game" : "Rec"; dot = noGame ? Theme.Warning : (_blink ? Theme.Danger : Theme.Disabled(Theme.Danger)); break;
            case RecState.Paused:
                status = "Paused"; dot = Theme.Warning; break;
            default:
                if (_engine.LastError != null) { status = "Error"; dot = Theme.Danger; }
                else if (!hasBuffer) { status = "Buffer off"; dot = Theme.Muted; }
                else if (noGame) { status = "No game"; dot = Theme.Warning; }
                else if (_engine.PipelineRunning) { status = $"Buffer {buf}s"; dot = Theme.Success; }
                else { status = "Starting"; dot = Theme.Warning; }
                break;
        }

        if (DateTime.UtcNow < _flashUntil)
            _timer.Set(_flash, _flashColor, status, dot);
        else if (st == RecState.Paused)
            _timer.Set(time, Theme.Warning, status, dot);
        else
            _timer.Set(time, Theme.Text, status, dot);

        var game = _engine.GameTarget;
        _tip.SetToolTip(_timer, _engine.GameMode
            ? (game != null ? $"Capturing {game.Name}" : "Game-only mode: waiting for a game")
            : "Capturing the whole display");
        string trayText = st != RecState.Idle ? $"ReplayBar: recording {time}" : $"ReplayBar: {status}";
        _tray.Text = trayText.Length > 63 ? trayText[..63] : trayText;

        foreach (Control c in Controls) c.Invalidate();
    }

    // ----------------------------------------------------------------- window behaviour

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | (_settings?.BarOnTop != false ? WS_EX_TOPMOST : 0);
            return cp;
        }
    }

    protected override bool ShowWithoutActivation => true;

    void ForceTopMost()
    {
        if (!IsHandleCreated || !Visible || !_settings.BarOnTop) return;
        SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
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
        if (!_exiting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            ExitApp();
            return;
        }
        if (Visible) { _settings.BarX = Left; _settings.BarY = Top; }
        _settings.Save();
        UnregisterHotKey(Handle, HK_SAVE);
        UnregisterHotKey(Handle, HK_RECORD);
        UnregisterHotKey(Handle, HK_CONFIRM);
        _uiTimer.Stop();
        _toast.Close();
        _settingsForm?.Close();
        _galleryForm?.Close();
        _tray.Visible = false;
        _tray.Dispose();
        base.OnFormClosing(e);
    }

    const int WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
    const int WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3, WM_HOTKEY = 0x312;
    const int WM_NCLBUTTONDOWN = 0xA1, HTCAPTION = 2;
    const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOACTIVATE = 0x10;
    const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_NOREPEAT = 0x4000;
    static readonly IntPtr HWND_TOPMOST = new(-1), HWND_NOTOPMOST = new(-2);

    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
}
