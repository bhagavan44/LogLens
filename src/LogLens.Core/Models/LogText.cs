using System.Globalization;

namespace LogLens.Core.Models;

/// <summary>What the grid's Time column shows (FR-G5).</summary>
public enum TimeColumnMode
{
    /// <summary>The event's timestamp.</summary>
    Timestamp,

    /// <summary>Time since the event before it in time (the row above, or below in a newest-first list).</summary>
    SincePrevious,

    /// <summary>Time since (or before) the selected event.</summary>
    SinceSelected,
}

/// <summary>
/// How an event is rendered as text in the grid, the detail pane and the clipboard. Kept in Core so it is unit-tested; the user interface
/// only adds colours. The timestamp helpers here show times as logged; a view with the user's zone and format uses <see cref="TimeDisplay"/>.
/// </summary>
public static class LogText
{
    /// <summary>Format of the Time column by default.</summary>
    public const string TimeFormat = TimeDisplay.DefaultFormat;

    /// <summary>Format of the full timestamp in the detail pane.</summary>
    public const string FullTimeFormat = TimeDisplay.FullFormat;

    public static string Time(LogEvent e) => TimeDisplay.Default.Time(e);

    public static string FullTime(LogEvent e) => TimeDisplay.Default.FullTime(e);

    /// <summary>A timestamp as the Time column shows it by default.</summary>
    public static string Time(DateTimeOffset timestamp) => TimeDisplay.Default.Time(timestamp);

    /// <summary>A timestamp with its offset, as the detail pane shows it by default.</summary>
    public static string FullTime(DateTimeOffset timestamp) => TimeDisplay.Default.FullTime(timestamp);

    /// <inheritdoc cref="TimeDisplay.TimeCell"/>
    public static string TimeCell(LogEvent e, LogEvent? reference, TimeColumnMode mode) => TimeDisplay.Default.TimeCell(e, reference, mode);

    /// <summary>A signed elapsed time, as short as it can be without hiding the milliseconds that matter: <c>+120 ms</c>, <c>+3.204 s</c>, <c>-2 m 05 s</c>.</summary>
    public static string Delta(TimeSpan delta)
    {
        var sign = delta < TimeSpan.Zero ? "-" : "+";
        var d = delta.Duration();
        var inv = CultureInfo.InvariantCulture;
        if (d < TimeSpan.FromSeconds(1))
        {
            return string.Create(inv, $"{sign}{(long)d.TotalMilliseconds} ms");
        }

        if (d < TimeSpan.FromMinutes(1))
        {
            return string.Create(inv, $"{sign}{d.Seconds}.{d.Milliseconds:000} s");
        }

        if (d < TimeSpan.FromHours(1))
        {
            return string.Create(inv, $"{sign}{d.Minutes} m {d.Seconds:00} s");
        }

        return d < TimeSpan.FromDays(1)
            ? string.Create(inv, $"{sign}{d.Hours} h {d.Minutes:00} m")
            : string.Create(inv, $"{sign}{(long)d.TotalDays} d {d.Hours:00} h");
    }

    /// <summary>Three-letter level text for the badge; never empty, so the level is never conveyed by colour alone (UX-5).</summary>
    public static string LevelAbbreviation(LogLevel level) => level switch
    {
        LogLevel.Verbose => "VRB",
        LogLevel.Debug => "DBG",
        LogLevel.Information => "INF",
        LogLevel.Warning => "WRN",
        LogLevel.Error => "ERR",
        LogLevel.Fatal => "FTL",
        LogLevel.Unparsed => "—",
        _ => "???",
    };

    /// <summary>The level spelled out, for screen readers and tooltips.</summary>
    public static string LevelName(LogLevel level) => level switch
    {
        LogLevel.Unparsed => "Unparsed",
        LogLevel.Unknown => "Unknown level",
        _ => level.ToString(),
    };

    /// <summary>The grid shows one line per event; the full text is in the detail pane.</summary>
    public static string FirstLine(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var newline = message.IndexOf('\n');
        return newline < 0 ? message : message[..newline].TrimEnd('\r');
    }

    /// <summary>
    /// The first line of <paramref name="message"/>, or the start of it when it is longer than <paramref name="maxLength"/>: a grid row shows
    /// a few hundred characters at most, and laying out the 100,000 of a logged document for it would stall scrolling.
    /// </summary>
    public static string FirstLine(string message, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxLength);
        if (message.Length <= maxLength)
        {
            return FirstLine(message);
        }

        var newline = message.AsSpan(0, maxLength).IndexOf('\n');
        if (newline >= 0)
        {
            return message[..newline].TrimEnd('\r');
        }

        // Never half of a surrogate pair.
        return message[..(char.IsHighSurrogate(message[maxLength - 1]) ? maxLength - 1 : maxLength)];
    }

    /// <summary>
    /// The start of a long text, for the detail pane: laying out a megabyte would hold up the window for seconds. Cut after a whole
    /// line, unless that would drop more than half, and never between the halves of a surrogate pair.
    /// </summary>
    public static string Start(string text, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, 2);
        if (text.Length <= maxLength)
        {
            return text;
        }

        var lineEnd = text.LastIndexOf('\n', maxLength - 1);
        var end = lineEnd >= maxLength / 2 ? lineEnd : char.IsHighSurrogate(text[maxLength - 1]) ? maxLength - 1 : maxLength;
        return text[..end].TrimEnd('\r');
    }

    /// <summary>
    /// <paramref name="line"/> for a cell of one line: control characters and Unicode line separators, which would break or garble the row, are
    /// spaces. The length stays the same, so positions in the text (find highlights) still fit.
    /// </summary>
    public static string Printable(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        return line.AsSpan().IndexOfAnyInRange('\0', '\u001F') < 0 && line.AsSpan().IndexOfAnyInRange('\u007F', '\u009F') < 0 && line.AsSpan().IndexOfAny('\u2028', '\u2029') < 0
            ? line
            : string.Create(line.Length, line, static (cell, text) =>
            {
                for (var i = 0; i < cell.Length; i++)
                {
                    cell[i] = char.IsControl(text[i]) || text[i] is '\u2028' or '\u2029' ? ' ' : text[i];
                }
            });
    }

    /// <summary>
    /// What a screen reader says for a row of the grid (UX-5): the level spelled out ("ERR" reads poorly, and colour says nothing), the whole
    /// timestamp and message, and what the row shows with a mark or in the other columns.
    /// </summary>
    /// <param name="e">The event in the row.</param>
    /// <param name="display">The user's zone and format, not the shorter form the cells may use.</param>
    /// <param name="bookmarked">The row has the bookmark mark.</param>
    /// <param name="context">The Context cell; null when the column is hidden or the event has none.</param>
    /// <param name="source">The Source cell; null when the column is hidden.</param>
    public static string RowName(LogEvent e, TimeDisplay display, bool bookmarked, string? context, string? source)
    {
        ArgumentNullException.ThrowIfNull(e);
        ArgumentNullException.ThrowIfNull(display);
        return $"{(bookmarked ? "Bookmarked, " : string.Empty)}{LevelName(e.Level)}, {display.Time(e)}, {FirstLine(e.Message)}{(e.Exception is null ? string.Empty : ", has exception")}{(context is null ? string.Empty : ", in " + context)}{(source is null ? string.Empty : ", from " + source)}";
    }
}
