using System.Globalization;
using LogLens.Core.Models;
using LogLens.Core.Settings;

namespace LogLens.Core.Collections;

/// <summary>
/// Row height, text size and column widths of the log grid (FR-G1, FR-G6, FR-P2). Every row has this one height, so the grid keeps counting
/// rows, not pixels. A hidden column is 0 wide and a dragged one keeps the user's width.
/// </summary>
/// <param name="RowHeight">Height of every row; taller by whole text lines when long messages wrap.</param>
/// <param name="TimeColumnWidth">0 when the column is hidden.</param>
/// <param name="LevelColumnWidth">0 when the column is hidden.</param>
/// <param name="SourceColumnWidth">0 when the column is hidden or the log has no Source column.</param>
/// <param name="MessageLines">How many lines of a message a row shows.</param>
/// <param name="FontSize">Size of the log text in the rows.</param>
/// <param name="ContextColumnWidth">0 when the column is hidden or the log's format has no <c>SourceContext</c>.</param>
public readonly record struct GridMetrics(
    double RowHeight,
    double TimeColumnWidth,
    double LevelColumnWidth,
    double SourceColumnWidth,
    int MessageLines = 1,
    double FontSize = GridMetrics.DefaultFontSize,
    double ContextColumnWidth = 0)
{
    public const double DefaultFontSize = AppSettings.DefaultFontSize;

    /// <summary>Height of a one-line row at the default font size and comfortable density.</summary>
    public const double BaseRowHeight = 24;

    /// <summary>Fits <c>yyyy-MM-dd HH:mm:ss.fff</c> at the default font size with tabular numerals.</summary>
    public const double DefaultTimeColumnWidth = 160;

    /// <summary>Narrowest Time column whose header, a date and the sort arrow, is not cut off. The header's text size is fixed.</summary>
    public const double DatedHeaderTimeColumnWidth = 104;

    public const double DefaultLevelColumnWidth = 40;

    /// <summary>The file name column of a merged view (FR-O4) until the user drags it.</summary>
    public const double DefaultSourceColumnWidth = 160;

    /// <summary>The Context column (the logging class) until the user drags it.</summary>
    public const double DefaultContextColumnWidth = 200;

    /// <summary>Lines a message can use when wrapping is on. Two keeps long messages readable without making rows tall.</summary>
    public const int WrappedMessageLines = 2;

    /// <summary>Room one text line takes inside a row at the default font size.</summary>
    public const double LineHeight = 16;

    /// <summary>Average advance of a digit in Inter with tabular numerals, as a fraction of the font size.</summary>
    private const double DigitWidth = DefaultTimeColumnWidth / 23 / DefaultFontSize;

    /// <summary>A timestamp with every field at its widest, to size the Time column for any format.</summary>
    private static readonly DateTimeOffset Widest = new(2026, 12, 28, 23, 59, 58, 999, TimeSpan.FromHours(-10));

    public static GridMetrics Default { get; } = For(null, wrapMessages: false, hasSource: false);

    /// <summary>The room one text line takes at <see cref="FontSize"/>.</summary>
    public double TextLineHeight => LineHeightFor(FontSize);

    /// <param name="columns">The user's layout; null for the defaults.</param>
    /// <param name="wrapMessages">Long messages use <see cref="WrappedMessageLines"/> lines (FR-G6).</param>
    /// <param name="hasSource">The log has a Source column (a merged view); other logs never show one.</param>
    /// <param name="fontSize">Size of the log text (FR-P2); clamped to what the settings accept.</param>
    /// <param name="density">Compact rows have less space around the text (FR-P2).</param>
    /// <param name="timeFormat">Format of the Time column (FR-G5); the column is sized to fit it unless the user dragged it.</param>
    /// <param name="hasContext">The log's format has a <c>SourceContext</c>, so it can show a Context column.</param>
    /// <param name="dateInHeader">The Time header gives the date, so the column must be wide enough for it.</param>
    public static GridMetrics For(
        ColumnLayout? columns,
        bool wrapMessages,
        bool hasSource,
        double fontSize = DefaultFontSize,
        RowDensity density = RowDensity.Comfortable,
        string? timeFormat = null,
        bool hasContext = false,
        bool dateInHeader = false)
    {
        var layout = (columns ?? new ColumnLayout()).Normalised();
        var size = double.IsFinite(fontSize) ? Math.Clamp(fontSize, AppSettings.MinFontSize, AppSettings.MaxFontSize) : DefaultFontSize;
        var lines = wrapMessages ? WrappedMessageLines : 1;

        // Comfortable: 24 px at 12 px text; compact: 18 px. The padding scales with the text so large fonts are not cramped.
        var oneLine = density == RowDensity.Compact
            ? Math.Max(size + 5, Math.Round(size * 1.5))
            : Math.Max(size + 8, Math.Round(size * 2));
        var row = oneLine + ((lines - 1) * LineHeightFor(size));

        return new GridMetrics(
            row,
            layout.ShowTime ? layout.TimeWidth ?? Math.Max(TimeWidthFor(size, timeFormat), dateInHeader ? DatedHeaderTimeColumnWidth : 0) : 0,
            layout.ShowLevel ? Math.Round(DefaultLevelColumnWidth * size / DefaultFontSize) : 0,
            hasSource && layout.ShowSource ? layout.SourceWidth ?? DefaultSourceColumnWidth : 0,
            lines,
            size,
            hasContext && layout.ShowContext ? layout.ContextWidth ?? DefaultContextColumnWidth : 0);
    }

    /// <summary>What the message keeps of a narrow list, where the other columns give way (UX-8).</summary>
    public const double MinMessageWidth = 160;

    /// <summary>
    /// These columns in rows <paramref name="width"/> wide: in a narrow list the Context column and then the Source column are narrowed, and hidden
    /// when not enough of them is left, so that the message stays readable (UX-8). The layout the user chose is not changed.
    /// </summary>
    public GridMetrics FitTo(double width)
    {
        if (!(width > 0))
        {
            return this;
        }

        var fitted = this with { ContextColumnWidth = Narrowed(ContextColumnWidth, width) };
        return fitted with { SourceColumnWidth = fitted.Narrowed(fitted.SourceColumnWidth, width) };
    }

    private double Narrowed(double column, double width)
    {
        // From where the message starts: its width is 0, not negative, when the other columns don't even fit.
        var columns = GridColumns.For(this, width);
        var missing = MinMessageWidth - (width - columns.Message.X - SourceColumnWidth - (2 * GridColumns.Gap));
        if (missing <= 0 || column <= 0)
        {
            return column;
        }

        return column - missing >= ColumnLayout.MinWidth ? column - missing : 0;
    }

    private static double LineHeightFor(double size) => Math.Ceiling(size * LineHeight / DefaultFontSize);

    /// <summary>Wide enough for the widest timestamp <paramref name="format"/> can produce at <paramref name="size"/>.</summary>
    private static double TimeWidthFor(double size, string? format)
    {
        var sample = Widest.ToString(TimeDisplay.IsUsableFormat(format) ? format : TimeDisplay.DefaultFormat, CultureInfo.InvariantCulture);
        return Math.Clamp(Math.Round(Math.Max(sample.Length, 4) * DigitWidth * size), ColumnLayout.MinWidth, ColumnLayout.MaxWidth);
    }
}
