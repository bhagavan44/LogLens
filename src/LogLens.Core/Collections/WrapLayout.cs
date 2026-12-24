namespace LogLens.Core.Collections;

/// <summary>Where a wrapped item goes: its left edge and width, and the top and height of the line it is on.</summary>
public readonly record struct WrapSlot(double X, double Y, double Width, double Height);

/// <summary>Places items left to right and starts a new line when the next one does not fit (the filter rows, FR-S1).</summary>
public static class WrapLayout
{
    // Layout rounding at fractional display scales may give the arrange pass a hair less than the measure pass asked for.
    private const double Tolerance = 0.5;

    /// <summary>
    /// A slot for every item, and the size they take together. An item with no width (a collapsed element) takes no spacing and never
    /// starts a line; one wider than <paramref name="available"/> gets a line of its own, cut to that width.
    /// </summary>
    public static (WrapSlot[] Slots, double Width, double Height) Arrange(
        IReadOnlyList<(double Width, double Height)> items, double available, double spacing, double lineSpacing)
    {
        ArgumentNullException.ThrowIfNull(items);
        var slots = new WrapSlot[items.Count];
        double x = 0, y = 0, lineHeight = 0, widest = 0;
        var lineStart = 0;

        for (var i = 0; i < items.Count; i++)
        {
            var (width, height) = items[i];
            if (width <= 0)
            {
                slots[i] = new WrapSlot(x, 0, 0, 0);
                continue;
            }

            width = Math.Min(width, available);
            var left = x > 0 ? x + spacing : 0;
            if (x > 0 && left + width > available + Tolerance)
            {
                CloseLine(i);
                y += lineHeight + lineSpacing;
                lineStart = i;
                lineHeight = 0;
                left = 0;
            }

            slots[i] = new WrapSlot(left, y, width, height);
            x = left + width;
            widest = Math.Max(widest, x);
            lineHeight = Math.Max(lineHeight, height);
        }

        CloseLine(items.Count);
        return (slots, widest, widest > 0 ? y + lineHeight : 0);

        // Every item of a line gets the line's top and height, so each one's own vertical alignment applies within it.
        void CloseLine(int end)
        {
            for (var i = lineStart; i < end; i++)
            {
                slots[i] = slots[i] with { Y = y, Height = lineHeight };
            }
        }
    }
}
