using LogLens.Core.Filtering;

namespace LogLens.Core.Analysis;

/// <summary>
/// The bars of the timeline chosen with the keyboard (UX-1): a cursor, and an anchor that stays put while Shift extends the choice. Both are kept
/// as times, so that they stay on the same events while a tail makes the timeline cover more time.
/// </summary>
public sealed class TimelineCursor
{
    private DateTime _cursor;
    private DateTime _anchor;

    public bool IsPlaced { get; private set; }

    public void Clear() => IsPlaced = false;

    /// <summary>Starts where the range applied to the list starts, or at the first bar with events.</summary>
    public void Place(TimelineData data, TimeRange applied)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(applied);
        MoveTo(data, applied.From is { } from ? data.BucketAt(from) : Array.FindIndex(data.Totals, total => total > 0), extend: false);
    }

    /// <summary>Moves the cursor by <paramref name="bars"/>, up to the ends of the timeline.</summary>
    public void Move(TimelineData data, int bars, bool extend)
    {
        ArgumentNullException.ThrowIfNull(data);
        MoveTo(data, data.BucketAt(_cursor) + bars, extend);
    }

    /// <summary>Moves the cursor to a bar, or to the nearest end; the choice is that bar, or with <paramref name="extend"/> all from the anchor on.</summary>
    public void MoveTo(TimelineData data, int bucket, bool extend)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.IsEmpty)
        {
            Clear();
            return;
        }

        _cursor = data.BucketStart(Math.Clamp(bucket, 0, data.BucketCount - 1)) + (data.BucketSpan / 2);
        if (!extend || !IsPlaced)
        {
            _anchor = _cursor;
        }

        IsPlaced = true;
    }

    /// <summary>The first and the last chosen bar of <paramref name="data"/>; null while nothing is chosen.</summary>
    public (int First, int Last)? Bars(TimelineData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (!IsPlaced || data.IsEmpty)
        {
            return null;
        }

        var (cursor, anchor) = (data.BucketAt(_cursor), data.BucketAt(_anchor));
        return (Math.Min(cursor, anchor), Math.Max(cursor, anchor));
    }
}
