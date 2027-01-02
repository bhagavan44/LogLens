using LogLens.Core.Formats;
using LogLens.Core.Formats.Log4Net;
using LogLens.Core.Models;

namespace LogLens.Core.Tests;

public class Log4NetXmlTests
{
    private const string Time = "2026-11-13T08:00:00.000+05:30";

    private static string Event(string message, string attributes = "")
        => $"""<log4net:event logger="Shop" timestamp="{Time}" level="INFO"{attributes}><log4net:message>{message}</log4net:message></log4net:event>""";

    private static LogEvent[] Parse(string text)
    {
        var parser = new Log4NetXmlParser("f.xml");
        return [.. parser.Append(text).Events, .. parser.Complete().Events];
    }

    private static string Sample(string file) => OtherLoggers.Sample("log4net-xml", file).ReplaceLineEndings("\n");

    [Fact]
    public void The_xml_layout_is_read()
    {
        var events = Parse(Sample("log4net-20261113.xml"));

        Assert.Equal(6, events.Length);
        Assert.Equal(
            [LogLevel.Information, LogLevel.Debug, LogLevel.Information, LogLevel.Warning, LogLevel.Error, LogLevel.Fatal],
            events.Select(e => e.Level));
        Assert.Equal(new DateTimeOffset(2026, 11, 13, 8, 0, 0, 12, TimeSpan.FromMinutes(330)), events[0].Timestamp);
        Assert.Equal("Shop.Program", events[0].SourceContext);
        Assert.Equal("Application starting up", events[0].Message);
        Assert.Equal(new LogValue(1L), events[0].Property("Thread"));
        Assert.Equal("Shop.exe", events[0].Property("AppDomain")?.ToString());
        Assert.Equal(@"SHOP\service", events[0].Property("UserName")?.ToString());
        Assert.Equal("SHOP-01", events[0].Property("log4net:HostName")?.ToString());
        Assert.Equal(new LogValue(42L), events[1].Property("OrderId"));
        Assert.Equal(new LogValue(27L), events[2].Property("Line"));
        Assert.Equal("Handle", events[2].Property("Method")?.ToString());
        Assert.Equal("Payment provider answered <retry after=\"2\"/>\nRetry 2/3 for order 43", events[3].Message);
        Assert.Equal("Order 43 failed", events[4].Message);
        Assert.StartsWith("System.InvalidOperationException: Payment was declined.\n   at Shop.Payments", events[4].Exception);
        Assert.DoesNotContain('\r', events[4].Exception!);
    }

