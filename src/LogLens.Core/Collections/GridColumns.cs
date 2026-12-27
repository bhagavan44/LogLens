namespace LogLens.Core.Collections;

/// <summary>Where a cell of the log grid starts and how wide it is; 0 wide when its column is hidden.</summary>
public readonly record struct GridCell(double X, double Width)
{
    public double Right => X + Width;

    public bool IsVisible => Width > 0;
}

/// <summary>
/// The columns of the log grid (FR-G1) laid out in a row of a given width: the message takes what the others leave. A hidden column is 0
/// wide but keeps its gaps, so the cells stay where a header with the same columns has its labels.
/// </summary>
public readonly record struct GridColumns(GridCell Time, GridCell Level, GridCell Mark, GridCell Context, GridCell Message, GridCell Source)
{
    /// <summary>Space between two columns, and before the first and after the last one.</summary>
    public const double Gap = 8;

    /// <summary>The column of the exception mark, which has no header and cannot be hidden.</summary>
    public const double MarkWidth = 16;

    public static GridColumns For(GridMetrics metrics, double width)
    {
        var time = new GridCell(Gap, metrics.TimeColumnWidth);
        var level = new GridCell(time.Right + Gap, metrics.LevelColumnWidth);
        var mark = new GridCell(level.Right + Gap, MarkWidth);
        var context = new GridCell(mark.Right + Gap, metrics.ContextColumnWidth);
        var left = context.Right + Gap;
        var message = new GridCell(left, Math.Max(0, width - Gap - metrics.SourceColumnWidth - Gap - left));
        return new GridColumns(time, level, mark, context, message, new GridCell(message.Right + Gap, metrics.SourceColumnWidth));
    }
}
