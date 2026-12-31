using System.Collections;
using LogLens.Core.Filtering;
using LogLens.Core.Models;

namespace LogLens.Core.Analysis;

/// <summary>
/// Event counts over time, stacked by level: what the timeline histogram above the grid draws (FR-N2). Times are wall-clock readings, the
/// same ones the time filter and the grid use, so a bar and a time-window boundary line up.
/// </summary>
public sealed class TimelineData
{
    public static TimelineData Empty { get; } = new(DateTime.MinValue, TimeSpan.FromSeconds(1), 0, [], []);

    internal TimelineData(DateTime start, TimeSpan bucketSpan, int bucketCount, int[][] countsByLevel, int[] totals)
    {
        Start = start;
        BucketSpan = bucketSpan;
        BucketCount = bucketCount;
        CountsByLevel = countsByLevel;
        Totals = totals;
        MaxTotal = totals.Length == 0 ? 0 : totals.Max();
        EventCount = totals.Sum();
    }

    /// <summary>Start of the first bucket.</summary>
    public DateTime Start { get; }

    public TimeSpan BucketSpan { get; }

    public int BucketCount { get; }

    /// <summary>End of the last bucket.</summary>
    public DateTime End => Start + (BucketSpan * BucketCount);

    /// <summary><c>CountsByLevel[level][bucket]</c>, indexed by the numeric <see cref="LogLevel"/> (0 = unknown).</summary>
    public int[][] CountsByLevel { get; }

    /// <summary>Events per bucket, all levels together.</summary>
    public int[] Totals { get; }

    /// <summary>The largest bucket total (the height the bars are scaled to).</summary>
    public int MaxTotal { get; }

    /// <summary>Number of events with a timestamp that the histogram covers.</summary>
    public int EventCount { get; }

    public bool IsEmpty => BucketCount == 0;

    public DateTime BucketStart(int bucket) => Start + (BucketSpan * bucket);

    /// <summary>The worst of Fatal, Error and Warning among a bucket's events; null when it holds none of them.</summary>
    public LogLevel? WorstLevel(int bucket)
    {
        foreach (var level in TimelineMarks.Levels)
        {
            if (CountsByLevel[(int)level][bucket] > 0)
            {
                return level;
            }
        }

        return null;
    }

    /// <summary>The bucket containing <paramref name="time"/>, clamped to the histogram's range; -1 for an empty histogram.</summary>
    public int BucketAt(DateTime time)
    {
        if (BucketCount == 0)
        {
            return -1;
        }

        var index = (time - Start).Ticks / BucketSpan.Ticks;
        return (int)Math.Clamp(index, 0, BucketCount - 1);
    }

    /// <summary>The times from the start of bucket <paramref name="first"/> to the end of bucket <paramref name="last"/>, both included.</summary>
    public (DateTime From, DateTime To) RangeOf(int first, int last) => (BucketStart(first), BucketStart(last + 1) - TimeSpan.FromTicks(1));

    /// <summary>The time at <paramref name="fraction"/> (0 … 1) across the histogram.</summary>
    public DateTime TimeAt(double fraction)
        => Start + TimeSpan.FromTicks((long)(Math.Clamp(fraction, 0, 1) * (End - Start).Ticks));
}

/// <summary>
/// The lane under the timeline's bars: one mark per bucket with a warning or worse, so that a single error stays visible beside hundreds of
/// other events. A worse level has a longer mark, so colour is not the only cue (UX-5). Sizes are in device-independent pixels.
/// </summary>
public static class TimelineMarks
{
    /// <summary>Height of the lane: the longest mark.</summary>
    public const double LaneHeight = 14;

    /// <summary>Space between the bars and the lane.</summary>
    public const double LaneGap = 3;

    /// <summary>The levels that get a mark, worst first.</summary>
    public static IReadOnlyList<LogLevel> Levels { get; } = [LogLevel.Fatal, LogLevel.Error, LogLevel.Warning];

    /// <summary>How far the mark of <paramref name="level"/> reaches down the lane; 0 for a level without a mark.</summary>
    public static double Height(LogLevel level) => level switch
    {
        LogLevel.Fatal => LaneHeight,
        LogLevel.Error => 10,
        LogLevel.Warning => 5,
        _ => 0,
    };
}

public static class TimelineBuilder
{
    public const int DefaultBuckets = 120;

    /// <summary>
    /// Counts the events accepted by <paramref name="include"/> (null = all) into <paramref name="buckets"/> equal slices of the time they
    /// span. Unparsed lines have no timestamp and are skipped. Times are wall-clock readings in <paramref name="zone"/>, as the grid shows them.
    /// Safe to call off the UI thread while nothing mutates the list.
    /// </summary>
    public static TimelineData Build(
        IReadOnlyList<LogEvent> events,
        Func<LogEvent, bool>? include,
        int buckets = DefaultBuckets,
        CancellationToken cancellationToken = default,
        TimestampZone zone = TimestampZone.AsLogged)
    {
        ArgumentNullException.ThrowIfNull(events);
        buckets = Math.Max(1, buckets);

        // Two passes, so nothing the size of the log is allocated: a tail has the timeline recounted twice a second (NFR-5).
        // With a filter, one bit per event remembers what it said, so it runs once.
        var count = events.Count;
        var included = include is null ? null : new BitArray(count);
        var used = 0;
        long min = long.MaxValue, max = long.MinValue;

        for (var i = 0; i < count; i++)
        {
            if ((i & 0xFFFF) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var e = events[i];
            if (!e.HasTimestamp || (include is not null && !include(e)))
            {
                continue;
            }

            if (included is not null)
            {
                included[i] = true;
            }

            var wall = TimeRange.WallClock(e.Timestamp, zone).Ticks;
            used++;
            min = Math.Min(min, wall);
            max = Math.Max(max, wall);
        }

        if (used == 0)
        {
            return TimelineData.Empty;
        }

        var span = max - min;
        int bucketCount;
        long bucketTicks;
        if (span == 0)
        {
            bucketCount = 1;
            bucketTicks = TimeSpan.TicksPerSecond;
        }
        else
        {
            bucketCount = buckets;
            bucketTicks = Math.Max(1, (span + buckets - 1) / buckets); // rounded up so the last event falls inside the last bucket
        }

        var byLevel = new int[Enum.GetValues<LogLevel>().Length][];
        for (var l = 0; l < byLevel.Length; l++)
        {
            byLevel[l] = new int[bucketCount];
        }

        var totals = new int[bucketCount];
        for (var i = 0; i < count; i++)
        {
            if ((i & 0xFFFF) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var e = events[i];
            if (included is null ? !e.HasTimestamp : !included[i])
            {
                continue;
            }

            var wall = TimeRange.WallClock(e.Timestamp, zone).Ticks;
            var bucket = (int)Math.Min(bucketCount - 1, (wall - min) / bucketTicks);
            byLevel[(byte)e.Level][bucket]++;
            totals[bucket]++;
        }

        return new TimelineData(new DateTime(min), TimeSpan.FromTicks(bucketTicks), bucketCount, byLevel, totals);
    }
}
