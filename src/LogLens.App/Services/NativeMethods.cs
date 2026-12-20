using System.Runtime.InteropServices;

namespace LogLens.App.Services;

/// <summary>The few Win32 calls WinUI has no API for.</summary>
internal static class NativeMethods
{
    /// <summary>Lets process <paramref name="processId"/> take the foreground (only the foreground process may grant this).</summary>
    public static void AllowForeground(int processId) => _ = AllowSetForegroundWindow(processId);

    /// <summary>Brings a window to the front; works when this process was allowed to (see <see cref="AllowForeground"/>).</summary>
    public static void BringToFront(IntPtr hwnd) => _ = SetForegroundWindow(hwnd);

    /// <summary>A plain error box, for failures before any window exists (a bad command line).</summary>
    public static void ShowError(string title, string message) => _ = MessageBoxW(IntPtr.Zero, message, title, 0x10 /* MB_ICONERROR */);

    /// <summary>
    /// The display scale of the monitor a window is on: 1 at 100 %, 1.5 at 150 %. 1 when it cannot be read. It asks the monitor, not the
    /// window: while a window is still being created its own DPI can read 96 on a monitor that is scaled.
    /// </summary>
    public static double GetScale(IntPtr hwnd)
    {
        var monitor = MonitorFromWindow(hwnd, 2 /* MONITOR_DEFAULTTONEAREST */);
        if (monitor != IntPtr.Zero && GetDpiForMonitor(monitor, 0 /* MDT_EFFECTIVE_DPI */, out var dpiX, out _) == 0 && dpiX > 0)
        {
            return dpiX / 96.0;
        }

        var dpi = GetDpiForWindow(hwnd);
        return dpi > 0 ? dpi / 96.0 : 1;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr hwnd, string text, string caption, uint type);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hwnd);
}