    [Fact]
    public void The_log4j_schema_is_read_as_log4net_and_nlog_write_it()
    {
        var events = Parse(Sample("log4j-20261113.xml"));

        Assert.Equal(3, events.Length);
        Assert.All(events, e => Assert.False(e.IsUnparsed));
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1794537000012), events[0].Timestamp);
        Assert.Equal("Shop", events[0].Property("log4japp")?.ToString());
        Assert.Equal(
            "System.InvalidOperationException: Payment was declined.\n   at Shop.Payments.Gateway.Charge(Order order) in C:\\src\\Gateway.cs:line 41",
            events[2].Exception);
        Assert.Equal("Shop", events[2].Property("log4japp")?.ToString());
        Assert.Null(events[2].Property("NDC"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(100)]
    public void Events_split_between_reads_come_out_the_same(int size)
    {
        var text = "junk\n" + Sample("log4net-20261113.xml");
        var whole = Parse(text);

        var parser = new Log4NetXmlParser("f.xml");
        var events = new List<LogEvent>();
        for (var i = 0; i < text.Length; i += size)
        {
            events.AddRange(parser.Append(text.Substring(i, Math.Min(size, text.Length - i))).Events);
        }

        events.AddRange(parser.Complete().Events);

        Assert.Equal(7, whole.Length);
        Assert.Equal(whole, events);
        Assert.Equal(text.Length, parser.EndOffset);
    }

    [Fact]
    public void An_event_is_listed_as_soon_as_its_end_tag_arrives()
    {
        var parser = new Log4NetXmlParser();
        var text = Event("done");

        Assert.Empty(parser.Append(text[..^3]).Events);
        Assert.True(parser.HasPartialLine);
        Assert.True(Assert.Single(parser.Preview().Events).IsUnparsed);
        Assert.Equal("done", Assert.Single(parser.Append(text[^3..]).Events).Message);
        Assert.False(parser.HasPartialLine);
    }

    [Fact]
    public void Offsets_and_lengths_give_the_raw_text()
    {
        var first = Event("one");
        var second = Event("two");

        var events = Parse($"{first}\r\n{second}\r\n");

        Assert.Equal([0L, first.Length + 2], events.Select(e => e.Offset));
        Assert.Equal([first.Length, second.Length], events.Select(e => e.Length));
    }

    [Fact]
    public void An_end_tag_inside_the_message_does_not_end_the_event()
    {
        var message = "<![CDATA[quoting </log4net:event> and <log4net:event >]]]]><![CDATA[> here]]>";

        var e = Assert.Single(Parse(Event(message)));

        Assert.Equal("quoting </log4net:event> and <log4net:event >]]> here", e.Message);
    }

    [Theory]
    [InlineData("<log4net:event logger=\"Shop\" level=\"INFO\"><log4net:message>cut")]
    [InlineData("<log4net:event logger=\"Shop\" level=\"INFO\"><log4net:message><![CDATA[cut")]
    public void An_event_that_was_cut_off_does_not_swallow_the_next_one(string cut)
    {
        var events = Parse($"{cut}\n{Event("next")}\n");

        Assert.Equal(2, events.Length);
        Assert.True(events[0].IsUnparsed);
        Assert.Equal(cut, events[0].Message);
        Assert.Equal("next", events[1].Message);
    }

    [Theory]
    [InlineData("<log4net:event logger=\"Shop\" level=\"INFO\"><log4net:message>no time</log4net:message></log4net:event>")]
    [InlineData("<log4net:event timestamp=\"never\"></log4net:event>")]
    [InlineData("<log4net:event timestamp=\"999999999999999999\"></log4net:event>")]
    [InlineData("<log4net:event timestamp=\"2026-11-13T08:00:00\"><log4net:message>a < b</log4net:message></log4net:event>")]
    [InlineData("<log4net:event timestamp=\"2026-11-13T08:00:00\"><log4net:message>&unknown;</log4net:message></log4net:event>")]
    [InlineData("<log4net:event timestamp=\"2026-11-13T08:00:00\"><!DOCTYPE x [<!ENTITY y \"z\">]></log4net:event>")]
    public void An_element_that_cannot_be_read_is_unparsed(string xml)
    {
        var e = Assert.Single(Parse(xml));

        Assert.True(e.IsUnparsed);
        Assert.Equal(xml, e.Message);
    }

    [Fact]
    public void An_event_that_grows_too_long_is_given_up_on()
    {
        var parser = new Log4NetXmlParser();
        var start = "<log4net:event logger=\"Shop\">\n";

        var delta = parser.Append(start + new string('x', Log4NetXmlParser.MaxEventLength));

        Assert.Equal(2, delta.Events.Count);
        Assert.All(delta.Events, e => Assert.True(e.IsUnparsed));
        Assert.Equal("after", Assert.Single(parser.Append("\n" + Event("after")).Events).Message);
    }

    [Theory]
    [InlineData("log4net-20261113.xml")]
    [InlineData("log4j-20261113.xml")]
    public void The_samples_are_detected(string file)
        => Assert.Same(LogFormats.Log4NetXml, FormatCatalog.BuiltIn.Detect(OtherLoggers.Lines(Sample(file))));

    [Theory]
    [InlineData("<log4net:events>")]
    [InlineData("<event logger=\"Shop\">")]
    [InlineData("2026-11-13 08:00:00,012 [1] INFO  Shop.Program - <log4net:event >")]
    public void Other_lines_do_not_start_an_event(string line) => Assert.False(LogFormats.Log4NetXml.Recognises(line));
}
