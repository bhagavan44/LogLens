using System.Globalization;
using LogLens.Core.Models;

namespace LogLens.Core.Analysis;

/// <summary>The words of the timeline (FR-N2): its two ends, and what a bar or several bars hold.</summary>
public static class TimelineText
{
    /// <summary>
    /// From the bottom of a bar to its top: quiet levels first, errors on top. A busy bar can leave an error too thin to see; the lane below
    /// shows it (<see cref="TimelineMarks"/>).
    /// </summary>
    public static IReadOnlyList<LogLevel> StackOrder { get; } =
        [LogLevel.Verbose, LogLevel.Debug, LogLevel.Information, LogLevel.Warning, LogLevel.Error, LogLevel.Fatal, LogLevel.Unknown];

    public static string Time(DateTime time) => time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>The time and the events of the bars from <paramref name="first"/> to <paramref name="last"/>, on two lines; per level for a single bar.</summary>
    public static string Describe(TimelineData data, int first, int last)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.IsEmpty)
        {
            return string.Empty;
        }

        var total = 0;
        for (var bucket = first; bucket <= last; bucket++)
        {
            total += data.Totals[bucket];
        }

        var span = $"{Time(data.BucketStart(first))} – {Time(data.BucketStart(last + 1))}";
        var events = string.Create(CultureInfo.InvariantCulture, $"{total:N0} event{(total == 1 ? string.Empty : "s")}");
        if (first != last)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{span}\n{events} in {last - first + 1} bars");
        }

        var levels = StackOrder.Reverse()
            .Select(level => (Level: level, Count: data.CountsByLevel[(int)level][first]))
            .Where(l => l.Count > 0)
            .Select(l => string.Create(CultureInfo.InvariantCulture, $"{l.Count:N0} {LogText.LevelAbbreviation(l.Level)}"));
        return total == 0 ? $"{span}\n{events}" : $"{span}\n{events}  ({string.Join(", ", levels)})";
    }
}
