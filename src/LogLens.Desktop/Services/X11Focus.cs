using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace LogLens.Desktop.Services;

/// <summary>
/// Brings a window to the front on X11, and on Wayland through XWayland, when the user opened a file with a second launch. Window managers keep
/// a program from taking the focus from what the user does, and compare times for that: a request that is older than the last key press in
/// another window only makes the taskbar blink. Avalonia sends the time of the last input LogLens itself had, which is always older. The user
/// has just started LogLens, so the right time is now. The window manager still decides.
/// </summary>
internal static class X11Focus
{
    private const int PropertyNotify = 28;
    private const int ClientMessage = 33;
    private const nint PropertyChangeMask = 1 << 22;
    private const nint SubstructureNotifyMask = 1 << 19;
    private const nint SubstructureRedirectMask = 1 << 20;

    /// <summary>Asks the window manager to activate <paramref name="window"/>. False where there is no X11, or no window manager that knows the request.</summary>
    public static bool TryActivate(Window window)
        => OperatingSystem.IsLinux() && window.TryGetPlatformHandle() is { HandleDescriptor: "XID", Handle: var handle } && TryActivate(handle);

    private static bool TryActivate(nint window)
    {
        try
        {
            // A connection of its own: the events of Avalonia's belong to Avalonia.
            var display = XOpenDisplay(null);
            if (display == 0)
            {
                return false;
            }

            try
            {
                var root = XDefaultRootWindow(display);
                var request = XInternAtom(display, "_NET_ACTIVE_WINDOW", onlyIfExists: true);
                if (request == 0 || !Supports(display, root, request))
                {
                    return false;
                }

                var message = new ClientMessageEvent
                {
                    Type = ClientMessage,
                    Window = window,
                    MessageType = request,
                    Format = 32,
                    Source = 1, // an application, not a taskbar
                    Time = ServerTime(display, root),
                };
                _ = XSendEvent(display, root, false, SubstructureRedirectMask | SubstructureNotifyMask, ref message);
                return true;
            }
            finally
            {
                _ = XCloseDisplay(display); // sends what is waiting
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
    }

    private static bool Supports(nint display, nint root, nint request)
    {
        const nint AtomType = 4;
        if (XGetWindowProperty(display, root, XInternAtom(display, "_NET_SUPPORTED", false), 0, 1024, false, AtomType, out _, out _, out var count, out _, out var data) != 0 || data == 0)
        {
            return false;
        }

        var atoms = new nint[(int)count];
        Marshal.Copy(data, atoms, 0, atoms.Length);
        _ = XFree(data);
        return atoms.Contains(request);
    }

    /// <summary>The server has no call that tells its time. It stamps the news of a changed property, so change one of a window made for that.</summary>
    private static nint ServerTime(nint display, nint root)
    {
        const nint StringType = 31;
        var window = XCreateSimpleWindow(display, root, 0, 0, 1, 1, 0, 0, 0);
        _ = XSelectInput(display, window, PropertyChangeMask);
        _ = XChangeProperty(display, window, XInternAtom(display, "WM_NAME", false), StringType, 8, 0, [], 0);
        PropertyEvent e;
        do
        {
            _ = XNextEvent(display, out e);
        }
        while (e.Type != PropertyNotify);

        _ = XDestroyWindow(display, window);
        return e.Time;
    }

    // XEvent is a union of 24 longs, so each of these is that large.

    [StructLayout(LayoutKind.Sequential, Size = 192)]
    private struct PropertyEvent
    {
        public int Type;
        public nint Serial;
        public int SendEvent;
        public nint Display;
        public nint Window;
        public nint Atom;
        public nint Time;
    }

    [StructLayout(LayoutKind.Sequential, Size = 192)]
    private struct ClientMessageEvent
    {
        public int Type;
        public nint Serial;
        public int SendEvent;
        public nint Display;
        public nint Window;
        public nint MessageType;
        public int Format;
        public nint Source;
        public nint Time;
    }

    private const string Xlib = "libX11.so.6";

    [DllImport(Xlib)]
    private static extern nint XOpenDisplay(string? name);

    [DllImport(Xlib)]
    private static extern int XCloseDisplay(nint display);

    [DllImport(Xlib)]
    private static extern nint XDefaultRootWindow(nint display);

    [DllImport(Xlib)]
    private static extern nint XInternAtom(nint display, string name, bool onlyIfExists);

    [DllImport(Xlib)]
    private static extern int XGetWindowProperty(nint display, nint window, nint property, nint offset, nint length, bool delete, nint requestedType,
        out nint type, out int format, out nint count, out nint bytesAfter, out nint data);

    [DllImport(Xlib)]
    private static extern int XFree(nint data);

    [DllImport(Xlib)]
    private static extern nint XCreateSimpleWindow(nint display, nint parent, int x, int y, uint width, uint height, uint borderWidth, nint border, nint background);

    [DllImport(Xlib)]
    private static extern int XSelectInput(nint display, nint window, nint eventMask);

    [DllImport(Xlib)]
    private static extern int XChangeProperty(nint display, nint window, nint property, nint type, int format, int mode, byte[] data, int elements);

    [DllImport(Xlib)]
    private static extern int XNextEvent(nint display, out PropertyEvent e);

    [DllImport(Xlib)]
    private static extern int XDestroyWindow(nint display, nint window);

    [DllImport(Xlib)]
    private static extern int XSendEvent(nint display, nint window, bool propagate, nint eventMask, ref ClientMessageEvent e);
}
