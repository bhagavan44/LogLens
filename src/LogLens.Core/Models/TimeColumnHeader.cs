namespace LogLens.Core.Models;

/// <summary>
/// The header of the grid's Time column (FR-G3, FR-G5): what the cells hold, with the date in it when they show only the time, and a down
/// arrow while the newest event is listed first.
/// </summary>
/// <param name="Text">What the header shows.</param>
/// <param name="Name">What a screen reader says.</param>
/// <param name="ToolTip">Why the header is a date; null when it is not.</param>
public sealed record TimeColumnHeader(string Text, string Name, string? ToolTip)
{
    /// <param name="mode">What the cells show.</param>
    /// <param name="day">The day the header gives, null when the cells carry it. Only used in the timestamp mode.</param>
    /// <param name="newestFirst">The newest event is in the first row.</param>
    public static TimeColumnHeader For(TimeColumnMode mode, DateOnly? day, bool newestFirst)
    {
        var dated = mode == TimeColumnMode.Timestamp ? day : null;
        var title = mode switch
        {
            TimeColumnMode.SincePrevious => "Since previous",
            TimeColumnMode.SinceSelected => "Since selected",
            _ => dated is { } d ? TimeDisplay.DayHeader(d) : "Time",
        };
        var text = title + (newestFirst ? " ↓" : string.Empty);
        return dated is null
            ? new TimeColumnHeader(text, text, null)
            : new TimeColumnHeader(text, $"Time, {text}", "Every event is on this day, so the rows show the time only.");
    }
}
