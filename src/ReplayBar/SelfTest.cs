using System.Diagnostics;

namespace ReplayBar;

/// <summary>
/// Headless check used by CI: ReplayBar.exe --selftest OUTDIR
/// Fills the buffer, saves a replay, records with a pause, saves the recording, and checks the MP4s.
/// </summary>
static class SelfTest
{
    public static int Run(string[] args)
    {
        string outDir = args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(Path.GetTempPath(), "replaybar_selftest");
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
                var s0 = s.Clone(); s0.BufferSeconds = 0;
                engine.ApplySettingsAsync(s0).GetAwaiter().GetResult();
                Say($"[{h}p{fps}] buffer off, pipeline running: {engine.PipelineRunning}");
                engine.ToggleRecordAsync().GetAwaiter().GetResult();
                Thread.Sleep(5000);
                var rec2 = engine.ConfirmRecordingAsync(true).GetAwaiter().GetResult();
                Say($"[{h}p{fps}] recording (buffer off): {Describe(rec2)}");
                Say($"[{h}p{fps}] after save, pipeline running: {engine.PipelineRunning}");

                if (Valid(replay, 6) && Valid(rec, 5) && Valid(rec2, 3)) ok++;
            }
            Say(ok == 2 ? "PASS" : "FAIL");
            return ok == 2 ? 0 : 1;
        }
        catch (Exception ex)
        {
            Say("FAIL exception: " + ex);
            return 3;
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
