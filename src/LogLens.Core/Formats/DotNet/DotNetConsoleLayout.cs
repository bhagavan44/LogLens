using System.Text.RegularExpressions;
using LogLens.Core.Formats.Text;
using LogLens.Core.Models;

namespace LogLens.Core.Formats.DotNet;

/// <summary>
/// What Microsoft.Extensions.Logging's simple console formatter writes (SPEC §2 F8). An event starts with its level, category and event id; the
/// scopes (with <c>IncludeScopes</c>), the message and the exception follow on lines indented by six spaces:
/// <code>
/// info: Shop.Orders.OrderHandler[0]
///       => OrderId:42
///       Order 42 shipped
/// </code>
/// With <c>SingleLine</c> all of it is on the first line. A <c>TimestampFormat</c>, when set, puts the time before the level. The category is
/// the <c>SourceContext</c> property; the event id is <c>EventId</c>.
/// </summary>
/// <remarks>
/// On one line nothing says where the message ends, so scopes and an exception stay part of the message there.
/// </remarks>
public static class DotNetConsoleLayout
{
    /// <summary>The property holding the scopes of an event, outermost first, joined by <c> =&gt; </c> as the formatter writes them.</summary>
    public const string ScopeProperty = "Scope";

    private const string Padding = "      ";
    private const string ScopeMarker = "=> ";

    public static LinePattern Simple { get; } = new(
        new Regex(
            @"^(?:\[(?<timestamp>\d[^\]]{0,63})\][ \t]*|(?<timestamp>\d.{0,63}?)[ \t]*)?"
            + @"(?<level>trce|dbug|info|warn|fail|crit): (?<context>[^ \t].*?)\[(?<eventid>-?\d{1,10})\](?:[ \t]+(?<message>.*?))?[ \t]*$",
            RegexOptions.CultureInvariant | RegexOptions.Compiled,
            TimeSpan.FromSeconds(2)),
        [new TimestampField("timestamp", null)],
        "level",
        "message",
        exceptionGroup: null,
        [(LogEvent.SourceContextProperty, "context"), ("EventId", "eventid")],
        startsWithDigit: false)
    {
        TimestampOptional = true,
        ReadBody = ReadBody,
    };

    private static (string Message, string? Exception) ReadBody(string firstLine, string body, Dictionary<string, LogValue>? properties)
    {
        if (body.Length == 0)
        {
            return (firstLine, null);
        }

        var lines = body.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].TrimEnd('\r');
            lines[i] = line.StartsWith(Padding, StringComparison.Ordinal) ? line[Padding.Length..] : line;
        }

        var next = 0;

        // The scopes are on a line of their own before the message. A single line that starts like them is the message.
        if (firstLine.Length == 0 && lines.Length > 1 && lines[0].StartsWith(ScopeMarker, StringComparison.Ordinal) && properties is not null)
        {
            properties[ScopeProperty] = new LogValue(lines[0][ScopeMarker.Length..]);
            next = 1;
        }

        // The first line of the message is never taken for an exception, whatever it says.
        var from = firstLine.Length == 0 ? next + 1 : next;
        var exceptionAt = from;
        while (exceptionAt < lines.Length && !PlainTextLogParser.IsExceptionStart(lines[exceptionAt]))
        {
            exceptionAt++;
        }

        var message = string.Join('\n', lines, next, Math.Min(exceptionAt, lines.Length) - next);
        if (firstLine.Length > 0)
        {
            message = message.Length == 0 ? firstLine : string.Concat(firstLine, "\n", message);
        }

        var exception = exceptionAt < lines.Length ? string.Join('\n', lines, exceptionAt, lines.Length - exceptionAt) : null;
        return (message.TrimEnd(), exception?.TrimEnd());
    }
}
