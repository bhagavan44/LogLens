namespace LogLens.Core.Layout;

/// <summary>A size in device pixels.</summary>
public readonly record struct PixelSize(int Width, int Height);

/// <summary>
/// The size the main window opens at and the smallest it can be dragged to. Both are stated in device-independent pixels (DIPs, 96 per inch
/// at 100 % scale) and turned into device pixels with the monitor's scale, so the window looks the same size at 100 % and 200 %, and neither
/// is ever larger than the monitor's work area. Pure maths, unit-tested; the WinUI window only supplies the scale and the work area.
/// </summary>
public static class WindowSizing
{
    /// <summary>The width the window opens at, in DIPs.</summary>
    public const double PreferredWidth = 1280;

    /// <summary>The height the window opens at, in DIPs.</summary>
    public const double PreferredHeight = 800;

    /// <summary>
    /// The narrowest the window can be, in DIPs: the detail pane keeps its own minimum, and the grid and the filter bar still have room for
    /// their columns and controls.
    /// </summary>
    public const double MinimumWidth = 640;

    /// <summary>The shortest the window can be, in DIPs: the menu, the filter bar and the status bar still leave a few rows of events.</summary>
    public const double MinimumHeight = 420;

    /// <summary>The opening size in device pixels: the preferred size, within the work area and never below the minimum.</summary>
    /// <param name="scale">The monitor's scale: 1 at 100 %, 1.5 at 150 %.</param>
    /// <param name="workWidth">Width of the monitor's work area (the screen without the taskbar), in device pixels.</param>
    /// <param name="workHeight">Height of the work area, in device pixels.</param>
    public static PixelSize Initial(double scale, int workWidth, int workHeight)
    {
        var minimum = Minimum(scale, workWidth, workHeight);
        scale = Sanitise(scale);
        return new PixelSize(
            Math.Clamp(Round(PreferredWidth * scale), minimum.Width, Math.Max(minimum.Width, workWidth)),
            Math.Clamp(Round(PreferredHeight * scale), minimum.Height, Math.Max(minimum.Height, workHeight)));
    }

    /// <summary>The smallest size in device pixels: the minimum, or the whole work area where that is smaller (a small screen at a high scale).</summary>
    public static PixelSize Minimum(double scale, int workWidth, int workHeight)
    {
        scale = Sanitise(scale);
        return new PixelSize(
            Math.Min(Round(MinimumWidth * scale), Math.Max(1, workWidth)),
            Math.Min(Round(MinimumHeight * scale), Math.Max(1, workHeight)));
    }

    private static double Sanitise(double scale) => double.IsNaN(scale) || double.IsInfinity(scale) || scale <= 0 ? 1 : scale;

    private static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
}

/// <summary>
/// How big a dialog's content may be in the window it opens over. A dialog states the size it would like; when the window is smaller, the
/// content shrinks to what is left rather than running out of sight. Pure maths, unit-tested.
/// </summary>
public static class DialogSizing
{
    /// <summary>
    /// The size to give the content: <paramref name="preferred"/>, or <paramref name="available"/> when that is less, but never under
    /// <paramref name="floor"/> (below it the dialog scrolls instead, which beats a content area too small to use).
    /// </summary>
    public static double Fit(double preferred, double available, double floor)
    {
        if (double.IsNaN(available) || double.IsInfinity(available))
        {
            return preferred;
        }

        return Math.Min(preferred, Math.Max(available, Math.Min(floor, preferred)));
    }
}

/// <summary>Which parts of a folder path are shown when they don't all fit.</summary>
public static class PathFit
{
    /// <summary>
    /// How many parts to hide, from the top folder down, so that the others fit in <paramref name="available"/> together with the button for
    /// the hidden ones. The last part, the folder being shown, always stays.
    /// </summary>
    /// <param name="widths">The width of each part, top folder first.</param>
    /// <param name="hiddenButton">The width of the button that lists the hidden parts, there only when some are.</param>
    /// <param name="available">The width for all of it.</param>
    public static int HiddenParts(IReadOnlyList<double> widths, double hiddenButton, double available)
    {
        ArgumentNullException.ThrowIfNull(widths);
        var total = widths.Sum();
        if (total <= available)
        {
            return 0;
        }

        total += hiddenButton;
        var hidden = 0;
        while (hidden < widths.Count - 1 && total > available)
        {
            total -= widths[hidden++];
        }

        return hidden;
    }
}
