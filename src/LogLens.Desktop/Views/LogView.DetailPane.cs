using Avalonia.Controls;
using LogLens.Core.Collections;

namespace LogLens.Desktop.Views;

/// <summary>The size of the detail pane, and hiding it (FR-D6).</summary>
public sealed partial class LogView
{
    private double? _paneWidth;
    private double _paneDragStart;

    private ColumnDefinition DetailColumn => Root.ColumnDefinitions[1];

    /// <summary>Ctrl+D: hides or shows the detail pane, in every tab.</summary>
    public void ToggleDetailPane() => _settings.Update(s => s with { DetailPaneHidden = !s.DetailPaneHidden });

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        ApplyDetailPane();
    }

    // The view's width decides how wide the pane can be; a hidden pane takes none of it.
    private void ApplyDetailPane()
    {
        var hidden = ViewModel.DetailPaneHidden;
        DetailPane.IsVisible = PaneGrip.IsVisible = !hidden;
        if (Bounds.Width > 0 || hidden)
        {
            DetailColumn.Width = new GridLength(hidden ? 0 : DetailPaneSize.Width(_paneWidth, Bounds.Width));
        }
    }

    private void OnDetailPaneRequested(object? sender, EventArgs e) => ToggleDetailPane();

    private void OnPaneDragStarted(object? sender, EventArgs e) => _paneDragStart = DetailColumn.ActualWidth;

    private void OnPaneDragDelta(object? sender, double delta) => PreviewPaneWidth(_paneDragStart + delta);

    private void OnPaneDragCompleted(object? sender, EventArgs e) => SavePaneWidth();

    private void OnPaneNudged(object? sender, double delta)
    {
        PreviewPaneWidth(DetailColumn.ActualWidth + delta);
        SavePaneWidth();
    }

    private void OnPaneReset(object? sender, EventArgs e)
    {
        _paneWidth = null;
        ApplyDetailPane();
        SavePaneWidth();
    }

    private void PreviewPaneWidth(double width)
    {
        _paneWidth = Math.Round(Math.Clamp(width, DetailPaneSize.MinWidth, DetailPaneSize.Max(Bounds.Width)));
        ApplyDetailPane();
    }

    private void SavePaneWidth() => _settings.Update(s => s with { DetailPaneWidth = _paneWidth });
}
