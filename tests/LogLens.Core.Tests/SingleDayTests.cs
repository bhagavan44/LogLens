using LogLens.Core.Collections;
using LogLens.Core.Models;
using LogLens.Core.Settings;

namespace LogLens.Core.Tests;

/// <summary>Time-only rows with the date in the header, for a log that falls on one day (FR-G5).</summary>
public class SingleDayTests
{
    private static readonly DateTimeOffset Evening = new(2026, 11, 13, 23, 30, 0, TimeSpan.FromMinutes(330));

    private static readonly DateOnly Friday = new(2026, 11, 13);

    private static LogEvent Event(int id, double minutes) => new(id, null, 0, 0, Evening.AddMinutes(minutes), LogLevel.Information, "m", null);

    private static LogEvent Unparsed(int id) => new(id, null, 0, 0, DateTimeOffset.MinValue, LogLevel.Unparsed, "garbage", null);

    private static SingleDayTracker Track(params LogEvent[] events)
    {
        var tracker = new SingleDayTracker();
        tracker.Update(events, 0, TimeDisplay.Default);
        return tracker;
    }

    [Fact]
    public void Events_on_one_day_give_that_day_and_unparsed_lines_do_not_count()
    {
        Assert.Equal(Friday, Track(Unparsed(0), Event(1, 0), Event(2, 29), Unparsed(3)).Day);
    }

    [Fact]
    public void A_log_with_no_dated_event_has_no_day()
    {
        Assert.Null(Track().Day);
        Assert.Null(Track(Unparsed(0)).Day);
    }

    [Theory]
    [InlineData(31)]   // past midnight
    [InlineData(-1440)] // an earlier day, as a merged view can hold
    public void Events_on_two_days_have_no_day(double minutes)
    {
        Assert.Null(Track(Event(0, 0), Event(1, minutes)).Day);
    }

    [Fact]
    public void The_day_is_the_one_in_the_zone_shown()
    {
        // 23:30 and 05:40 the next morning at +05:30 are 18:00 on the 13th and 00:10 on the 14th in UTC; 05:00 is 23:30 on the 13th.
        LogEvent[] events = [Event(0, 0), Event(1, 330)];
        var tracker = new SingleDayTracker();

        tracker.Update(events, 0, new TimeDisplay(TimestampZone.Utc));

        Assert.Equal(Friday, tracker.Day);
        tracker.Update(events, 0, TimeDisplay.Default);
        Assert.Null(tracker.Day);
    }

    [Fact]
    public void Appending_takes_only_the_new_events_into_account_and_replacing_one_takes_back_what_it_said()
    {
        List<LogEvent> events = [Event(0, 0)];
        var tracker = new SingleDayTracker();
        tracker.Update(events, 0, TimeDisplay.Default);

        events.Add(Event(1, 45));
        tracker.Update(events, 1, TimeDisplay.Default);
        Assert.Null(tracker.Day);

        events[1] = Event(1, 5); // the provisional last event, parsed again
        tracker.Update(events, 1, TimeDisplay.Default);
        Assert.Equal(Friday, tracker.Day);
    }

    [Fact]
    public void Replacing_the_only_event_takes_its_day()
    {
        List<LogEvent> events = [Event(0, 0)];
        var tracker = new SingleDayTracker();
        tracker.Update(events, 0, TimeDisplay.Default);

        events[0] = Event(0, 60);
        tracker.Update(events, 0, TimeDisplay.Default);

        Assert.Equal(Friday.AddDays(1), tracker.Day);
    }

    [Fact]
    public void Cells_drop_the_date_only_for_one_day_in_the_default_format()
    {
        var shortened = TimeDisplay.Default.ForColumn(Friday);

        Assert.Equal("23:30:00.000", shortened.Time(Evening));
        Assert.Equal(TimestampZone.AsLogged, shortened.Zone);
        Assert.Same(TimeDisplay.Default, TimeDisplay.Default.ForColumn(null));

        var custom = new TimeDisplay(TimestampZone.AsLogged, "dd/MM HH:mm");
        Assert.Same(custom, custom.ForColumn(Friday));
    }

    [Fact]
    public void The_header_gives_the_date()
    {
        Assert.Equal("13 Nov 2026", TimeDisplay.DayHeader(Friday));
        Assert.Equal("3 Jan 2027", TimeDisplay.DayHeader(new DateOnly(2027, 1, 3)));
    }

    [Fact]
    public void A_dated_header_keeps_the_column_wide_enough_and_a_dragged_width_still_wins()
    {
        var full = GridMetrics.For(null, false, false);
        var dated = GridMetrics.For(null, false, false, timeFormat: TimeDisplay.TimeOfDayFormat, dateInHeader: true);
        var dragged = GridMetrics.For(new ColumnLayout { TimeWidth = 90 }, false, false, timeFormat: TimeDisplay.TimeOfDayFormat, dateInHeader: true);
        var hidden = GridMetrics.For(new ColumnLayout { ShowTime = false }, false, false, dateInHeader: true);

        Assert.Equal(GridMetrics.DatedHeaderTimeColumnWidth, dated.TimeColumnWidth);
        Assert.True(dated.TimeColumnWidth < full.TimeColumnWidth);
        Assert.Equal(90, dragged.TimeColumnWidth);
        Assert.Equal(0, hidden.TimeColumnWidth);
    }
}
