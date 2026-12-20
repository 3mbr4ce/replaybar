using System.Text.Json;

namespace ReplayBar;

public enum CaptureMode { Display, GameAuto, GameManual }

public sealed class AppSettings
{
    public CaptureMode Capture { get; set; } = CaptureMode.Display;
    /// <summary>Process name (e.g. "cs2.exe") for CaptureMode.GameManual.</summary>
    public string GameExe { get; set; } = "";
    public bool BufferEnabled { get; set; } = true;
    public int BufferSeconds { get; set; } = 60;
    /// <summary>Hotkeys as WinForms Keys values (modifiers | key); 0 = none.</summary>
    public int HotkeySave { get; set; } = (int)(Keys.Control | Keys.Shift | Keys.F9);
    public int HotkeyRecord { get; set; } = (int)(Keys.Control | Keys.Shift | Keys.F10);
    public int HotkeyConfirm { get; set; } = (int)(Keys.Control | Keys.Shift | Keys.F11);

    /// <summary>Buffer length actually used (0 when the buffer is switched off).</summary>
    public int EffectiveBufferSeconds => BufferEnabled ? BufferSeconds : 0;
    public int Height { get; set; } = 1080;
    public int Fps { get; set; } = 60;
    public bool RecordAudio { get; set; } = true;
    public int Display { get; set; } = 0;
    public string OutputFolder { get; set; } = "";
    /// <summary>Bar items left to right (or top to bottom). Ids: see BarGeometry.</summary>
    public List<string> BarItems { get; set; } = BarGeometry.Default.ToList();
    public bool BarVertical { get; set; }
    /// <summary>Keep the bar above all other windows (the pin button).</summary>
    public bool BarOnTop { get; set; } = true;
    public int BarX { get; set; } = int.MinValue;
    public int BarY { get; set; } = int.MinValue;

    public static readonly int[] Heights = { 720, 1080, 1440 };
    public static readonly int[] FpsOptions = { 30, 60 };

    public AppSettings Clone()
    {
        var c = (AppSettings)MemberwiseClone();
        c.BarItems = (BarItems ?? new List<string>()).ToList();
        return c;
    }

    public bool CaptureDiffers(AppSettings o) =>
        Height != o.Height || Fps != o.Fps || Display != o.Display || Capture != o.Capture ||
        !string.Equals(GameExe, o.GameExe, StringComparison.OrdinalIgnoreCase);

    public static string HotkeyText(int k)
    {
        if (k == 0) return "None";
        var keys = (Keys)k;
        var parts = new List<string>();
        if (keys.HasFlag(Keys.Control)) parts.Add("Ctrl");
        if (keys.HasFlag(Keys.Alt)) parts.Add("Alt");
        if (keys.HasFlag(Keys.Shift)) parts.Add("Shift");
        var code = keys & Keys.KeyCode;
        parts.Add(code switch
        {
            >= Keys.D0 and <= Keys.D9 => ((char)('0' + (code - Keys.D0))).ToString(),
            >= Keys.NumPad0 and <= Keys.NumPad9 => "Num " + (code - Keys.NumPad0),
            Keys.Oemtilde => "`", Keys.OemMinus => "-", Keys.Oemplus => "=", Keys.OemOpenBrackets => "[",
            Keys.Oem6 => "]", Keys.Oem5 => "\\", Keys.Oem1 => ";", Keys.Oem7 => "'", Keys.Oemcomma => ",",
            Keys.OemPeriod => ".", Keys.OemQuestion => "/", Keys.Next => "PageDown", Keys.Prior => "PageUp",
            Keys.Snapshot => "PrintScreen", Keys.Scroll => "ScrollLock",
            _ => code.ToString(),
        });
        return string.Join(" + ", parts);
    }

    public void Normalize()
    {
        if (BufferSeconds <= 0) { BufferEnabled = false; BufferSeconds = 60; } // settings from v1.0/1.1 used 0 = off
        BufferSeconds = Math.Clamp(BufferSeconds, 5, 300);
        if (Array.IndexOf(Heights, Height) < 0) Height = 1080;
        if (Array.IndexOf(FpsOptions, Fps) < 0) Fps = 60;
        if (Display < 0) Display = 0;
        GameExe = (GameExe ?? "").Trim();
        if (!Enum.IsDefined(Capture)) Capture = CaptureMode.Display;
        BarItems = BarGeometry.Clean(BarItems);
        if (string.IsNullOrWhiteSpace(OutputFolder))
            OutputFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "ReplayBar");
    }

    /// <summary>Video bitrate in kbit/s for the chosen resolution and frame rate.</summary>
    public int VideoBitrateKbps => (Height, Fps) switch
    {
        (720, 30) => 8000,
        (720, _) => 12000,
        (1080, 30) => 12000,
        (1080, _) => 20000,
        (1440, 30) => 20000,
        _ => 32000,
    };

    static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    public static AppSettings Load()
    {
        AppSettings s = null;
        try
        {
            if (File.Exists(AppPaths.SettingsFile))
                s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(AppPaths.SettingsFile), JsonOpts);
        }
        catch (Exception ex) { Log.Write("Settings load failed: " + ex.Message); }
        s ??= new AppSettings();
        s.Normalize();
        return s;
    }

    public void Save()
    {
        try { File.WriteAllText(AppPaths.SettingsFile, JsonSerializer.Serialize(this, JsonOpts)); }
        catch (Exception ex) { Log.Write("Settings save failed: " + ex.Message); }
    }
}

public static class AppPaths
{
    /// <summary>Folder for ffmpeg, the rolling buffer and the log.</summary>
    public static string DataDir { get; private set; }
    public static string SettingsFile { get; private set; }
    public static string BufferRoot => Path.Combine(DataDir, "buffer");

    public static void Init()
    {
        DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ReplayBar");
        Directory.CreateDirectory(DataDir);

        // Settings live in %LOCALAPPDATA%\ReplayBar. Older versions kept them next to the exe: move that file over once.
        SettingsFile = Path.Combine(DataDir, "ReplayBar.settings.json");
        string old = Path.Combine(AppContext.BaseDirectory, "ReplayBar.settings.json");
        try
        {
            if (File.Exists(old))
            {
                if (!File.Exists(SettingsFile)) File.Copy(old, SettingsFile);
                File.Delete(old);
            }
        }
        catch { }
    }
}

public static class Log
{
    static readonly object Gate = new();
    static string _file;

    public static string FilePath => _file;

    public static void Init()
    {
        _file = Path.Combine(AppPaths.DataDir, "replaybar.log");
        try
        {
            if (File.Exists(_file) && new FileInfo(_file).Length > 2_000_000)
                File.Delete(_file);
        }
        catch { }
    }

    public static void Write(string msg)
    {
        if (_file == null) return;
        lock (Gate)
        {
            try { File.AppendAllText(_file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {msg}{Environment.NewLine}"); }
            catch { }
        }
    }
}
