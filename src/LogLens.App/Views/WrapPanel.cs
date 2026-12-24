using LogLens.Core.Collections;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace LogLens.App.Views;

/// <summary>A row that wraps onto the next line instead of running out of sight, which WinUI has no panel for. See <see cref="WrapLayout"/>.</summary>
public sealed partial class WrapPanel : Panel
{
    public double HorizontalSpacing { get; set; }

    public double VerticalSpacing { get; set; }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
        {
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        }

        var (_, width, height) = Layout(availableSize.Width);
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (slots, _, _) = Layout(finalSize.Width);
        for (var i = 0; i < slots.Length; i++)
        {
            Children[i].Arrange(new Rect(slots[i].X, slots[i].Y, slots[i].Width, slots[i].Height));
        }

        return finalSize;
    }

    private (WrapSlot[] Slots, double Width, double Height) Layout(double available)
    {
        var sizes = new (double, double)[Children.Count];
        for (var i = 0; i < sizes.Length; i++)
        {
            sizes[i] = (Children[i].DesiredSize.Width, Children[i].DesiredSize.Height);
        }

        return WrapLayout.Arrange(sizes, available, HorizontalSpacing, VerticalSpacing);
    }
}
