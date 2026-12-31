using LogLens.Core.Analysis;
using LogLens.Core.Export;
using LogLens.Core.Filtering;
using LogLens.Core.Formats;
using LogLens.Core.Formats.DotNet;
using LogLens.Core.Formats.Text;
using LogLens.Core.Merging;
using LogLens.Core.Models;

namespace LogLens.Core.Tests;

public class DotNetConsoleTests
{
    private static LogEvent[] Simple(string text) => OtherLoggers.Parse(DotNetConsoleLayout.Simple, text);

    private static LogEvent Json(string line)
    {
        var parser = LogFormats.DotNetJson.CreateParser("f.log");
        return Assert.Single(parser.Append(line + "\n").Events);
    }

    [Fact]
    public void The_message_is_read_from_the_indented_line()
    {
        var e = Assert.Single(Simple("""
            info: Shop.Orders.OrderHandler[0]
                  Order 42 shipped
            """));

        Assert.Equal(LogLevel.Information, e.Level);
        Assert.Equal("Shop.Orders.OrderHandler", e.SourceContext);
        Assert.Equal(new LogValue(0L), e.Property("EventId"));
        Assert.Equal("Order 42 shipped", e.Message);
        Assert.Null(e.Exception);
        Assert.False(e.HasTimestamp);
    }

    [Theory]
    [InlineData("trce", LogLevel.Verbose)]
    [InlineData("dbug", LogLevel.Debug)]
    [InlineData("info", LogLevel.Information)]
    [InlineData("warn", LogLevel.Warning)]
    [InlineData("fail", LogLevel.Error)]
    [InlineData("crit", LogLevel.Fatal)]
    public void Every_level_is_read(string written, LogLevel level)
        => Assert.Equal(level, Assert.Single(Simple($"{written}: Shop[1]\n      text")).Level);

    [Fact]
    public void Scopes_message_lines_and_the_exception_are_told_apart()
    {
        var e = Assert.Single(Simple("""
            fail: Shop.Orders.OrderHandler[2]
                  => RequestPath:/orders/43 => OrderId:43
                  Order 43 failed
                  after two retries
                  System.InvalidOperationException: Payment was declined.
                     at Shop.Payments.Gateway.Charge(Order order)
                   ---> System.TimeoutException: no answer
            """));

        Assert.Equal("RequestPath:/orders/43 => OrderId:43", e.Property(DotNetConsoleLayout.ScopeProperty)?.ToString());
        Assert.Equal("Order 43 failed\nafter two retries", e.Message);
        Assert.Equal(
            "System.InvalidOperationException: Payment was declined.\n   at Shop.Payments.Gateway.Charge(Order order)\n ---> System.TimeoutException: no answer",
            e.Exception);
    }

    [Fact]
    public void A_message_that_names_an_exception_stays_the_message()
    {
        var e = Assert.Single(Simple("fail: Shop[0]\n      System.TimeoutException: while charging"));

        Assert.Equal("System.TimeoutException: while charging", e.Message);
        Assert.Null(e.Exception);
    }

    [Fact]
    public void The_single_line_form_is_read()
    {
        var events = Simple("""
            info: Shop.Orders.OrderHandler[0] Order 42 shipped
            warn: Shop.Payments[12] => OrderId:43 Retry 2/3
            """);

        Assert.Equal(["Order 42 shipped", "=> OrderId:43 Retry 2/3"], events.Select(e => e.Message));
        Assert.Equal(new LogValue(12L), events[1].Property("EventId"));
        Assert.Null(events[1].Property(DotNetConsoleLayout.ScopeProperty));
    }

    [Theory]
    [InlineData("2026-11-13 10:15:32 ")]
    [InlineData("2026-11-13T10:15:32 ")]
    [InlineData("[2026-11-13 10:15:32] ")]
    [InlineData("2026-11-13 10:15:32")]
    public void A_timestamp_before_the_level_is_read(string timestamp)
    {
        var e = Assert.Single(Simple(timestamp + "info: Shop[0]\n      text"));

        Assert.Equal(OtherLoggers.Local(10, 15, 32), e.Timestamp);
        Assert.Equal("text", e.Message);
    }

    [Theory]
    [InlineData("3 errors. fail: see Shop[0]")]
    [InlineData("information: Shop[0]")]
    [InlineData("info: no event id")]
    [InlineData("      info: Shop[0]")]
    [InlineData("2026-11-13 08:00:04,888 [12] WARN  Shop.Payments - Retry 2/3")]
    public void Other_lines_do_not_start_an_event(string line)
        => Assert.False(LogFormats.DotNetConsole.Recognises(line));

    [Fact]
    public void Events_split_between_reads_come_out_the_same()
    {
        var text = OtherLoggers.Sample("dotnet-console", "app-20261113.log").ReplaceLineEndings("\n");
        var whole = OtherLoggers.Parse(DotNetConsoleLayout.Simple, text);

        var parser = new TextLogParser(DotNetConsoleLayout.Simple, "f.log");
        var events = new SortedDictionary<int, LogEvent>();
        for (var i = 0; i < text.Length; i += 7)
        {
            foreach (var e in parser.Append(text.Substring(i, Math.Min(7, text.Length - i))).Events)
            {
                events[e.Id] = e;
            }
        }

        foreach (var e in parser.Complete().Events)
        {
            events[e.Id] = e;
        }

        Assert.Equal(8, whole.Length);
        Assert.Equal(whole, events.Values);
    }

