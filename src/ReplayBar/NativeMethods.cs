using System.Runtime.InteropServices;

namespace ReplayBar;

static class NativeMethods
{
    const uint WDA_EXCLUDEFROMCAPTURE = 0x11;

    /// <summary>Keeps a window (the bar, the settings) out of screen captures and recordings.</summary>
    public static void ExcludeFromCapture(IntPtr hwnd)
    {
        try { SetWindowDisplayAffinity(hwnd, WDA_EXCLUDEFROMCAPTURE); } catch { }
    }

    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
}
