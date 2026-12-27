namespace LogLens.Core.Layout;

/// <summary>Where a tab goes while it is dragged along the tab strip (FR-O2).</summary>
public static class TabDrag
{
    /// <summary>
    /// The place the tab at <paramref name="dragged"/> should take with the pointer at <paramref name="pointer"/>. It passes a neighbour once
    /// the pointer is over the space it would then have, so tabs of different widths don't swap back and forth under a pointer that stays still.
    /// </summary>
    /// <param name="widths">The widths of the tabs, from left to right.</param>
    /// <param name="dragged">The place of the dragged tab now.</param>
    /// <param name="pointer">The pointer, measured from the left edge of the first tab.</param>
    public static int Target(IReadOnlyList<double> widths, int dragged, double pointer)
    {
        ArgumentNullException.ThrowIfNull(widths);
        ArgumentOutOfRangeException.ThrowIfNegative(dragged);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(dragged, widths.Count);

        var left = widths.Take(dragged).Sum();
        var target = dragged;
        var end = left + widths[dragged];
        while (target < widths.Count - 1 && pointer > end + Math.Max(widths[target + 1] - widths[dragged], widths[target + 1] / 2))
        {
            target++;
            end += widths[target];
        }

        if (target > dragged)
        {
            return target;
        }

        while (target > 0 && pointer < left - Math.Max(widths[target - 1] - widths[dragged], widths[target - 1] / 2))
        {
            target--;
            left -= widths[target];
        }

        return target;
    }
}
