using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace MyRec;

/// <summary>Grid of saved MP4s with thumbnails. Click to play in the default video player.</summary>
public sealed class GalleryForm : Form
{
    readonly AppSettings _settings;
    readonly float S;
    readonly MsTopBar _top;
    readonly FlowLayoutPanel _grid;
    readonly Label _empty;
    readonly MsChip _fAll, _fReplays, _fRecordings;
    readonly System.Windows.Forms.Timer _watchTimer = new() { Interval = 2000 };
    string _filter = "all";
    string _signature = "";

    public GalleryForm(AppSettings settings)
    {
        _settings = settings;
        S = DeviceDpi / 96f;
        Text = L.T("MYREC Gallery");
        Icon = AppIcon.Get();
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        ClientSize = new Size(P(1010), P(680));
        MinimumSize = new Size(P(560), P(420));

        _top = new MsTopBar(L.T("Gallery"));

        // toolbar: filter chips left, buttons right
        var toolbar = new Panel { Dock = DockStyle.Top, Height = P(56), BackColor = Theme.Bg };
        _fAll = Chip(L.T("All"), "all");
        _fReplays = Chip(L.T("Replays"), "replay");
        _fRecordings = Chip(L.T("Recordings"), "recording");
        int cx = P(16);
        foreach (var c in new[] { _fAll, _fReplays, _fRecordings })
        {
            int w = c.PreferredWidth(S);
            c.Bounds = new Rectangle(cx, P(14), w, P(30));
            toolbar.Controls.Add(c);
            cx += w + P(8);
        }
        var openFolder = new MsButton(L.T("Open folder")) { Icon = Icons.Folder };
        var refresh = new MsButton(L.T("Refresh")) { Icon = Icons.Refresh };
        var ofs = openFolder.Preferred(S); var rs = refresh.Preferred(S);
        openFolder.Size = ofs; refresh.Size = rs;
        openFolder.Anchor = refresh.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        toolbar.Controls.Add(openFolder);
        toolbar.Controls.Add(refresh);
        toolbar.Layout += (_, _) =>
        {
            openFolder.Location = new Point(toolbar.Width - P(16) - ofs.Width, P(10));
            refresh.Location = new Point(openFolder.Left - P(8) - rs.Width, P(10));
        };
        openFolder.Click += (_, _) =>
        {
            try { Directory.CreateDirectory(_settings.OutputFolder); Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_settings.OutputFolder}\"") { UseShellExecute = true }); }
            catch { }
        };
        refresh.Click += (_, _) => Reload(force: true);

        _grid = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Theme.Bg,
            Padding = new Padding(P(12), P(4), P(12), P(12)),
        };
        _empty = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = Theme.Muted,
            BackColor = Theme.Bg,
            Font = Theme.Font(14 * S),
            TextAlign = ContentAlignment.MiddleCenter,
            Visible = false,
        };

        Controls.Add(_grid);
        Controls.Add(_empty);
        Controls.Add(toolbar);
        Controls.Add(_top);
        Controls.Add(new MsFooter());

        SetFilter("all");
        _watchTimer.Tick += (_, _) => Reload();
        Shown += (_, _) => { Reload(force: true); _watchTimer.Start(); };
        FormClosed += (_, _) => _watchTimer.Stop();
    }

    int P(float v) => (int)Math.Round(v * S);

    MsChip Chip(string text, string key)
    {
        var c = new MsChip { Text = text, Cursor = Cursors.Hand };
        c.Set(text, Color.Transparent);
        c.Click += (_, _) => SetFilter(key);
        c.Name = key;
        return c;
    }

    void SetFilter(string key)
    {
        _filter = key;
        foreach (var c in new[] { _fAll, _fReplays, _fRecordings })
        {
            c.Tag = c.Name == key ? "active" : null;
            c.Invalidate();
        }
        Reload(force: true);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.DarkTitleBar(Handle);
        NativeMethods.ExcludeFromCapture(Handle);
        Theme.DarkScrollbars(_grid);
    }

    public void Reload() => Reload(force: false);

    void Reload(bool force)
    {
        if (IsDisposed) return;
        List<FileInfo> files;
        try
        {
            var dir = new DirectoryInfo(_settings.OutputFolder);
            files = dir.Exists ? dir.GetFiles("*.mp4").OrderByDescending(f => f.LastWriteTimeUtc).ToList() : new List<FileInfo>();
        }
        catch { files = new List<FileInfo>(); }

        string sig = _filter + "|" + string.Join("|", files.Select(f => f.Name + f.Length + f.LastWriteTimeUtc.Ticks));
        if (!force && sig == _signature) return;
        _signature = sig;

        int replays = files.Count(f => f.Name.StartsWith("Replay", StringComparison.OrdinalIgnoreCase));
        int recordings = files.Count(f => f.Name.StartsWith("Recording", StringComparison.OrdinalIgnoreCase));
        var shown = _filter switch
        {
            "replay" => files.Where(f => f.Name.StartsWith("Replay", StringComparison.OrdinalIgnoreCase)).ToList(),
            "recording" => files.Where(f => f.Name.StartsWith("Recording", StringComparison.OrdinalIgnoreCase)).ToList(),
            _ => files,
        };
        long bytes = files.Sum(f => f.Length);
        _top.Chip.Set($"{L.F("{0} videos", files.Count)}  ·  {FormatSize(bytes)}", files.Count > 0 ? Theme.Dot : Theme.Muted);
        _top.PerformLayout(); _top.Invalidate();
        _fAll.Text = $"{L.T("All")}  {files.Count}"; _fReplays.Text = $"{L.T("Replays")}  {replays}"; _fRecordings.Text = $"{L.T("Recordings")}  {recordings}";
        int cx = P(16);
        foreach (var c in new[] { _fAll, _fReplays, _fRecordings })
        {
            int w = c.PreferredWidth(S);
            c.Bounds = new Rectangle(cx, P(14), w, P(30));
            cx += w + P(8);
            c.Invalidate();
        }

        _grid.SuspendLayout();
        foreach (Control c in _grid.Controls.Cast<Control>().ToList()) { _grid.Controls.Remove(c); c.Dispose(); }
        foreach (var f in shown)
        {
            var tile = new VideoTile(f, S) { Margin = new Padding(P(6)) };
            tile.Deleted += () => Reload(force: true);
            _grid.Controls.Add(tile);
        }
        _grid.ResumeLayout();
        _empty.Text = files.Count == 0
            ? L.T("No videos yet.\nSaved replays and recordings appear here.") + "\n\n" + _settings.OutputFolder
            : L.T("Nothing in this filter.");
        _empty.Visible = shown.Count == 0;
        _grid.Visible = shown.Count > 0;
    }

    public static string FormatSize(long b) =>
        b >= 1L << 30 ? $"{b / (double)(1L << 30):0.0} GB" : b >= 1 << 20 ? $"{b / (double)(1 << 20):0} MB" : $"{Math.Max(1, b / 1024)} KB";
}

