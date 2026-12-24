using System.Diagnostics;
using LogLens.Core.Models;

namespace LogLens.Core.Filtering;

/// <summary>The filters there are, in the order the empty list names them.</summary>
public enum FilterKind
{
    Levels,
    Query,
    Time,
    Pin,
    HiddenGroup,
    HideRules,
    OnlyMatches,
}

/// <summary>One filter of a <see cref="FilterSpec"/>: what it keeps, and for a quick filter the group of events it is about.</summary>
public sealed record FilterCondition(FilterKind Kind, Func<LogEvent, bool> Keeps, EventPin? Group = null);

/// <summary>How much each filter removes, so an empty list can say which one to take off.</summary>
public static class FilterBreakdown
{
    /// <summary>
    /// For each condition, how many of <paramref name="events"/> it removes on its own, whatever the others do. Null when that takes longer
    /// than <paramref name="budget"/>: the counts are a help, and the caller leaves them out rather than make anyone wait. Safe off the UI
    /// thread while the events don't change.
    /// </summary>
    public static int[]? CountHidden(
        IReadOnlyList<LogEvent> events,
        IReadOnlyList<FilterCondition> conditions,
        TimeSpan budget,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(conditions);
        var clock = Stopwatch.StartNew();
        var hidden = new int[conditions.Count];
        var count = events.Count;
        for (var i = 0; i < count; i++)
        {
            if ((i & 0xFF) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (clock.Elapsed > budget)
                {
                    return null;
                }
            }

            var e = events[i];
            for (var c = 0; c < hidden.Length; c++)
            {
                if (!conditions[c].Keeps(e))
                {
                    hidden[c]++;
                }
            }
        }

        return hidden;
    }
}
