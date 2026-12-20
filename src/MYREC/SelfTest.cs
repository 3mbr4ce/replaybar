using System.Diagnostics;

namespace MyRec;

/// <summary>
/// Headless check used by CI: MYREC.exe --selftest OUTDIR
/// Fills the buffer, saves a replay, records with a pause, saves the recording, and checks the MP4s.
/// </summary>
static class SelfTest
{
    /// <summary>True while running --selftest or --screenshots (no first-start tutorial).</summary>
    public static bool Active;

    public static int Run(string[] args)
    {
        Active = true;
        string outDir = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(Path.GetTempPath(), "myrec_selftest");
        Directory.CreateDirectory(outDir);
        string report = Path.Combine(outDir, "selftest.txt");
        var lines = new List<string>();
        void Say(string s) { lines.Add(s); Log.Write("SELFTEST " + s); File.WriteAllLines(report, lines); }

        try
        {
            if (!Ffmpeg.Ensure(out string err)) { Say("FAIL ffmpeg: " + err); return 2; }
            Say("ffmpeg: " + Ffmpeg.ExePath);
            Ffmpeg.DetectEncoder();
            Say("encoder: " + Ffmpeg.VideoEncoder);

            int ok = 0;
            foreach (var (h, fps) in new[] { (720, 30), (1080, 60) })
            {
                var s = new AppSettings { BufferSeconds = 8, Height = h, Fps = fps, OutputFolder = Path.Combine(outDir, $"{h}p{fps}") };
                s.Normalize();
                using var engine = new CaptureEngine(s);
                engine.EnsurePipelineAsync().GetAwaiter().GetResult();
                Say($"[{h}p{fps}] pipeline running: {engine.PipelineRunning}, audio: {engine.HasAudio}, error: {engine.LastError}");
                if (!engine.PipelineRunning) continue;

                Thread.Sleep(10000);
                var replay = engine.SaveReplayAsync(true).GetAwaiter().GetResult();
                Say($"[{h}p{fps}] replay: {Describe(replay)}");

                engine.ToggleRecordAsync().GetAwaiter().GetResult();
                Thread.Sleep(4000);
                engine.ToggleRecordAsync().GetAwaiter().GetResult(); // pause
                Thread.Sleep(2000);
                engine.ToggleRecordAsync().GetAwaiter().GetResult(); // resume
                Thread.Sleep(3000);
                var rec = engine.ConfirmRecordingAsync(false).GetAwaiter().GetResult();
                Say($"[{h}p{fps}] recording: {Describe(rec)}");

                // Recording with buffer off: pipeline starts on demand.
                var s0 = s.Clone(); s0.BufferEnabled = false;
                engine.ApplySettingsAsync(s0).GetAwaiter().GetResult();
                Say($"[{h}p{fps}] buffer off, pipeline running: {engine.PipelineRunning}");
                engine.ToggleRecordAsync().GetAwaiter().GetResult();
                Thread.Sleep(5000);
                var rec2 = engine.ConfirmRecordingAsync(true).GetAwaiter().GetResult();
                Say($"[{h}p{fps}] recording (buffer off): {Describe(rec2)}");
                Say($"[{h}p{fps}] after save, pipeline running: {engine.PipelineRunning}");

                if (Valid(replay, 6) && Valid(rec, 5) && Valid(rec2, 3)) ok++;
            }
            // Game-only mode: capture a window region, pause while the "game" is inactive, resume with
            // a different window size, then save one replay that spans both capture sessions.
            {
                var gs = new AppSettings { BufferSeconds = 30, Height = 720, Fps = 30, Capture = CaptureMode.GameManual, GameExe = "test.exe", OutputFolder = Path.Combine(outDir, "game") };
                gs.Normalize();
                using var engine = new CaptureEngine(gs);
                var mon = Screen.PrimaryScreen.Bounds;
                engine.EnsurePipelineAsync().GetAwaiter().GetResult();
                Say($"[game] no target, pipeline running: {engine.PipelineRunning} (expected False)");
                var t1 = new CaptureTarget(0, mon, new Rectangle(mon.X + 10, mon.Y + 10, 640, 480), "test.exe", 1);
                engine.SetGameTargetAsync(t1).GetAwaiter().GetResult();
                Say($"[game] target 640x480, pipeline running: {engine.PipelineRunning}, error: {engine.LastError}");
                Thread.Sleep(5000);
                engine.SetGameTargetAsync(null).GetAwaiter().GetResult();
                Say($"[game] alt-tab, pipeline running: {engine.PipelineRunning} (expected False), buffer has data: {engine.BufferHasData}");
                Thread.Sleep(3000);
                var t2 = new CaptureTarget(0, mon, new Rectangle(mon.X + 50, mon.Y + 20, 800, 400), "test.exe", 1);
                engine.SetGameTargetAsync(t2).GetAwaiter().GetResult();
                Thread.Sleep(5000);
                string preview = engine.LatestSegmentPath;
                Say($"[game] latest segment for preview: {(preview != null ? Path.GetFileName(preview) : "none")}");
                var replay = engine.SaveReplayAsync(true).GetAwaiter().GetResult();
                Say($"[game] replay across pause: {Describe(replay)}");
                engine.SetGameTargetAsync(null).GetAwaiter().GetResult();
                var replay2 = engine.SaveReplayAsync(false).GetAwaiter().GetResult();
                Say($"[game] replay while paused: {Describe(replay2)}");
                if (Valid(replay, 8) && Valid(replay2, 8) && Probe(replay).Contains("1280x720") && preview != null) ok++;
            }

            Say(ok == 3 ? "PASS" : "FAIL");
            return ok == 3 ? 0 : 1;
        }
        catch (Exception ex)
        {
            Say("FAIL exception: " + ex);
            return 3;
        }
    }