/// <summary>One video in the gallery grid.</summary>
public sealed class VideoTile : MsControl
{
    readonly FileInfo _file;
    Image _thumb;
    string _duration;
    public event Action Deleted;

    public VideoTile(FileInfo f, float s)
    {
        _file = f;
        Size = new Size((int)(230 * s), (int)(129 * s + 58 * s));
        Cursor = Cursors.Hand;
        var tip = new ToolTip();
        tip.SetToolTip(this, f.Name + "\nClick to play, right-click for more");
        _ = LoadThumbAsync();
    }

    async Task LoadThumbAsync()
    {
        var (img, dur) = await ThumbCache.GetAsync(_file);
        if (IsDisposed) { img?.Dispose(); return; }
        _thumb = img; _duration = dur;
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Left) Play();
        else if (e.Button == MouseButtons.Right) ShowMenu(e.Location);
    }

    void Play()
    {
        try { Process.Start(new ProcessStartInfo(_file.FullName) { UseShellExecute = true }); }
        catch (Exception ex) { Log.Write("Play failed: " + ex.Message); }
    }

    void ShowMenu(Point p)
    {
        var m = DarkMenuRenderer.Menu();
        m.Items.Add(L.T("Play"), null, (_, _) => Play());
        m.Items.Add(L.T("Show in folder"), null, (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{_file.FullName}\"") { UseShellExecute = true }); } catch { }
        });
        m.Items.Add(L.T("Copy path"), null, (_, _) => { try { Clipboard.SetText(_file.FullName); } catch { } });
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add(new ToolStripMenuItem(L.T("Delete"), null, (_, _) => Delete()) { Tag = "danger" });
        m.Show(this, p);
    }

    void Delete()
    {
        int c = MsDialog.Show(FindForm(), L.T("Delete video"), L.F("Delete {0}? It goes to the Recycle Bin.", _file.Name), new[] { L.T("Cancel"), L.T("Delete") }, primary: -1, danger: 1);
        if (c != 1) return;
        try
        {
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(_file.FullName,
                Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
        }
        catch (Exception ex) { Log.Write("Delete failed: " + ex.Message); }
        Deleted?.Invoke();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _thumb?.Dispose(); _thumb = null; }
        base.Dispose(disposing);
    }

    protected override void PaintControl(Graphics g)
    {
        float s = S;
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Theme.FillRound(g, Hot ? Theme.Surface2 : Theme.Surface, r, 8 * s);

        // thumbnail with rounded top corners
        float th = 129 * s;
        var tr = new RectangleF(1, 1, Width - 2, th);
        using (var clip = Theme.Round(new RectangleF(1, 1, Width - 2, th + 10 * s), 7 * s))
        {
            var state = g.Save();
            g.SetClip(clip);
            g.SetClip(tr, System.Drawing.Drawing2D.CombineMode.Intersect);
            using (var bg = new SolidBrush(Theme.Bg)) g.FillRectangle(bg, tr);
            if (_thumb != null)
            {
                float k = Math.Max(tr.Width / _thumb.Width, tr.Height / _thumb.Height);
                float w = _thumb.Width * k, h = _thumb.Height * k;
                g.DrawImage(_thumb, tr.X + (tr.Width - w) / 2, tr.Y + (tr.Height - h) / 2, w, h);
            }
            if (Hot)
            {
                using var shade = new SolidBrush(Color.FromArgb(90, 0, 0, 0));
                g.FillRectangle(shade, tr);
                float d = 44 * s;
                var pc = new RectangleF(tr.X + (tr.Width - d) / 2, tr.Y + (tr.Height - d) / 2, d, d);
                using (var pb = new SolidBrush(Theme.Accent)) g.FillEllipse(pb, pc);
                Icons.Play(g, RectangleF.Inflate(pc, -12 * s, -12 * s), Color.White);
            }
            g.Restore(state);
        }

        // type tag top-left, duration badge bottom-right
        bool replay = _file.Name.StartsWith("Replay", StringComparison.OrdinalIgnoreCase);
        using (var tf = Theme.Font(11 * s, FontStyle.Bold))
        {
            string tag = replay ? L.T("REPLAY") : L.T("RECORDING");
            float tw = Theme.MeasureSpaced(g, tag, tf, 0.6f * s) + 12 * s;
            var tagR = new RectangleF(8 * s, 8 * s, tw, 18 * s);
            Theme.FillRound(g, Color.FromArgb(200, Theme.Bg), tagR, 9 * s);
            Theme.DrawSpaced(g, tag, tf, Theme.Dot, tagR.X + 6 * s, tagR.Y + 2.5f * s, 0.6f * s);
            if (!string.IsNullOrEmpty(_duration))
            {
                float dw = g.MeasureString(_duration, tf).Width + 8 * s;
                var dr = new RectangleF(tr.Right - dw - 8 * s, tr.Bottom - 26 * s, dw, 18 * s);
                Theme.FillRound(g, Color.FromArgb(200, Theme.Bg), dr, 6 * s);
                using var db = new SolidBrush(Theme.Text);
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(_duration, tf, db, dr, sf);
            }
        }

        Theme.DrawRound(g, Hot ? Theme.BorderHi : Theme.Border, r, 8 * s);

        // title + subtitle
        using var f1 = Theme.Font(13 * s, FontStyle.Bold);
        using var f2 = Theme.Font(11.5f * s);
        using var b1 = new SolidBrush(Theme.Text);
        using var b2 = new SolidBrush(Theme.Muted);
        var fmt = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        g.DrawString(Path.GetFileNameWithoutExtension(_file.Name), f1, b1, new RectangleF(10 * s, th + 9 * s, Width - 20 * s, 20 * s), fmt);
        string sub = $"{_file.LastWriteTime.ToString("dd MMM yyyy, HH:mm", L.Culture)}  ·  {GalleryForm.FormatSize(_file.Length)}";
        g.DrawString(sub, f2, b2, new RectangleF(10 * s, th + 30 * s, Width - 20 * s, 18 * s), fmt);
    }
}

