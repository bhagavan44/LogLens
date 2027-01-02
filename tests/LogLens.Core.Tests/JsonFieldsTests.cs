using LogLens.Core.Formats;
using LogLens.Core.Formats.Json;
using LogLens.Core.Models;

namespace LogLens.Core.Tests;

public class JsonFieldsTests
{
    private static readonly DateTimeOffset Noon = new(2026, 11, 13, 12, 0, 0, TimeSpan.Zero);

    private static List<LogEvent> Parse(ILogFormat format, params string[] lines)
    {
        var parser = format.CreateParser(null);
        return [.. parser.Append(string.Join('\n', lines) + "\n").Events, .. parser.Complete().Events];
    }

    private static LogEvent One(string line) => Assert.Single(Parse(LogFormats.Json, line));

    private static ILogFormat Custom(string fields) => new FormatCatalog([new CustomTemplate("App", fields, TemplateKind.Json)]).Find("template:App")!;

    private static string Sample(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "samples", "json-lines", name));

    [Theory]
    [InlineData("pino-20261113.log", 6)]
    [InlineData("winston-20261113.log", 4)]
    [InlineData("ecs-20261113.log", 2)]
    public void Samples_are_detected_and_read(string file, int count)
    {
        var lines = Sample(file).Split('\n', StringSplitOptions.RemoveEmptyEntries);

        var format = FormatCatalog.BuiltIn.Detect(lines);
        var events = Parse(format, lines);

        Assert.Equal("json", format.Id);
        Assert.Equal(count, events.Count);
        Assert.All(events, e => Assert.True(e.HasTimestamp && e.Level != LogLevel.Unknown && e.Message.Length > 0, e.Message));
    }

    [Fact]
    public void A_pino_error_has_its_level_time_stack_and_properties()
    {
        var e = One("""{"level":50,"time":1794542400000,"pid":7,"reqId":"r1","err":{"type":"Error","message":"boom","stack":"Error: boom\n    at a.js:1"},"msg":"Order 42 failed"}""");

        Assert.Equal(LogLevel.Error, e.Level);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1794542400000), e.Timestamp);
        Assert.Equal("Order 42 failed", e.Message);
        Assert.Equal("Error: boom\n    at a.js:1", e.Exception);
        Assert.Equal(["pid", "reqId"], e.Properties!.Keys.Order());
    }

    [Theory]
    [InlineData("10", LogLevel.Verbose)]
    [InlineData("20", LogLevel.Debug)]
    [InlineData("30", LogLevel.Information)]
    [InlineData("35", LogLevel.Information)]
    [InlineData("40", LogLevel.Warning)]
    [InlineData("50", LogLevel.Error)]
    [InlineData("60", LogLevel.Fatal)]
    [InlineData("\"50\"", LogLevel.Error)]
    [InlineData("\"warn\"", LogLevel.Warning)]
    [InlineData("\"CRITICAL\"", LogLevel.Fatal)]
    public void Levels_are_names_or_pino_numbers(string level, LogLevel expected)
    {
        var e = One($$"""{"level":{{level}},"msg":"x"}""");

        Assert.Equal(expected, e.Level);
        Assert.Null(e.Properties);
    }

    [Theory]
    [InlineData("3")]
    [InlineData("\"loud\"")]
    [InlineData("true")]
    public void A_level_that_cannot_be_read_stays_a_property(string level)
    {
        var e = One($$"""{"level":{{level}},"msg":"x"}""");

        Assert.Equal(LogLevel.Unknown, e.Level);
        Assert.True(e.Properties!.ContainsKey("level"));
    }

    [Theory]
    [InlineData("\"2026-11-13T12:00:00Z\"")]
    [InlineData("\"2026-11-13 17:30:00,000 +05:30\"")]
    [InlineData("1794571200")]
    [InlineData("1794571200.000")]
    [InlineData("1794571200000")]
    [InlineData("\"1794571200000\"")]
    public void Times_are_iso_text_or_unix_seconds_or_milliseconds(string time)
    {
        var e = One($$"""{"time":{{time}},"msg":"x"}""");

        Assert.Equal(Noon, e.Timestamp);
        Assert.Null(e.Properties);
    }

    [Theory]
    [InlineData("\"12:00:00\"")]
    [InlineData("\"Nov 13 12:00\"")]
    [InlineData("\"soon\"")]
    [InlineData("\"\"")]
    [InlineData("42")]
    [InlineData("-1794571200")]
    [InlineData("1794571200000000000")]
    [InlineData("1e300")]
    public void A_time_that_cannot_be_read_stays_a_property_and_none_is_made_up(string time)
    {
        var e = One($$"""{"time":{{time}},"msg":"x"}""");

        Assert.False(e.HasTimestamp);
        Assert.True(e.Properties!.ContainsKey("time"));
    }

    [Fact]
    public void Names_are_matched_ignoring_case_and_the_first_of_the_list_wins()
    {
        var e = One("""{"Timestamp":"2026-11-13T12:00:00Z","Severity":"Error","Message":"second","msg":"first"}""");

        Assert.Equal((Noon, LogLevel.Error, "first"), (e.Timestamp, e.Level, e.Message));
        Assert.Equal("Message", Assert.Single(e.Properties!).Key);
    }

    [Fact]
    public void Dotted_names_reach_into_objects_which_keep_their_other_members()
    {
        var e = One("""{"log":{"level":"warn","logger":"shop.Orders","file":"a.log"},"message":"x"}""");

        Assert.Equal(LogLevel.Warning, e.Level);
        Assert.Equal("shop.Orders", e.SourceContext);
        Assert.Equal("{\"file\":\"a.log\"}", e.Property("log")!.ToString().Replace(" ", "", StringComparison.Ordinal));
        Assert.Equal(["SourceContext", "log"], e.Properties!.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void An_error_object_with_more_than_the_trace_stays_a_property()
    {
        var e = One("""{"level":50,"msg":"x","err":{"type":"Error","message":"boom","code":"E42"}}""");

        Assert.Equal("Error: boom", e.Exception);
        Assert.NotNull(e.Property("err"));
    }

    [Fact]
    public void What_says_nothing_about_an_exception_is_not_one()
    {
        var e = One("""{"level":50,"msg":"x","exc_info":true,"err":null}""");

        Assert.Null(e.Exception);
    }

    [Fact]
    public void A_context_that_is_no_text_stays_as_it_is()
    {
        var e = One("""{"level":30,"msg":"x","context":{"user":7}}""");

        Assert.Null(e.SourceContext);
        Assert.NotNull(e.Property("context"));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[1,2]")]
    [InlineData("{\"id\":7,\"name\":\"Ann\"}")]
    [InlineData("{\"msg\":\"x\"")]
    public void Other_lines_are_unparsed(string line) => Assert.True(One(line).IsUnparsed);

    [Theory]
    [InlineData("{\"message\":\"only a message\"}", false)]
    [InlineData("{\"level\":\"info\",\"message\":\"x\"}", true)]
    [InlineData("{\"time\":1794571200,\"msg\":\"x\"}", true)]
    [InlineData("{\"id\":7,\"name\":\"Ann\"}", false)]
    [InlineData("level=info msg=x", false)]
    public void Detection_needs_two_of_time_level_and_message(string line, bool expected) => Assert.Equal(expected, LogFormats.Json.Recognises(line));

    [Fact]
    public void A_custom_format_names_its_fields_and_keeps_the_usual_names_for_the_rest()
    {
        var format = Custom("message=event.text, context=module, exception=trace");

        var e = Assert.Single(Parse(format, """{"level":40,"time":1794571200,"event":{"text":"Disk almost full"},"module":"disk","trace":"at x","msg":"not this"}"""));

        Assert.Equal((Noon, LogLevel.Warning, "Disk almost full", "disk", "at x"), (e.Timestamp, e.Level, e.Message, e.SourceContext, e.Exception));
        Assert.Equal("not this", e.Property("msg")!.ToString());
        Assert.Null(e.Property("event"));
    }

    [Fact]
    public void A_custom_format_is_detected_before_the_usual_names()
    {
        var catalog = new FormatCatalog([new CustomTemplate("App", "time=when, message=text", TemplateKind.Json)]);

        Assert.Equal("template:App", catalog.Detect(["{\"when\":\"2026-11-13T12:00:00Z\",\"text\":\"x\"}"]).Id);
        Assert.Equal("template:App", catalog.Detect(["{\"when\":\"2026-11-13T12:00:00Z\",\"level\":\"info\",\"text\":\"x\",\"msg\":\"y\"}"]).Id);
        Assert.Equal("json", catalog.Detect(["{\"time\":\"2026-11-13T12:00:00Z\",\"msg\":\"x\"}"]).Id);
    }

    [Theory]
    [InlineData("time", "time=ts")]
    [InlineData("when=ts", "isn't one of")]
    [InlineData("time=ts, time=at", "twice")]
    [InlineData("level=", "what=name")]
    [InlineData(" , ", "Name the fields")]
    public void A_wrong_field_list_says_why(string fields, string expected)
        => Assert.Contains(expected, FormatCatalog.CheckCustomTemplate("App", fields, [], TemplateKind.Json), StringComparison.Ordinal);

    [Fact]
    public void A_line_can_be_tried_in_the_editor()
    {
        var read = FormatCatalog.TestLine("message=text", "{\"level\":\"error\",\"text\":\"Boom\",\"code\":7}", TemplateKind.Json);
        var wrong = FormatCatalog.TestLine("message=text", "plain text", TemplateKind.Json);

        Assert.Equal("No time · level Error · message \"Boom\" · code = 7", read);
        Assert.StartsWith("The line isn't a JSON object", wrong, StringComparison.Ordinal);
    }

    [Fact]
    public void A_line_is_read_once_it_is_whole()
    {
        var text = Sample("pino-20261113.log");
        var parser = LogFormats.Json.CreateParser(null);
        var events = new List<LogEvent>();
        for (var i = 0; i < text.Length; i += 7)
        {
            events.AddRange(parser.Append(text.Substring(i, Math.Min(7, text.Length - i))).Events);
        }

        Assert.Equal(Parse(LogFormats.Json, text.TrimEnd('\n').Split('\n')), events);
    }
}