    /// <summary>MYREC.exe --screenshots OUTDIR VIDEODIR: renders the bar, settings, gallery and a dialog to PNGs (CI design check).</summary>
    public static int Screenshots(string[] args)
    {
        Active = true;
        NativeMethods.Disabled = true; // let CopyFromScreen see our windows
        string outDir = Path.GetFullPath(args.Length > 1 ? args[1] : "shots");
        string videos = args.Length > 2 ? Path.GetFullPath(args[2]) : outDir;
        Directory.CreateDirectory(outDir);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (!Ffmpeg.Ensure(out _)) return 2;

        var s = new AppSettings { OutputFolder = videos, Capture = CaptureMode.GameManual, GameExe = "cs2.exe" };
        s.Normalize();
        using var engine = new CaptureEngine(s);

        void Pump(int ms) { var sw = Stopwatch.StartNew(); while (sw.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(15); } }
        void Snap(Control c, string name)
        {
            using var bmp = new Bitmap(c.Width, c.Height);
            c.DrawToBitmap(bmp, new Rectangle(0, 0, c.Width, c.Height));
            bmp.Save(Path.Combine(outDir, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
        }

        var bar = new BarForm(s, engine);
        bar.Show(); Pump(800);
        Snap(bar, "bar");
        SnapTutorial(bar, "tutorial", Pump);

        var settings = new SettingsForm(s, engine);
        settings.Show(); Pump(1500);
        Snap(settings, "settings_window");
        using (var all = settings.RenderAll()) all.Save(Path.Combine(outDir, "settings.png"));
        settings.TestSetLayout(true, BarGeometry.Minimal);
        Pump(800);
        using (var all = settings.RenderAll()) all.Save(Path.Combine(outDir, "settings_vertical.png"));
        settings.Close();

        // the real bar with other layouts
        var sv = s.Clone(); sv.BarVertical = true;
        var barV = new BarForm(sv, engine);
        barV.Show(); Pump(600);
        Snap(barV, "bar_vertical");
        barV.Hide(); barV.Dispose();
        var sm = s.Clone(); sm.BarItems = BarGeometry.Minimal.ToList();
        var barM = new BarForm(sm, engine);
        barM.Show(); Pump(600);
        Snap(barM, "bar_minimal");
        barM.Hide(); barM.Dispose();

        var gallery = new GalleryForm(s);
        gallery.Show(); Pump(8000);
        Snap(gallery, "gallery");
        gallery.Close();

        bar.Hide();
        bar.Dispose();

        // German
        L.Lang = AppLanguage.De;
        var sd = s.Clone(); sd.Language = "de";
        var barD = new BarForm(sd, engine);
        barD.Show(); Pump(800);
        Snap(barD, "bar_de");
        SnapTutorial(barD, "tutorial_de", Pump);
        var settingsD = new SettingsForm(sd, engine);
        settingsD.Show(); Pump(1500);
        using (var all = settingsD.RenderAll()) all.Save(Path.Combine(outDir, "settings_de.png"));
        settingsD.Close();
        var galleryD = new GalleryForm(sd);
        galleryD.Show(); Pump(4000);
        Snap(galleryD, "gallery_de");
        galleryD.Close();
        barD.Hide(); barD.Dispose();
        L.Lang = AppLanguage.En;
        return 0;

        void SnapTutorial(BarForm b, string name, Action<int> pump)
        {
            Tutorial t = null;
            try { t = b.TutorialForTest(); } catch (Exception ex) { Log.Write("tutorial shot failed: " + ex); return; }
            pump(700);
            foreach (int i in new[] { 0, 2, t.Count - 2 })
            {
                try
                {
                t.GoTo(i); pump(600);
                var area = t.CardBounds;
                if (t.TargetRect is Rectangle tr) area = Rectangle.Union(area, tr);
                area.Inflate(40, 40);
                area.Intersect(SystemInformation.VirtualScreen);
                using var shot = new Bitmap(area.Width, area.Height);
                using (var g = Graphics.FromImage(shot))
                {
                    g.CopyFromScreen(area.Location, Point.Empty, area.Size);
                    // The dark layer is a layered window, which a plain screen copy leaves out: paint it the same way.
                    using var dim = new Region(new Rectangle(Point.Empty, area.Size));
                    var card = t.CardBounds; card.Offset(-area.X, -area.Y);
                    dim.Exclude(card);
                    if (t.TargetRect is Rectangle h0)
                    {
                        var h = h0; h.Offset(-area.X, -area.Y);
                        using var hp = Theme.Round(h, 10);
                        dim.Exclude(hp);
                        using var db = new SolidBrush(Color.FromArgb(158, 0, 0, 0));
                        g.FillRegion(db, dim);
                        Theme.Hq(g);
                        using var pen = new Pen(Color.FromArgb(158, 0x8B, 0x95, 0xFF), 3f);
                        using var rp = Theme.Round(RectangleF.Inflate(h, 3, 3), 12);
                        g.DrawPath(pen, rp);
                    }
                    else
                    {
                        using var db = new SolidBrush(Color.FromArgb(158, 0, 0, 0));
                        g.FillRegion(db, dim);
                    }
                }
                shot.Save(Path.Combine(outDir, $"{name}_{i + 1}.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                catch (Exception ex) { Log.Write("tutorial shot failed: " + ex); }
            }
            t.Stop(); pump(300);
        }
    }

    static string Describe(string path)
    {
        if (path == null || !File.Exists(path)) return "missing";
        return $"{Path.GetFileName(path)} {new FileInfo(path).Length / 1024} KB, {Probe(path)}";
    }

    static bool Valid(string path, double minSeconds)
    {
        if (path == null || !File.Exists(path)) return false;
        var d = Duration(path);
        return d >= minSeconds;
    }

    static string Probe(string path)
    {
        var r = Ffmpeg.Run($"-hide_banner -i \"{path}\"", 20000);
        var info = r.stderr.Split('\n').Where(l => l.Contains("Duration:") || l.Contains("Stream #")).Select(l => l.Trim());
        return string.Join(" | ", info);
    }

    static double Duration(string path)
    {
        var r = Ffmpeg.Run($"-hide_banner -i \"{path}\"", 20000);
        var line = r.stderr.Split('\n').FirstOrDefault(l => l.Contains("Duration:"));
        if (line == null) return 0;
        var t = line.Trim().Substring("Duration:".Length).Trim().Split(',')[0];
        return TimeSpan.TryParse(t, out var ts) ? ts.TotalSeconds : 0;
    }
}
