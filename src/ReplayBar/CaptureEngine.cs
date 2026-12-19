using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace ReplayBar;

public enum RecState { Idle, Recording, Paused }

/// <summary>
/// One ffmpeg process captures the screen (+ system audio) into 1-second MPEG-TS segments.
/// The replay buffer keeps the last N seconds of segments; manual recording pins the segments
/// between start and stop. Saving joins the chosen segments into an MP4 without re-encoding.
/// </summary>
public sealed class CaptureEngine : IDisposable
{
    sealed class Seg
    {
        public int Index;
        public string Path;
        public DateTime Start;      // UTC time the segment file appeared
        public DateTime? End;       // start of the next segment, null while being written
    }

    sealed class Span
    {
        public DateTime Start;
        public DateTime? End;
    }

    readonly object _lock = new();
    readonly List<Seg> _segs = new();
    readonly List<Span> _rec = new();
    readonly HashSet<string> _pinned = new(StringComparer.OrdinalIgnoreCase);
    readonly System.Threading.Timer _poll;
    readonly SemaphoreSlim _pipelineGate = new(1, 1);

    AppSettings _s;
    Process _ff;
    LoopbackAudio _audio;
    string _segDir;
    bool _useGdi;
    int _restartFailures;
    DateTime _nextRestart = DateTime.MinValue;
    bool _disposed;
    StringBuilder _ffErr = new();

    public RecState State { get; private set; } = RecState.Idle;
    public bool HasAudio { get; private set; }
    public string LastError { get; private set; }
    public event Action Changed;

    public CaptureEngine(AppSettings s)
    {
        _s = s.Clone();
        _poll = new System.Threading.Timer(_ => Poll(), null, 500, 150);
        CleanupOldBuffers();
    }

    public bool PipelineRunning
    {
        get { lock (_lock) return _ff != null && !_ff.HasExited; }
    }

    public bool BufferHasData
    {
        get { lock (_lock) return _segs.Count > 0; }
    }

    bool PipelineNeeded => _s.BufferSeconds > 0 || State != RecState.Idle;

    // ------------------------------------------------------------------ settings / pipeline

    public async Task ApplySettingsAsync(AppSettings s)
    {
        var old = _s;
        _s = s.Clone();
        bool restart = old.Height != s.Height || old.Fps != s.Fps || old.Display != s.Display;
        if (restart && State == RecState.Idle)
            await StopPipelineAsync();
        await EnsurePipelineAsync();
    }

    public async Task EnsurePipelineAsync()
    {
        if (PipelineNeeded && !PipelineRunning) await StartPipelineAsync();
        else if (!PipelineNeeded && PipelineRunning) await StopPipelineAsync();
    }

