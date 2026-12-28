using System.Runtime.InteropServices;

namespace LogLens.Desktop.Services;

/// <summary>
/// Lets the running LogLens come to the front on Windows when a second launch hands it a file: only the process in the foreground, here the
/// one just started, may allow that. Without it the window only blinks on the taskbar. Linux has <see cref="X11Focus"/> for the same.
/// </summary>
internal static class WindowsForeground
{
    /// <summary>Lets process <paramref name="processId"/> take the foreground; does nothing on other systems.</summary>
    public static void Allow(int processId)
    {
        if (OperatingSystem.IsWindows())
        {
            _ = AllowSetForegroundWindow(processId);
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int processId);
}
