using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using LogLens.Core.Layout;

namespace LogLens.Desktop.Views;

/// <summary>
/// The size of the window (UX-8). <see cref="WindowSizing"/> works in device pixels and Avalonia sizes windows in DIPs, so its results are
/// divided by the scale of the screen.
/// </summary>
public sealed partial class MainWindow
{
    /// <summary>The screen the window is on, or will open on. X11 can have screens without calling one of them the main screen.</summary>
    private Screen? CurrentScreen => Screens.ScreenFromWindow(this) ?? Screens.Primary ?? Screens.All.FirstOrDefault();

    /// <summary>Opens the window at its preferred size, centred on the main screen and no larger than its work area.</summary>
    private void ApplyInitialSize()
    {
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ScalingChanged += (_, _) => ApplyMinimumSize();
        Opened += (_, _) => FitFrame();
        if (CurrentScreen is { } screen)
        {
            var size = WindowSizing.Initial(screen.Scaling, screen.WorkingArea.Width, screen.WorkingArea.Height);
            (Width, Height) = (size.Width / screen.Scaling, size.Height / screen.Scaling);
        }
        else
        {
            (Width, Height) = (WindowSizing.PreferredWidth, WindowSizing.PreferredHeight);
        }

        ApplyMinimumSize();
    }

    /// <summary>Sets the smallest size the window can be dragged to: less than usual only on a screen that is smaller than that.</summary>
    private void ApplyMinimumSize()
    {
        (MinWidth, MinHeight) = (WindowSizing.MinimumWidth, WindowSizing.MinimumHeight);
        if (CurrentScreen is { } screen)
        {
            var size = WindowSizing.Minimum(screen.Scaling, screen.WorkingArea.Width, screen.WorkingArea.Height);
            (MinWidth, MinHeight) = (size.Width / screen.Scaling, size.Height / screen.Scaling);
        }
    }

    /// <summary>
    /// The size of the title bar and borders is only known once the window is open. If they push it over the edge of the work area, the
    /// window is made that much smaller and moved back in.
    /// </summary>
    private void FitFrame()
    {
        if (FrameSize is not { } frame || WindowState != WindowState.Normal || CurrentScreen is not { } screen)
        {
            return;
        }

        var work = screen.WorkingArea.Size.ToSize(screen.Scaling);
        var over = new Size(Math.Max(0, frame.Width - work.Width), Math.Max(0, frame.Height - work.Height));
        if (over == default)
        {
            return;
        }

        (Width, Height) = (Math.Max(MinWidth, ClientSize.Width - over.Width), Math.Max(MinHeight, ClientSize.Height - over.Height));
        Position = new PixelPoint(
            over.Width > 0 ? screen.WorkingArea.X : Position.X,
            over.Height > 0 ? screen.WorkingArea.Y : Position.Y);
    }
}
