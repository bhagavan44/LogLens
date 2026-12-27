using LogLens.Core.Analysis;
using LogLens.Core.Filtering;
using LogLens.Core.Models;

namespace LogLens.Core.Tests;

/// <summary>Drawing, pointing at and choosing from the timeline (FR-N2, UX-1).</summary>
public class TimelineTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 13, 8, 0, 0, TimeSpan.Zero);

    /// <summary>One event a second, with an error in second 5: ten bars of 10 s for 100 events.</summary>
    private static TimelineData Data(int seconds = 100, int buckets = 10)
        => TimelineBuilder.Build([.. Enumerable.Range(0, seconds).Select(i => Event(i, i, i == 5 ? LogLevel.Error : LogLevel.Information))], null, buckets);

    private static LogEvent Event(int id, double seconds, LogLevel level = LogLevel.Information)
        => new(id, null, 0, 0, Start.AddSeconds(seconds), level, "hello", null);

    private static DateTime At(double seconds) => Start.DateTime.AddSeconds(seconds);

    // ------------------------------------------------------------------ layout

    [Fact]
    public void Points_and_times_correspond_and_stay_on_the_surface()
    {
        var data = Data(); // spans 99 s: bars of 9.9 s
        var layout = new TimelineLayout(data, 500, 60);

        Assert.Equal(50, layout.Left(1));
        Assert.Equal(500, layout.Left(10));
        Assert.Equal(0, layout.BucketAt(0));
        Assert.Equal(2, layout.BucketAt(101));
        Assert.Equal(9, layout.BucketAt(500));
        Assert.Equal(9, layout.BucketAt(9000));
        Assert.Equal(data.Start, layout.TimeAt(-20));
        Assert.Equal(250, layout.XOf(layout.TimeAt(250)), 3);
        Assert.Equal(500, layout.XOf(DateTime.MaxValue));
    }

    [Fact]
    public void Bars_are_scaled_to_the_highest_and_a_few_events_stay_visible()
    {
        var data = TimelineBuilder.Build([.. Enumerable.Range(0, 1000).Select(i => Event(i, 0)), Event(1000, 100)], null, buckets: 3);
        var layout = new TimelineLayout(data, 300, 60);

        Assert.Equal(layout.BarsBottom - 2, layout.BarHeight(0));
        Assert.Equal(0, layout.BarHeight(1));
        Assert.Equal(TimelineLayout.MinBarHeight, layout.BarHeight(2));
        Assert.Equal(60 - 1, layout.LaneTop + TimelineMarks.LaneHeight);
    }

    [Fact]
    public void Nothing_is_drawn_without_events_or_room()
    {
        Assert.False(new TimelineLayout(TimelineData.Empty, 500, 60).IsVisible);
        Assert.False(new TimelineLayout(Data(), 0, 60).IsVisible);
        Assert.Equal(-1, new TimelineLayout(TimelineData.Empty, 500, 60).BucketAt(20));
    }

    [Fact]
    public void A_drag_in_either_direction_picks_the_same_range()
    {
        var layout = new TimelineLayout(Data(), 500, 60);

        Assert.Equal(layout.RangeBetween(100, 200), layout.RangeBetween(200, 100));
        Assert.Equal((layout.TimeAt(100), layout.TimeAt(200)), layout.RangeBetween(100, 200));
        Assert.Equal(layout.Data.End, layout.RangeBetween(100, 5000).To);
    }

    [Fact]
    public void A_drag_over_events_of_one_instant_picks_them_all()
    {
        var layout = new TimelineLayout(TimelineBuilder.Build([Event(0, 0), Event(1, 0)], null), 500, 60);

        var (from, to) = layout.RangeBetween(200, 400);

        Assert.True(new TimeRange(from, to).Contains(At(0)));
    }

    [Fact]
    public void The_range_of_a_bar_holds_its_events_and_not_those_of_the_next()
    {
        var data = TimelineBuilder.Build([Event(0, 0), Event(1, 0.0000005)], null, buckets: 5); // bars of one tick
        var (from, to) = data.RangeOf(0, 0);

        Assert.True(from <= to);
        Assert.True(new TimeRange(from, to).Contains(At(0)));
        Assert.False(new TimeRange(from, to).Contains(data.BucketStart(1)));
    }

    [Fact]
    public void The_outline_of_a_range_stays_visible()
    {
        var layout = new TimelineLayout(Data(), 500, 60);

        Assert.Equal((100, 200), layout.Outline(new TimeRange(layout.TimeAt(100), layout.TimeAt(200))));
        Assert.Equal((0, 500), layout.Outline(TimeRange.Open));
        Assert.Equal((250, 254), layout.Outline(new TimeRange(layout.TimeAt(250), layout.TimeAt(250))));
        Assert.Equal((0, 4), layout.Outline(new TimeRange(At(-100), At(-50))));
        Assert.Equal((496, 500), layout.Outline(new TimeRange(At(1000), At(2000))));
    }

    // ------------------------------------------------------------------ keyboard

    [Fact]
    public void The_cursor_starts_at_the_applied_range_or_at_the_first_events()
    {
        var data = Data();
        var cursor = new TimelineCursor();
        Assert.Null(cursor.Bars(data));

        cursor.Place(data, new TimeRange(At(45), null));
        Assert.Equal((4, 4), cursor.Bars(data));
        cursor.Place(data, TimeRange.Open);
        Assert.Equal((0, 0), cursor.Bars(data));
    }

    [Fact]
    public void Shift_extends_from_the_anchor_in_both_directions()
    {
        var data = Data();
        var cursor = new TimelineCursor();
        cursor.MoveTo(data, 4, extend: false);

        cursor.Move(data, 2, extend: true);
        Assert.Equal((4, 6), cursor.Bars(data));
        cursor.Move(data, -5, extend: true);
        Assert.Equal((1, 4), cursor.Bars(data));
        cursor.Move(data, 1, extend: false);
        Assert.Equal((2, 2), cursor.Bars(data));
        cursor.Move(data, -100, extend: false);
        Assert.Equal((0, 0), cursor.Bars(data));
        cursor.Move(data, 100, extend: false);
        Assert.Equal((9, 9), cursor.Bars(data));
    }

    [Fact]
    public void The_choice_stays_on_its_events_while_the_log_grows()
    {
        var cursor = new TimelineCursor();
        cursor.MoveTo(Data(), 4, extend: false);
        cursor.Move(Data(), 1, extend: true); // seconds 40 to 59

        Assert.Equal((2, 2), cursor.Bars(Data(seconds: 200))); // bars of 20 s
        Assert.Equal((4, 5), cursor.Bars(Data()));
        Assert.Null(cursor.Bars(TimelineData.Empty));

        cursor.Clear();
        Assert.Null(cursor.Bars(Data()));
    }

    // ------------------------------------------------------------------ words

    [Fact]
    public void A_bar_is_described_by_its_time_and_levels_and_several_bars_by_their_total()
    {
        var data = Data(seconds: 101); // bars of 10 s

        Assert.Equal("2026-11-13 08:00:00 – 2026-11-13 08:00:10\n10 events  (1 ERR, 9 INF)", TimelineText.Describe(data, 0, 0));
        Assert.Equal("2026-11-13 08:00:10 – 2026-11-13 08:00:40\n30 events in 3 bars", TimelineText.Describe(data, 1, 3));
        Assert.Equal(string.Empty, TimelineText.Describe(TimelineData.Empty, 0, 0));
    }
}