/// <summary>Thumbnail + duration cache in %LOCALAPPDATA%\MYREC\thumbs.</summary>
public static class ThumbCache
{
    static readonly SemaphoreSlim Gate = new(2, 2);

    public static async Task<(Image img, string duration)> GetAsync(FileInfo f)
    {
        try
        {
            string dir = Path.Combine(AppPaths.DataDir, "thumbs");
            Directory.CreateDirectory(dir);
            string key = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes($"{f.FullName}|{f.Length}|{f.LastWriteTimeUtc.Ticks}")))[..20];
            string jpg = Path.Combine(dir, key + ".jpg"), dur = Path.Combine(dir, key + ".txt");
            if (!File.Exists(jpg))
            {
                await Gate.WaitAsync();
                try
                {
                    if (!File.Exists(jpg))
                    {
                        var r = await Task.Run(() => Ffmpeg.Run($"-hide_banner -y -ss 1 -i \"{f.FullName}\" -frames:v 1 -vf scale=460:-2 -q:v 4 \"{jpg}\"", 20000));
                        if (!File.Exists(jpg)) // shorter than 1 s
                            r = await Task.Run(() => Ffmpeg.Run($"-hide_banner -y -i \"{f.FullName}\" -frames:v 1 -vf scale=460:-2 -q:v 4 \"{jpg}\"", 20000));
                        File.WriteAllText(dur, ParseDuration(r.stderr));
                    }
                }
                finally { Gate.Release(); }
            }
            if (!File.Exists(jpg)) return (null, null);
            Image img;
            using (var fs = new FileStream(jpg, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var tmp = Image.FromStream(fs))
                img = new Bitmap(tmp);
            return (img, File.Exists(dur) ? File.ReadAllText(dur) : null);
        }
        catch (Exception ex)
        {
            Log.Write("Thumbnail failed for " + f.Name + ": " + ex.Message);
            return (null, null);
        }
    }

    static string ParseDuration(string stderr)
    {
        var line = (stderr ?? "").Split('\n').FirstOrDefault(l => l.Contains("Duration:"));
        if (line == null) return "";
        var t = line.Trim().Substring("Duration:".Length).Trim().Split(',')[0];
        if (!TimeSpan.TryParse(t, CultureInfo.InvariantCulture, out var ts)) return "";
        return ts.TotalHours >= 1 ? ts.ToString(@"h\:mm\:ss") : ts.ToString(@"m\:ss");
    }
}
