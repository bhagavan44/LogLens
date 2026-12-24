namespace LogLens.Core.Models;

/// <summary>
/// Follows whether every event of a log falls on one day in the zone shown, so the Time column can leave the date to its header (FR-G5).
/// Kept up to date as events arrive: each update looks only at the events that changed, and at none once a second day has been seen.
/// Unparsed lines have no time and don't count.
/// </summary>
public sealed class SingleDayTracker
{
    private int _firstIndex = -1;
    private int _otherDayIndex = -1;
    private DateOnly _day;

    /// <summary>The day every dated event is on; null when there is none yet or they span several days.</summary>
    public DateOnly? Day => _firstIndex >= 0 && _otherDayIndex < 0 ? _day : null;

    /// <summary>
    /// Takes <paramref name="events"/> from <paramref name="firstChanged"/> on: those before it are as they were at the last update. Pass 0
    /// after the zone changed, since it decides which day an event is on.
    /// </summary>
    public void Update(IReadOnlyList<LogEvent> events, int firstChanged, TimeDisplay display)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(display);
        firstChanged = Math.Max(0, firstChanged);

        // Forget what was learnt from events that are gone or replaced.
        if (_otherDayIndex >= firstChanged)
        {
            _otherDayIndex = -1;
        }

        if (_firstIndex >= firstChanged)
        {
            _firstIndex = -1;
        }

        for (var i = firstChanged; i < events.Count && _otherDayIndex < 0; i++)
        {
            var e = events[i];
            if (e.IsUnparsed)
            {
                continue;
            }

            var day = DateOnly.FromDateTime(display.ToWall(e.Timestamp));
            if (_firstIndex < 0)
            {
                _firstIndex = i;
                _day = day;
            }
            else if (day != _day)
            {
                _otherDayIndex = i;
            }
        }
    }
}
