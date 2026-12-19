using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;

namespace ReplayBar;

/// <summary>
/// Finds or unpacks ffmpeg.exe. The release build appends a gzip'd ffmpeg.exe to the end of
/// ReplayBar.exe, followed by an 8-byte length and an 8-byte magic marker.
/// </summary>
public static class Ffmpeg
{
    const string Magic = "RBFFMPG1";

    public static string ExePath { get; private set; }
    public static string VideoEncoder { get; private set; } = "libx264";

    public static bool Ensure(out string error)
    {
        error = null;
        try
        {
            // 1. ffmpeg.exe next to ReplayBar.exe wins (lets users drop in their own build).
            string side = Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe");
            if (File.Exists(side)) { ExePath = side; return true; }

            // 2. Payload appended to our own exe.
            string self = Environment.ProcessPath;
            using var fs = new FileStream(self, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (fs.Length > 16)
            {
                var tail = new byte[16];
                fs.Seek(-16, SeekOrigin.End);
                fs.ReadExactly(tail);
                if (Encoding.ASCII.GetString(tail, 8, 8) == Magic)
                {
                    long len = BitConverter.ToInt64(tail, 0);
                    long start = fs.Length - 16 - len;
                    string dir = Path.Combine(AppPaths.DataDir, "ffmpeg");
                    Directory.CreateDirectory(dir);
                    string target = Path.Combine(dir, $"ffmpeg-{len:x}.exe");
                    if (!File.Exists(target))
                    {
                        foreach (var old in Directory.GetFiles(dir, "ffmpeg-*.exe"))
                            try { File.Delete(old); } catch { }
                        string tmp = target + ".part";
                        fs.Seek(start, SeekOrigin.Begin);
                        using (var limited = new SubStream(fs, len))
                        using (var gz = new GZipStream(limited, CompressionMode.Decompress))
                        using (var outFs = File.Create(tmp))
                            gz.CopyTo(outFs, 1 << 20);
                        File.Move(tmp, target, true);
                    }
                    ExePath = target;
                    return true;
                }
            }

            // 3. ffmpeg on PATH (dev builds).
            foreach (var p in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                try
                {
                    string c = Path.Combine(p.Trim(), "ffmpeg.exe");
                    if (File.Exists(c)) { ExePath = c; return true; }
                }
                catch { }
            }
            error = "ffmpeg.exe was not found inside ReplayBar.exe or next to it.";
            return false;
        }
        catch (Exception ex)
        {
            error = "Could not unpack ffmpeg: " + ex.Message;
            return false;
        }
    }

    /// <summary>Pick the first hardware H.264 encoder that works, else libx264.</summary>
    public static void DetectEncoder()
    {
        foreach (var enc in new[] { "h264_nvenc", "h264_amf", "h264_qsv" })
        {
            var r = Run($"-hide_banner -loglevel error -f lavfi -i color=c=black:s=1280x720:r=30 -frames:v 5 -pix_fmt nv12 -c:v {enc} -f null -", 15000);
            if (r.exitCode == 0)
            {
                VideoEncoder = enc;
                Log.Write("Encoder: " + enc);
                return;
            }
        }
        VideoEncoder = "libx264";
        Log.Write("Encoder: libx264 (no hardware encoder available)");
    }

    public static string EncoderDisplayName => VideoEncoder switch
    {
        "h264_nvenc" => "NVIDIA NVENC",
        "h264_amf" => "AMD AMF",
        "h264_qsv" => "Intel Quick Sync",
        _ => "CPU (x264)",
    };

    public static string VideoCodecArgs(int kbps, int fps)
    {
        int g = fps; // one keyframe per second, matches the 1 s buffer segments
        string rate = $"-b:v {kbps}k -maxrate {kbps}k -bufsize {kbps * 2}k";
        return VideoEncoder switch
        {
            "h264_nvenc" => $"-c:v h264_nvenc -preset p4 -rc cbr {rate} -g {g} -bf 0",
            "h264_amf" => $"-c:v h264_amf -usage lowlatency -quality speed -rc cbr {rate} -g {g} -bf 0",
            "h264_qsv" => $"-c:v h264_qsv -preset veryfast {rate} -g {g} -bf 0",
            _ => $"-c:v libx264 -preset veryfast -tune zerolatency {rate} -g {g} -bf 0",
        };
    }

    public static string PixFmt => VideoEncoder == "libx264" ? "yuv420p" : "nv12";

    public static ProcessStartInfo StartInfo(string args, bool redirectStdin = false) => new()
    {
        FileName = ExePath,
        Arguments = args,
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardError = true,
        RedirectStandardOutput = true,
        RedirectStandardInput = redirectStdin,
        StandardErrorEncoding = Encoding.UTF8,
    };

    public static (int exitCode, string stderr) Run(string args, int timeoutMs)
    {
        try
        {
            using var p = Process.Start(StartInfo(args));
            JobObject.Assign(p);
            var err = new StringBuilder();
            p.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (err) err.AppendLine(e.Data); };
            p.OutputDataReceived += (_, _) => { };
            p.BeginErrorReadLine();
            p.BeginOutputReadLine();
            if (!p.WaitForExit(timeoutMs))
            {
                try { p.Kill(true); } catch { }
                return (-1, "timeout");
            }
            p.WaitForExit();
            lock (err) return (p.ExitCode, err.ToString());
        }
        catch (Exception ex)
        {
            return (-1, ex.Message);
        }
    }

    sealed class SubStream : Stream
    {
        readonly Stream _s; long _left;
        public SubStream(Stream s, long len) { _s = s; _left = len; }
        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_left <= 0) return 0;
            int n = _s.Read(buffer, offset, (int)Math.Min(count, _left));
            _left -= n;
            return n;
        }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long o, SeekOrigin so) => throw new NotSupportedException();
        public override void SetLength(long v) => throw new NotSupportedException();
        public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
    }
}

/// <summary>Kills all child ffmpeg processes when ReplayBar exits or crashes.</summary>
public static class JobObject
{
    static IntPtr _job;

    public static void Assign(Process p)
    {
        try
        {
            if (_job == IntPtr.Zero)
            {
                _job = CreateJobObject(IntPtr.Zero, null);
                var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
                info.BasicLimitInformation.LimitFlags = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                int len = Marshal.SizeOf(info);
                IntPtr ptr = Marshal.AllocHGlobal(len);
                Marshal.StructureToPtr(info, ptr, false);
                SetInformationJobObject(_job, 9, ptr, (uint)len);
                Marshal.FreeHGlobal(ptr);
            }
            AssignProcessToJobObject(_job, p.Handle);
        }
        catch { }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr a, string name);
    [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job, int cls, IntPtr info, uint len);
    [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr proc);

    [StructLayout(LayoutKind.Sequential)]
    struct JOBOBJECT_BASIC_LIMIT_INFORMATION
    {
        public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass, SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct IO_COUNTERS { public ulong a, b, c, d, e, f; }

    [StructLayout(LayoutKind.Sequential)]
    struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    {
        public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
        public IO_COUNTERS IoInfo;
        public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
    }
}
