namespace LogLens.Core.Collections;

/// <summary>How wide the detail pane is (FR-D6): two fifths of the window until the user sizes it, and never so wide the list is lost.</summary>
public static class DetailPaneSize
{
    public const double MinWidth = 280;

    /// <summary>What a sized pane leaves the event list, when the window has room for both.</summary>
    public const double MinListWidth = 320;

    /// <summary>The widest the automatic size gets; the user can drag past it.</summary>
    public const double MaxAutomaticWidth = 640;

    private const double AutomaticShare = 0.4;

    /// <summary>
    /// The pane's width in a window <paramref name="available"/> wide. <paramref name="chosen"/> is the width the user gave it, null for the
    /// automatic one. A narrow window squeezes a chosen width for now; the choice itself is kept.
    /// </summary>
    public static double Width(double? chosen, double available)
        => chosen is { } width
            ? Math.Clamp(width, MinWidth, Max(available))
            : Math.Clamp(available * AutomaticShare, MinWidth, MaxAutomaticWidth);

    /// <summary>The widest the pane can be in a window <paramref name="available"/> wide.</summary>
    public static double Max(double available) => Math.Max(MinWidth, available - MinListWidth);
}
