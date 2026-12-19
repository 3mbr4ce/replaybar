using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Pipes;
using NAudio.Wave;

namespace ReplayBar;

/// <summary>
/// Captures what the default playback device plays (WASAPI loopback) and streams it as raw PCM
/// into a named pipe that ffmpeg reads as an input. Silence is filled in when nothing is playing
/// (loopback delivers no data then), so audio stays in step with the video clock.
/// </summary>
public sealed class LoopbackAudio : IDisposable
{
    readonly WasapiLoopbackCapture _cap;
    readonly NamedPipeServerStream _pipe;
    readonly BlockingCollection<byte[]> _queue = new(512);
    readonly Thread _writer;
    readonly int _bytesPerSec, _blockAlign;
    volatile bool _connected, _stopping;

    public string PipePath { get; }
    public string FfmpegFormat { get; }
    public int SampleRate { get; }
    public int Channels { get; }

    static readonly Guid IeeeFloat = new("00000003-0000-0010-8000-00aa00389b71");
    static readonly Guid Pcm = new("00000001-0000-0010-8000-00aa00389b71");

    public static LoopbackAudio TryCreate()
    {
        try { return new LoopbackAudio(); }
        catch (Exception ex)
        {
            Log.Write("System audio capture unavailable: " + ex.Message);
            return null;
        }
    }

    LoopbackAudio()
    {
        _cap = new WasapiLoopbackCapture();
        var wf = _cap.WaveFormat;
        bool isFloat = wf.Encoding == WaveFormatEncoding.IeeeFloat ||
                       (wf is WaveFormatExtensible ext && ext.SubFormat == IeeeFloat);
        bool isPcm = wf.Encoding == WaveFormatEncoding.Pcm ||
                     (wf is WaveFormatExtensible ext2 && ext2.SubFormat == Pcm);
        FfmpegFormat = (isFloat, isPcm, wf.BitsPerSample) switch
        {
            (true, _, 32) => "f32le",
            (true, _, 64) => "f64le",
            (_, true, 16) => "s16le",
            (_, true, 24) => "s24le",
            (_, true, 32) => "s32le",
            _ => throw new NotSupportedException($"Unsupported mix format {wf}"),
        };
        SampleRate = wf.SampleRate;
        Channels = wf.Channels;
        _blockAlign = wf.BlockAlign;
        _bytesPerSec = wf.AverageBytesPerSecond;

        string name = "replaybar_audio_" + Guid.NewGuid().ToString("N");
        PipePath = @"\\.\pipe\" + name;
        _pipe = new NamedPipeServerStream(name, PipeDirection.Out, 1, PipeTransmissionMode.Byte,
            PipeOptions.None, 0, 1 << 20);

        _cap.DataAvailable += (_, e) =>
        {
            if (!_connected || e.BytesRecorded <= 0) return;
            var b = new byte[e.BytesRecorded];
            Buffer.BlockCopy(e.Buffer, 0, b, 0, e.BytesRecorded);
            _queue.TryAdd(b);
        };
        _cap.RecordingStopped += (_, e) =>
        {
            if (e.Exception != null) Log.Write("Loopback stopped: " + e.Exception.Message);
        };

        _writer = new Thread(WriterLoop) { IsBackground = true, Name = "AudioPipeWriter" };
        Log.Write($"Loopback audio: {wf.SampleRate} Hz, {wf.Channels} ch, {FfmpegFormat}");
    }

    public void Start()
    {
        _cap.StartRecording();
        _writer.Start();
    }

    void WriterLoop()
    {
        try
        {
            _pipe.WaitForConnection();
            if (_stopping) return;
            _connected = true;
            var sw = Stopwatch.StartNew();
            long sent = 0;
            long slack = _bytesPerSec * 60 / 1000; // allow 60 ms of jitter before filling silence
            byte[] zeros = new byte[_bytesPerSec / 10 / _blockAlign * _blockAlign];

            while (!_stopping)
            {
                if (_queue.TryTake(out var buf, 15))
                {
                    _pipe.Write(buf, 0, buf.Length);
                    sent += buf.Length;
                }
                long expected = (long)(sw.Elapsed.TotalSeconds * _bytesPerSec);
                long missing = expected - sent;
                while (missing > slack && !_stopping)
                {
                    int n = (int)Math.Min(zeros.Length, missing / _blockAlign * _blockAlign);
                    if (n <= 0) break;
                    _pipe.Write(zeros, 0, n);
                    sent += n;
                    missing -= n;
                }
            }
        }
        catch (Exception ex)
        {
            if (!_stopping) Log.Write("Audio pipe closed: " + ex.Message);
        }
    }

    public void Dispose()
    {
        _stopping = true;
        try { _cap.StopRecording(); } catch { }
        try { _cap.Dispose(); } catch { }
        try { _pipe.Dispose(); } catch { }
        _queue.CompleteAdding();
    }
}
