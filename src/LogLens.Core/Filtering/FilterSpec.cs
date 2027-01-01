using LogLens.Core.Models;

namespace LogLens.Core.Filtering;

/// <summary>
/// Everything that narrows the list of events: levels (FR-S1), time window (FR-S2), "only matches" of the find bar (FR-S3), the query
/// (FR-S4) and the quick filters (FR-S5). Conditions are ANDed. Format-agnostic: it only looks at <see cref="LogEvent"/>.
/// </summary>
public sealed record FilterSpec
{
    public int Levels { get; init; } = LevelMask.All;

    public TimeRange Time { get; init; } = TimeRange.Open;

    /// <summary>The zone <see cref="Time"/> is read in: the one the grid shows (FR-G5).</summary>
    public TimestampZone Zone { get; init; } = TimestampZone.AsLogged;

    public CompiledQuery? Query { get; init; }

    /// <summary>When set, only events matching the find-bar text are kept ("Only matches").</summary>
    public SearchMatcher? OnlyMatching { get; init; }

    /// <summary>When set, only events in this group are kept ("Show only events like this one").</summary>
    public EventPin? Pin { get; init; }

    /// <summary>Groups hidden from a row's menu ("Hide events like this one"): an event in any of them is left out.</summary>
    public IReadOnlyList<EventPin> Exclude { get; init; } = [];

    /// <summary>The hide rules in force (FR-S6): an event matching any of them is left out.</summary>
    public IReadOnlyList<CompiledQuery> Hide { get; init; } = [];

    /// <summary>True when at least one condition removes events.</summary>
    public bool IsActive => Levels != LevelMask.All || !Time.IsOpen || Query is not null || OnlyMatching is not null || Pin is not null
                            || Exclude.Count > 0 || Hide.Count > 0;

    /// <summary>
    /// Each filter that removes events, on its own, in the order they are cheapest to check. An event is listed when every one keeps it.
    /// </summary>
    public IReadOnlyList<FilterCondition> Conditions()
    {
        var conditions = new List<FilterCondition>();
        if (Levels != LevelMask.All)
        {
            var levels = Levels;
            conditions.Add(new FilterCondition(FilterKind.Levels, e => LevelMask.Allows(levels, e.Level)));
        }

        if (!Time.IsOpen)
        {
            var time = Time;
            var zone = Zone;
            conditions.Add(new FilterCondition(FilterKind.Time, e => e.HasTimestamp && time.Contains(TimeRange.WallClock(e.Timestamp, zone))));
        }

        foreach (var group in Exclude)
        {
            var hidden = group.Predicate;
            conditions.Add(new FilterCondition(FilterKind.HiddenGroup, e => !hidden(e), group));
        }

        if (Hide.Count > 0)
        {
            var rules = Hide.Select(h => h.Predicate).ToArray();
            conditions.Add(new FilterCondition(FilterKind.HideRules, e =>
            {
                foreach (var rule in rules)
                {
                    if (rule(e))
                    {
                        return false;
                    }
                }

                return true;
            }));
        }

        if (Pin is { } pin)
        {
            conditions.Add(new FilterCondition(FilterKind.Pin, pin.Predicate, pin));
        }

        if (Query is { } query)
        {
            conditions.Add(new FilterCondition(FilterKind.Query, query.Predicate));
        }

        if (OnlyMatching is { } matcher)
        {
            conditions.Add(new FilterCondition(FilterKind.OnlyMatches, matcher.IsMatch));
        }

        return conditions;
    }

    /// <summary>The combined predicate, or null when nothing is filtered (the caller can then show every event without scanning).</summary>
    /// <remarks>The predicate is thread-safe, so a filter pass can run it on a worker thread.</remarks>
    public Func<LogEvent, bool>? BuildPredicate()
    {
        if (!IsActive)
        {
            return null;
        }

        var conditions = Conditions().Select(c => c.Keeps).ToArray();
        return e =>
        {
            foreach (var keeps in conditions)
            {
                if (!keeps(e))
                {
                    return false;
                }
            }

            return true;
        };
    }

    /// <summary>
    /// The same filters with their own copies of the regular expressions. Counting what each filter hides runs it on every event, which
    /// the filter pass itself does not; an expression that gives up there (NFR-10) must not make the applied one look slow.
    /// </summary>
    public FilterSpec WithOwnExpressions() => this with
    {
        Query = Query is null ? null : Recompile(Query),
        Hide = [.. Hide.Select(Recompile)],
        OnlyMatching = OnlyMatching?.Copy(),
    };

    private CompiledQuery Recompile(CompiledQuery query)
        => QueryParser.TryParse(query.Text, Zone, out var copy, out _) && copy is not null ? copy : query;
}
