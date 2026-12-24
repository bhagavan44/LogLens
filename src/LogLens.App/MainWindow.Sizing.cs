using LogLens.App.Services;
using LogLens.Core.Layout;
using Microsoft.UI.Windowing;
using Windows.Graphics;

namespace LogLens.App;

/// <summary>
/// The size of the window. It is stated in DIPs and scaled for the monitor (see <see cref="WindowSizing"/>), so it opens the same size at any
/// display scale, fits the monitor, and cannot be dragged smaller than the minimum.
/// </summary>
public sealed partial class MainWindow
{
    /// <summary>Opens the window at its preferred size, scaled for the monitor it is on and kept inside that monitor's work area.</summary>
    private void ApplyInitialSize()
    {
        var work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        var scale = NativeMethods.GetScale(WinRT.Interop.WindowNative.GetWindowHandle(this));
        var size = WindowSizing.Initial(scale, work.Width, work.Height);

        // Keep the position Windows chose, unless the larger window would run off the work area.
        var position = AppWindow.Position;
        var x = Math.Clamp(position.X, work.X, Math.Max(work.X, work.X + work.Width - size.Width));
        var y = Math.Clamp(position.Y, work.Y, Math.Max(work.Y, work.Y + work.Height - size.Height));
        AppWindow.MoveAndResize(new RectInt32(x, y, size.Width, size.Height));
        ApplyMinimumSize(scale);
    }

    /// <summary>
    /// Sets the smallest size the window can be dragged to, in the pixels of the monitor it is on. It runs again when the scale changes
    /// (the window moved to another monitor, or the scale was changed in Settings), because the limit is in device pixels.
    /// </summary>
    private void ApplyMinimumSize(double scale)
    {
        if (AppWindow.Presenter is not OverlappedPresenter presenter)
        {
            return;
        }

        var work = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        var minimum = WindowSizing.Minimum(scale, work.Width, work.Height);
        presenter.PreferredMinimumWidth = minimum.Width;
        presenter.PreferredMinimumHeight = minimum.Height;
    }

    private void OnWindowScaleChanged() => ApplyMinimumSize(Root.XamlRoot?.RasterizationScale ?? NativeMethods.GetScale(WinRT.Interop.WindowNative.GetWindowHandle(this)));
}
