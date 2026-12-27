using LogLens.Core.Collections;
using LogLens.Core.Models;

namespace LogLens.Core.Tests;

public class GridTextTests
{
    [Theory]
    [InlineData("short", "short")]
    [InlineData("ab\r\ncd and more", "ab")]
    [InlineData("0123456789", "01234567")]
    [InlineData("0123456\U0001F680 and more", "0123456")] // the limit falls inside a surrogate pair
    [InlineData("012345\U0001F680 and more", "012345\U0001F680")]
    [InlineData("01234567\nnext", "01234567")]
    [InlineData("\nnext line", "")]
    public void The_first_line_is_cut_at_the_limit(string message, string expected)
        => Assert.Equal(expected, LogText.FirstLine(message, 8));

    [Theory]
    [InlineData("a\tb\r\u001b[31m\0c", "a b  [31m c")]
    [InlineData("a\u2028b\u2029c\u0085d\u007Fe", "a b c d e")]
    public void Characters_that_would_break_a_row_become_spaces(string line, string expected)
        => Assert.Equal(expected, LogText.Printable(line));

    [Fact]
    public void A_line_with_nothing_to_replace_is_not_copied()
    {
        const string Line = "size 1 -> 2 日本語 \U0001F680";
        Assert.Same(Line, LogText.Printable(Line));
    }

    [Fact]
    public void A_row_is_named_with_all_it_shows()
    {
        var time = new DateTimeOffset(2026, 11, 13, 8, 0, 0, TimeSpan.Zero);
        var e = new LogEvent(0, null, 0, 0, time, LogLevel.Error, "Declined\nsecond line", "System.Exception");

        Assert.Equal(
            "Bookmarked, Error, 2026-11-13 08:00:00.000, Declined, has exception, in Orders.Api, from a.log",
            LogText.RowName(e, TimeDisplay.Default, bookmarked: true, "Orders.Api", "a.log"));
        Assert.Equal(
            "Error, 2026-11-13 08:00:00.000, Declined",
            LogText.RowName(e with { Exception = null }, TimeDisplay.Default, bookmarked: false, null, null));
    }

    [Fact]
    public void The_time_header_gives_the_day_only_for_timestamps()
    {
        var day = new DateOnly(2026, 11, 13);

        Assert.Equal(new TimeColumnHeader("Time", "Time", null), TimeColumnHeader.For(TimeColumnMode.Timestamp, null, newestFirst: false));
        Assert.Equal(new TimeColumnHeader("Since previous ↓", "Since previous ↓", null), TimeColumnHeader.For(TimeColumnMode.SincePrevious, day, newestFirst: true));
        Assert.Equal("Since selected", TimeColumnHeader.For(TimeColumnMode.SinceSelected, null, newestFirst: false).Text);

        var dated = TimeColumnHeader.For(TimeColumnMode.Timestamp, day, newestFirst: true);
        Assert.Equal((TimeDisplay.DayHeader(day) + " ↓", $"Time, {TimeDisplay.DayHeader(day)} ↓"), (dated.Text, dated.Name));
        Assert.NotNull(dated.ToolTip);
    }

    [Fact]
    public void The_message_takes_what_the_other_columns_leave()
    {
        var metrics = GridMetrics.For(null, wrapMessages: false, hasSource: true, hasContext: true);
        var columns = GridColumns.For(metrics, 1000);

        Assert.Equal(new GridCell(8, metrics.TimeColumnWidth), columns.Time);
        Assert.Equal(columns.Mark.Right + 8, columns.Context.X);
        Assert.Equal(columns.Message.Right + 8, columns.Source.X);
        Assert.Equal(992, columns.Source.Right);
        Assert.True(columns.Message.Width > 0);
        Assert.False(GridColumns.For(metrics, 100).Message.IsVisible); // too narrow: never a negative width
    }

    [Theory]
    [InlineData("short", "short")]
    [InlineData("12345678", "12345678")]
    [InlineData("one two\r\nthree", "one two")]
    [InlineData("1234\n67890", "1234")]
    [InlineData("1\n34567890", "1\n345678")]
    [InlineData("1234567\U0001F600", "1234567")]
    public void A_long_text_is_cut_after_a_whole_line_when_there_is_one(string text, string expected)
        => Assert.Equal(expected, LogText.Start(text, 8));
}