    [Fact]
    public void The_json_formatter_is_read()
    {
        var e = Json("""
            {"Timestamp":"2026-11-13T10:00:00Z","EventId":3,"LogLevel":"Error","Category":"Shop","Message":"Order 42 failed","Exception":"System.InvalidOperationException: declined","State":{"Message":"Order 42 failed","OrderId":42,"{OriginalFormat}":"Order {OrderId} failed"},"Scopes":[{"Message":"Request 1","RequestId":"outer","OrderId":7},{"Message":"System.Collections.Generic.Dictionary`2[System.String,System.Object]","RequestId":"inner"},"batch"]}
            """);

        Assert.Equal(new DateTimeOffset(2026, 11, 13, 10, 0, 0, TimeSpan.Zero), e.Timestamp);
        Assert.Equal(LogLevel.Error, e.Level);
        Assert.Equal("Order 42 failed", e.Message);
        Assert.Equal("Order {OrderId} failed", e.MessageTemplate);
        Assert.Equal("System.InvalidOperationException: declined", e.Exception);
        Assert.Equal("Shop", e.SourceContext);
        Assert.Equal(new LogValue(3L), e.Property("EventId"));
        Assert.Equal(new LogValue(42L), e.Property("OrderId"));
        Assert.Equal("inner", e.Property("RequestId")?.ToString());
        Assert.Equal("Request 1 => batch", e.Property(DotNetConsoleLayout.ScopeProperty)?.ToString());
        Assert.Null(e.Property("Message"));
    }

    [Fact]
    public void A_json_event_needs_no_timestamp_and_the_state_can_hold_the_message()
    {
        var e = Json("""{"EventId":0,"LogLevel":"Critical","Category":"Shop","State":{"Message":"down"}}""");

        Assert.False(e.IsUnparsed);
        Assert.False(e.HasTimestamp);
        Assert.Equal(LogLevel.Fatal, e.Level);
        Assert.Equal("down", e.Message);
    }

    [Fact]
    public void A_value_called_message_that_differs_from_the_message_is_kept()
    {
        var e = Json("""{"LogLevel":"Information","Category":"Shop","Message":"Got hello","State":{"Message":"hello","{OriginalFormat}":"Got {Message}"}}""");

        Assert.Equal("hello", e.Property("Message")?.ToString());
    }

    [Theory]
    [InlineData("""{"LogLevel":"Error"}""")]
    [InlineData("""{"LogLevel":5,"Category":"Shop"}""")]
    [InlineData("""{"LogLevel":"Error","Category":"Shop","State":{""")]
    public void Json_of_another_shape_is_unparsed(string line) => Assert.True(Json(line).IsUnparsed);

    [Theory]
    [InlineData("dotnet-console", "dotnet-console")]
    [InlineData("dotnet-console-json", "dotnet-json")]
    public void The_samples_are_detected(string folder, string formatId)
        => Assert.Equal(formatId, FormatCatalog.BuiltIn.Detect(OtherLoggers.Lines(OtherLoggers.Sample(folder, "app-20261113.log"))).Id);

    [Fact]
    public void A_merge_and_an_export_keep_an_event_without_a_timestamp()
    {
        var console = Document("a.log", LogFormats.DotNetConsole, "info: Shop[0]\n      first\ninfo: Shop[0]\n      second\n");
        var timed = Document("b.log", LogFormats.DotNetConsole, "2026-11-13 08:00:00 info: Shop[0]\n      timed\n");

        var merged = LogMerger.Merge([timed, console]);

        Assert.Equal(["first", "second", "timed"], merged.Events.Select(e => e.Message));

        using var writer = new StringWriter();
        LogExporter.Write(ExportFormat.Json, console.Events, console, writer);
        Assert.DoesNotContain("@t", writer.ToString(), StringComparison.Ordinal);
    }

    private static LogDocument Document(string path, ILogFormat format, string text)
    {
        var document = new LogDocument(path, format);
        var parser = format.CreateParser(path);
        document.Text.Append(text);
        document.Apply(parser.Append(text));
        document.Apply(parser.Complete());
        return document;
    }

    [Fact]
    public void Time_based_features_leave_out_an_event_without_a_timestamp()
    {
        var events = Simple("info: Shop[0]\n      a\nfail: Shop[0]\n      b");

        Assert.Equal("—", TimeDisplay.Default.Time(events[0]));
        Assert.Equal("no timestamp", TimeDisplay.Default.FullTime(events[0]));
        Assert.Equal("—", TimeDisplay.Default.TimeCell(events[1], events[0], TimeColumnMode.SincePrevious));
        Assert.True(TimelineBuilder.Build(events, include: null).IsEmpty);
        Assert.Equal(-1, GoTo.IndexAtOrAfter(events, new TimeLiteralValue(new DateTime(2026, 11, 13), null, true)));

        var statistics = LogStatistics.Compute(events);
        Assert.Null(statistics.First);
        Assert.Null(statistics.Last);
        Assert.Equal(2, statistics.TopMessages.Count);

        var tracker = new SingleDayTracker();
        tracker.Update(events, 0, TimeDisplay.Default);
        Assert.Null(tracker.Day);

        Assert.True(QueryParser.TryParse("@t < '2030-01-01' or exists(@t)", out var query, out var error), error.Message);
        Assert.All(events, e => Assert.False(query!.Predicate(e)));
    }
}
