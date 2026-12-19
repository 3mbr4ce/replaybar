namespace ReplayBar;

public sealed class SettingsForm : Form
{
    readonly NumericUpDown _buffer;
    readonly TrackBar _bufferSlider;
    readonly ComboBox _res, _fps, _display;
    readonly TextBox _folder;

    public AppSettings Result { get; private set; }

    public SettingsForm(AppSettings current, bool recording)
    {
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

        var grid = new TableLayoutPanel
        {
            ColumnCount = 3,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Padding = new Padding(0),
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        Label L(string t) => new() { Text = t, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 12, 8) };

        // Replay buffer length
        _buffer = new NumericUpDown { Minimum = 0, Maximum = 300, Value = current.BufferSeconds, Width = 70, Anchor = AnchorStyles.Left };
        _bufferSlider = new TrackBar { Minimum = 0, Maximum = 300, TickFrequency = 30, SmallChange = 5, LargeChange = 30, Value = current.BufferSeconds, Dock = DockStyle.Fill, AutoSize = false, Height = 32 };
        _buffer.ValueChanged += (_, _) => { if (_bufferSlider.Value != (int)_buffer.Value) _bufferSlider.Value = (int)_buffer.Value; };
        _bufferSlider.ValueChanged += (_, _) => { if (_buffer.Value != _bufferSlider.Value) _buffer.Value = _bufferSlider.Value; };
        grid.Controls.Add(L("Replay buffer (seconds)"), 0, 0);
        grid.Controls.Add(_bufferSlider, 1, 0);
        grid.Controls.Add(_buffer, 2, 0);
        var hint = new Label { Text = "0 turns the replay buffer off.", AutoSize = true, ForeColor = Color.FromArgb(150, 150, 160), Margin = new Padding(3, 0, 0, 8) };
        grid.Controls.Add(hint, 1, 1);
        grid.SetColumnSpan(hint, 2);

        // Resolution / fps
        _res = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120, Anchor = AnchorStyles.Left };
        foreach (var h in AppSettings.Heights) _res.Items.Add($"{h}p");
        _res.SelectedIndex = Array.IndexOf(AppSettings.Heights, current.Height);
        grid.Controls.Add(L("Resolution"), 0, 2);
        grid.Controls.Add(_res, 1, 2);

        _fps = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120, Anchor = AnchorStyles.Left };
        foreach (var f in AppSettings.FpsOptions) _fps.Items.Add($"{f} fps");
        _fps.SelectedIndex = Array.IndexOf(AppSettings.FpsOptions, current.Fps);
        grid.Controls.Add(L("Frame rate"), 0, 3);
        grid.Controls.Add(_fps, 1, 3);

        _display = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240, Anchor = AnchorStyles.Left };
        var screens = Screen.AllScreens;
        for (int i = 0; i < screens.Length; i++)
            _display.Items.Add($"Display {i + 1}  ({screens[i].Bounds.Width}×{screens[i].Bounds.Height}{(screens[i].Primary ? ", main" : "")})");
        _display.SelectedIndex = Math.Min(current.Display, screens.Length - 1);
        grid.Controls.Add(L("Capture display"), 0, 4);
        grid.Controls.Add(_display, 1, 4);

        // Output folder
        _folder = new TextBox { Text = current.OutputFolder, Dock = DockStyle.Fill };
        var browse = new Button { Text = "…", Width = 34, FlatStyle = FlatStyle.Flat, Anchor = AnchorStyles.Left };
        browse.Click += (_, _) =>
        {
            using var d = new FolderBrowserDialog { SelectedPath = _folder.Text, UseDescriptionForTitle = true, Description = "Where to save MP4 files" };
            if (d.ShowDialog(this) == DialogResult.OK) _folder.Text = d.SelectedPath;
        };
        grid.Controls.Add(L("Output folder"), 0, 5);
        grid.Controls.Add(_folder, 1, 5);
        grid.Controls.Add(browse, 2, 5);

        var info = new Label
        {
            AutoSize = true,
            ForeColor = Color.FromArgb(150, 150, 160),
            Margin = new Padding(0, 10, 0, 4),
            Text = $"Encoder: {Ffmpeg.EncoderDisplayName}   ·   Files are saved as MP4 (H.264 + AAC)." +
                   (recording ? "\nResolution, frame rate and display can't change while recording." : ""),
        };
        grid.Controls.Add(info, 0, 6);
        grid.SetColumnSpan(info, 3);

        if (recording) _res.Enabled = _fps.Enabled = _display.Enabled = false;

        var ok = new Button { Text = "Save", DialogResult = DialogResult.OK, Width = 90, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(60, 120, 220) };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 90, FlatStyle = FlatStyle.Flat };
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0, 12, 0, 0) };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        grid.Controls.Add(buttons, 0, 7);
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
            r.OutputFolder = _folder.Text.Trim();
            r.Normalize();
            Result = r;
            DialogResult = DialogResult.OK;
            Close();
        };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
    }
}
