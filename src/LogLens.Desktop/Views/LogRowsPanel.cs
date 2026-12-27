using Avalonia;
using Avalonia.Controls;

namespace LogLens.Desktop.Views;

/// <summary>Stacks the row visuals of the <see cref="LogGrid"/>, each with the one height every row has. Takes the room it is given.</summary>
public sealed class LogRowsPanel : Panel
{
    /// <summary>Height of every row.</summary>
    public double RowHeight
    {
        get;
        set
        {
            if (!field.Equals(value))
            {
                field = value;
                InvalidateMeasure();
            }
        }
    } = 1;

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var row in Children)
        {
            row.Measure(new Size(availableSize.Width, RowHeight));
        }

        return default;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        for (var i = 0; i < Children.Count; i++)
        {
            Children[i].Arrange(new Rect(0, i * RowHeight, finalSize.Width, RowHeight));
        }

        return finalSize;
    }
}
