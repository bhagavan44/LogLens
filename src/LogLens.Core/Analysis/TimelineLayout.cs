using LogLens.Core.Filtering;

namespace LogLens.Core.Analysis;

/// <summary>
/// Where the parts of the timeline (FR-N2) are on a surface of <paramref name="Width"/> by <paramref name="Height"/> device-independent pixels,
/// and which time a point on it stands for.
/// </summary>
public readonly record struct TimelineLayout(TimelineData Data, double Width, double Height)
{
    /// <summary>A bar with any events is at least this high, so a few events are not invisible next to a big spike.</summary>
    public const double MinBarHeight = 3;

    /// <summary>The outline of a time range is at least this wide.</summary>
    public const double MinRangeWidth = 4;

    /// <summary>There is something to draw.</summary>
    public bool IsVisible => !Data.IsEmpty && Width > 0 && Height > 0;

    /// <summary>Where the bars stand; the lane with the marks (<see cref="TimelineMarks"/>) is under it.</summary>
    public double BarsBottom => Math.Max(0, Height - 1 - TimelineMarks.LaneHeight - TimelineMarks.LaneGap);

    public double LaneTop => BarsBottom + TimelineMarks.LaneGap;

    /// <summary>The left edge of a bucket; that of the bucket after the last one is the end of the surface.</summary>
    public double Left(int bucket) => Width * bucket / Data.BucketCount;

    /// <summary>How high the bar of <paramref name="bucket"/> is; 0 without events.</summary>
    public double BarHeight(int bucket)
    {
        var total = Data.Totals[bucket];
        return total == 0 ? 0 : Math.Max(MinBarHeight, total * Math.Max(0, BarsBottom - 2) / Data.MaxTotal);
    }

    /// <summary>The bucket at <paramref name="x"/>, clamped to the surface; -1 for an empty timeline.</summary>
    public int BucketAt(double x) => Data.BucketAt(TimeAt(x));

    /// <summary>The time at <paramref name="x"/>, clamped to the surface.</summary>
    public DateTime TimeAt(double x) => Data.TimeAt(Width <= 0 ? 0 : x / Width);

    /// <summary>Where <paramref name="time"/> is, clamped to the surface.</summary>
    public double XOf(DateTime time)
    {
        var span = (Data.End - Data.Start).Ticks;
        return span <= 0 ? 0 : Math.Clamp((double)(time - Data.Start).Ticks / span, 0, 1) * Width;
    }

    /// <summary>The part of the surface that <paramref name="range"/> covers. A narrow range, or one beside the timeline, stays visible at the edge.</summary>
    public (double Left, double Right) Outline(TimeRange range)
    {
        ArgumentNullException.ThrowIfNull(range);
        var left = XOf(range.From ?? Data.Start);
        var right = Math.Max(left, XOf(range.To ?? Data.End));
        if (right - left < MinRangeWidth)
        {
            left = Math.Clamp(left, 0, Math.Max(0, Width - MinRangeWidth));
            right = Math.Min(Width, left + MinRangeWidth);
        }

        return (left, right);
    }

    /// <summary>
    /// The time range picked by dragging from <paramref name="x1"/> to <paramref name="x2"/>, in either direction. All events of a timeline with
    /// a single bar have the same time, so there any drag picks the bar.
    /// </summary>
    public (DateTime From, DateTime To) RangeBetween(double x1, double x2)
        => Data.BucketCount <= 1 ? Data.RangeOf(0, 0) : (TimeAt(Math.Min(x1, x2)), TimeAt(Math.Max(x1, x2)));
}