    async Task StartPipelineAsync()
    {
        await _pipelineGate.WaitAsync();
        try
        {
            if (_disposed || PipelineRunning) return;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (await TryStartOnceAsync()) { LastError = null; _restartFailures = 0; Fire(); return; }
                if (!_useGdi)
                {
                    Log.Write("Desktop Duplication capture failed, falling back to GDI capture.");
                    _useGdi = true;
                }
                else break;
            }
            LastError = "Screen capture could not start. See log: " + Log.FilePath;
            Fire();
        }
        finally { _pipelineGate.Release(); }
    }

    async Task<bool> TryStartOnceAsync()
    {
        KillCapture();

        _segDir = Path.Combine(AppPaths.BufferRoot, DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
        Directory.CreateDirectory(_segDir);
        lock (_lock) _segs.Clear();

        _audio = LoopbackAudio.TryCreate();
        HasAudio = _audio != null;

        var a = new StringBuilder("-hide_banner -loglevel warning -y ");
        int fps = _s.Fps, h = _s.Height;
        string pix = Ffmpeg.PixFmt;
        string videoLabel;
        int audioInput = -1;

        if (_useGdi)
        {
            var screens = Screen.AllScreens;
            var sc = screens[Math.Min(_s.Display, screens.Length - 1)].Bounds;
            a.Append($"-thread_queue_size 512 -f gdigrab -framerate {fps} -draw_mouse 1 -offset_x {sc.X} -offset_y {sc.Y} -video_size {sc.Width}x{sc.Height} -i desktop ");
            if (_audio != null)
            {
                a.Append($"-thread_queue_size 4096 -f {_audio.FfmpegFormat} -ar {_audio.SampleRate} -ac {_audio.Channels} -i \"{_audio.PipePath}\" ");
                audioInput = 1;
            }
            a.Append($"-filter_complex \"[0:v]scale=-2:{h}:flags=bilinear,format={pix}[v]\" ");
            videoLabel = "[v]";
        }
        else
        {
            if (_audio != null)
            {
                a.Append($"-thread_queue_size 4096 -f {_audio.FfmpegFormat} -ar {_audio.SampleRate} -ac {_audio.Channels} -i \"{_audio.PipePath}\" ");
                audioInput = 0;
            }
            a.Append($"-filter_complex \"ddagrab=output_idx={_s.Display}:framerate={fps}:draw_mouse=1,hwdownload,format=bgra,scale=-2:{h}:flags=bilinear,format={pix}[v]\" ");
            videoLabel = "[v]";
        }

        a.Append($"-map \"{videoLabel}\" ");
        if (audioInput >= 0) a.Append($"-map {audioInput}:a -c:a aac -b:a 192k -ac 2 -ar 48000 ");
        a.Append($"-fps_mode cfr -r {fps} ");
        a.Append(Ffmpeg.VideoCodecArgs(_s.VideoBitrateKbps, fps)).Append(' ');
        a.Append("-force_key_frames \"expr:gte(t,n_forced*1)\" -max_muxing_queue_size 2048 ");
        a.Append($"-f segment -segment_time 1 -segment_format mpegts \"{Path.Combine(_segDir, "seg_%06d.ts")}\"");

        string args = a.ToString();
        Log.Write("Starting capture: ffmpeg " + args);

        var p = new Process { StartInfo = Ffmpeg.StartInfo(args, redirectStdin: true), EnableRaisingEvents = true };
        var err = new StringBuilder();
        p.ErrorDataReceived += (_, e) =>
        {
            if (e.Data == null) return;
            lock (err) { if (err.Length < 20000) err.AppendLine(e.Data); }
            Log.Write("ffmpeg: " + e.Data);
        };
        p.OutputDataReceived += (_, _) => { };
        try
        {
            p.Start();
        }
        catch (Exception ex)
        {
            Log.Write("ffmpeg start failed: " + ex.Message);
            _audio?.Dispose(); _audio = null;
            return false;
        }
        JobObject.Assign(p);
        p.BeginErrorReadLine();
        p.BeginOutputReadLine();
        _audio?.Start();
        lock (_lock) { _ff = p; _ffErr = err; }

        // Wait for the first segment to show up (or ffmpeg to die).
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 8000)
        {
            await Task.Delay(100);
            if (p.HasExited)
            {
                Log.Write($"ffmpeg exited early with code {p.ExitCode}");
                KillCapture();
                return false;
            }
            if (Directory.EnumerateFiles(_segDir, "seg_*.ts").Any()) return true;
        }
        // Still running but slow to produce output: keep it.
        return !p.HasExited;
    }

    public async Task StopPipelineAsync()
    {
        await _pipelineGate.WaitAsync();
        try { StopPipelineCore(); }
        finally { _pipelineGate.Release(); }
        Fire();
    }

    void StopPipelineCore()
    {
        KillCapture();
        lock (_lock)
        {
            _rec.Clear();
            State = RecState.Idle;
        }
    }

    /// <summary>Stops ffmpeg and audio and deletes the segments, but keeps the recording state.</summary>
    void KillCapture()
    {
        Process p;
        lock (_lock) { p = _ff; _ff = null; }
        if (p != null)
        {
            try
            {
                if (!p.HasExited)
                {
                    try { p.StandardInput.Write('q'); p.StandardInput.Flush(); } catch { }
                    if (!p.WaitForExit(3000)) p.Kill(true);
                }
            }
            catch { }
            p.Dispose();
        }
        _audio?.Dispose();
        _audio = null;
        lock (_lock) _segs.Clear();
        if (_segDir != null)
        {
            try { Directory.Delete(_segDir, true); } catch { }
            _segDir = null;
        }
    }

    static void CleanupOldBuffers()
    {
        try
        {
            if (Directory.Exists(AppPaths.BufferRoot))
                foreach (var d in Directory.GetDirectories(AppPaths.BufferRoot))
                    try { Directory.Delete(d, true); } catch { }
        }
        catch { }
    }

    // ------------------------------------------------------------------ segment bookkeeping

    void Poll()
    {
        if (_disposed) return;
        bool died = false;
        try
        {
            string dir = _segDir;
            Process ff;
            lock (_lock) ff = _ff;
            if (dir != null && ff != null && Directory.Exists(dir))
            {
                var now = DateTime.UtcNow;
                var files = Directory.GetFiles(dir, "seg_*.ts");
                lock (_lock)
                {
                    int lastIdx = _segs.Count > 0 ? _segs[^1].Index : -1;
                    foreach (var f in files
                                 .Select(f => (f, idx: ParseIndex(f)))
                                 .Where(x => x.idx > lastIdx)
                                 .OrderBy(x => x.idx))
                    {
                        if (_segs.Count > 0) _segs[^1].End = now;
                        _segs.Add(new Seg { Index = f.idx, Path = f.f, Start = now });
                    }
                    Prune(now);
                }
                if (ff.HasExited) died = true;
            }
        }
        catch (Exception ex) { Log.Write("Poll error: " + ex.Message); }

        if (died && DateTime.UtcNow >= _nextRestart)
        {
            Log.Write("Capture process stopped unexpectedly, restarting.");
            _restartFailures++;
            _nextRestart = DateTime.UtcNow.AddSeconds(Math.Min(30, 2 * _restartFailures));
            bool wasRecording = State != RecState.Idle;
            _ = Task.Run(async () =>
            {
                await StopPipelineAsync();
                if (wasRecording) LastError = "Capture stopped unexpectedly; recording was lost.";
                await EnsurePipelineAsync();
            });
        }
    }

    static int ParseIndex(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        return int.TryParse(name.AsSpan(4), NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) ? i : -1;
    }

    void Prune(DateTime now)
    {
        var keepFrom = now - TimeSpan.FromSeconds(_s.BufferSeconds + 3);
        for (int i = 0; i < _segs.Count - 1; i++)
        {
            var seg = _segs[i];
            if (seg.End == null || seg.End.Value >= keepFrom) break;
            if (_pinned.Contains(seg.Path)) continue;
            if (_rec.Any(r => Overlaps(seg, r.Start, r.End ?? DateTime.MaxValue))) continue;
            try { File.Delete(seg.Path); } catch { continue; }
            _segs.RemoveAt(i);
            i--;
        }
    }

    static bool Overlaps(Seg s, DateTime a, DateTime b) =>
        s.Start < b && (s.End ?? DateTime.MaxValue) > a;

    // ------------------------------------------------------------------ replay buffer

    public Task<string> SaveReplayAsync(bool withAudio)
    {
        var b = DateTime.UtcNow;
        var a = b - TimeSpan.FromSeconds(_s.BufferSeconds);
        return SaveSpansAsync(new List<(DateTime, DateTime)> { (a, b) }, "Replay", withAudio);
    }

    // ------------------------------------------------------------------ manual recording

    public TimeSpan RecordingElapsed
    {
        get
        {
            lock (_lock)
            {
                var now = DateTime.UtcNow;
                return TimeSpan.FromTicks(_rec.Sum(r => ((r.End ?? now) - r.Start).Ticks));
            }
        }
    }

    /// <summary>Red button: start, pause or resume.</summary>
    public async Task ToggleRecordAsync()
    {
        lock (_lock)
        {
            var now = DateTime.UtcNow;
            switch (State)
            {
                case RecState.Idle:
                    _rec.Clear();
                    _rec.Add(new Span { Start = now });
                    State = RecState.Recording;
                    break;
                case RecState.Recording:
                    _rec[^1].End = now;
                    State = RecState.Paused;
                    break;
                case RecState.Paused:
                    _rec.Add(new Span { Start = now });
                    State = RecState.Recording;
                    break;
            }
        }
        Fire();
        await EnsurePipelineAsync();
    }

    /// <summary>Rewind button: throw away the current take and start recording again.</summary>
    public async Task RestartRecordingAsync()
    {
        lock (_lock)
        {
            _rec.Clear();
            _rec.Add(new Span { Start = DateTime.UtcNow });
            State = RecState.Recording;
        }
        Fire();
        await EnsurePipelineAsync();
    }

    /// <summary>Check button: stop recording and save it as MP4.</summary>
    public async Task<string> ConfirmRecordingAsync(bool withAudio)
    {
        List<(DateTime, DateTime)> spans;
        lock (_lock)
        {
            if (State == RecState.Idle) return null;
            var now = DateTime.UtcNow;
            if (_rec[^1].End == null) _rec[^1].End = now;
            spans = _rec.Select(r => (r.Start, r.End.Value)).ToList();
            State = RecState.Idle;
        }
        Fire();
        try
        {
            return await SaveSpansAsync(spans, "Recording", withAudio);
        }
        finally
        {
            lock (_lock) { if (State == RecState.Idle) _rec.Clear(); }
            await EnsurePipelineAsync();
        }
    }

    // ------------------------------------------------------------------ saving

    async Task<string> SaveSpansAsync(List<(DateTime a, DateTime b)> spans, string prefix, bool withAudio)
    {
        if (spans.Count == 0) return null;
        DateTime until = spans.Max(s => s.b);

        // Wait until the segment covering 'until' is finished (at most ~1 s + slack).
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 4000)
        {
            lock (_lock)
            {
                if (_segs.Count == 0 || _segs[^1].Start >= until) break;
            }
            if (!PipelineRunning) break;
            await Task.Delay(100);
        }

        List<Seg> chosen;
        lock (_lock)
        {
            chosen = _segs.Where(s => spans.Any(sp => Overlaps(s, sp.a, sp.b)) && File.Exists(s.Path))
                          .OrderBy(s => s.Index).ToList();
            foreach (var c in chosen) _pinned.Add(c.Path);
        }
        if (chosen.Count == 0) throw new InvalidOperationException("Nothing has been captured yet.");

        string listFile = Path.Combine(Path.GetTempPath(), $"replaybar_{Guid.NewGuid():N}.txt");
        try
        {
            File.WriteAllLines(listFile,
                new[] { "ffconcat version 1.0" }.Concat(chosen.Select(c => $"file '{c.Path.Replace("\\", "/").Replace("'", "'\\''")}'")));

            Directory.CreateDirectory(_s.OutputFolder);
            string outPath = Path.Combine(_s.OutputFolder, $"{prefix}_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.mp4");
            for (int n = 2; File.Exists(outPath); n++)
                outPath = Path.Combine(_s.OutputFolder, $"{prefix}_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}_{n}.mp4");

            string audioArgs = withAudio ? "-map 0:a? -c:a copy" : "-an";
            string args = $"-hide_banner -loglevel error -y -f concat -safe 0 -i \"{listFile}\" -map 0:v -c:v copy {audioArgs} -movflags +faststart \"{outPath}\"";
            var r = await Task.Run(() => Ffmpeg.Run(args, 300_000));
            if (r.exitCode != 0 || !File.Exists(outPath))
            {
                Log.Write($"Save failed ({r.exitCode}): {r.stderr}");
                try { File.Delete(outPath); } catch { }
                throw new IOException("Saving failed: " + FirstLine(r.stderr));
            }
            Log.Write($"Saved {outPath} from {chosen.Count} segments");
            return outPath;
        }
        finally
        {
            try { File.Delete(listFile); } catch { }
            lock (_lock) foreach (var c in chosen) _pinned.Remove(c.Path);
        }
    }

    static string FirstLine(string s) =>
        (s ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).FirstOrDefault() ?? "unknown error";

    void Fire()
    {
        try { Changed?.Invoke(); } catch { }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _poll.Dispose();
        _pipelineGate.Wait(5000);
        StopPipelineCore();
    }
}
