using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace MyRec;

/// <summary>Finds the game window to capture in the game-only modes.</summary>
public static class GameDetector
{
    // Apps that often run fullscreen but aren't games.
    static readonly HashSet<string> NotGames = new(StringComparer.OrdinalIgnoreCase)
    {
        "explorer", "chrome", "msedge", "firefox", "opera", "opera_gx", "brave", "vivaldi", "iexplore",
        "vlc", "mpc-hc64", "mpc-hc", "mpc-be64", "PotPlayerMini64", "wmplayer", "Video.UI", "Microsoft.Media.Player",
        "ApplicationFrameHost", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "SearchApp",
        "LockApp", "TextInputHost", "dwm", "Taskmgr", "mstsc", "msrdc", "obs64", "Discord", "Spotify",
        "steamwebhelper", "EpicGamesLauncher", "Teams", "ms-teams", "Zoom", "POWERPNT", "devenv", "Code",
        "ReplayBar", "MYREC",
    };

    static readonly HashSet<string> ShellClasses = new(StringComparer.Ordinal)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow",
    };

    /// <summary>Returns the window to capture right now, or null. Only the active (foreground) window counts,
    /// so nothing is captured while you are alt-tabbed out of the game.</summary>
    public static CaptureTarget Detect(AppSettings s)
    {
        IntPtr hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero || IsIconic(hwnd)) return null;
        GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == 0 || pid == Environment.ProcessId) return null;
        if (ShellClasses.Contains(ClassName(hwnd))) return null;

        string name;
        try { using var proc = Process.GetProcessById((int)pid); name = proc.ProcessName; }
        catch { return null; }

        if (!GetWindowRect(hwnd, out RECT wr)) return null;
        var win = Rectangle.FromLTRB(wr.Left, wr.Top, wr.Right, wr.Bottom);
        var mon = Screen.FromHandle(hwnd).Bounds;
        bool fullscreen = win.Left <= mon.Left && win.Top <= mon.Top && win.Right >= mon.Right && win.Bottom >= mon.Bottom;

        if (s.Capture == CaptureMode.GameAuto)
        {
            if (!fullscreen || NotGames.Contains(name)) return null;
            return new CaptureTarget(OutputIndex(mon), mon, mon, name + ".exe", (int)pid);
        }

        if (s.Capture == CaptureMode.GameManual)
        {
            string want = Path.GetFileNameWithoutExtension(s.GameExe ?? "");
            if (want.Length == 0 || !string.Equals(want, name, StringComparison.OrdinalIgnoreCase)) return null;
            Rectangle region = mon;
            if (!fullscreen)
            {
                // Windowed game: capture its client area (without the title bar).
                if (GetClientRect(hwnd, out RECT cr))
                {
                    var pt = new POINT();
                    ClientToScreen(hwnd, ref pt);
                    region = new Rectangle(pt.X, pt.Y, cr.Right - cr.Left, cr.Bottom - cr.Top);
                }
                // A window spanning two monitors: use the monitor it is mostly on.
                region = Rectangle.Intersect(region, mon);
            }
            if (region.Width < 64 || region.Height < 64) return null;
            return new CaptureTarget(OutputIndex(mon), mon, region, name + ".exe", (int)pid);
        }
        return null;
    }

    static int OutputIndex(Rectangle monitor)
    {
        var screens = Screen.AllScreens;
        for (int i = 0; i < screens.Length; i++)
            if (screens[i].Bounds == monitor) return i;
        return 0;
    }

    /// <summary>Running apps that have a visible window, for the manual game picker.</summary>
    public static List<(string exe, string title)> RunningApps()
    {
        var list = new List<(string, string)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (p.Id == Environment.ProcessId || p.MainWindowHandle == IntPtr.Zero) continue;
                string title = p.MainWindowTitle;
                if (string.IsNullOrWhiteSpace(title)) continue;
                string exe = p.ProcessName + ".exe";
                if (p.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase)) continue;
                if (seen.Add(exe)) list.Add((exe, title));
            }
            catch { }
            finally { p.Dispose(); }
        }
        // Likely games first, then the rest alphabetically.
        return list.OrderBy(x => NotGames.Contains(Path.GetFileNameWithoutExtension(x.Item1)) ? 1 : 0)
                   .ThenBy(x => x.Item1, StringComparer.OrdinalIgnoreCase).ToList();
    }

    static string ClassName(IntPtr h)
    {
        var sb = new StringBuilder(256);
        GetClassName(h, sb, sb.Capacity);
        return sb.ToString();
    }

    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
}
