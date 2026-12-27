using Avalonia.Interactivity;
using LogLens.Core.Collections;
using LogLens.Core.Settings;

namespace LogLens.Desktop.Views;

/// <summary>The column menu and the draggable column edges of the header (FR-G1).</summary>
public sealed partial class LogView
{
    private ColumnLayout _columns = new();
    private double _gripStartWidth;

    private void OnColumnMenuOpening(object? sender, EventArgs e)
    {
        ColumnTimeItem.IsChecked = _columns.ShowTime;
        ColumnLevelItem.IsChecked = _columns.ShowLevel;
        ColumnSourceItem.IsChecked = _columns.ShowSource;
        ColumnSourceItem.IsEnabled = ViewModel.IsMerged;
        ColumnContextItem.IsChecked = _columns.ShowContext;
        ColumnContextItem.IsEnabled = ViewModel.HasSourceContext;
    }

    private void OnColumnToggleClick(object? sender, RoutedEventArgs e)
        => CommitColumns(_columns with
        {
            ShowTime = ColumnTimeItem.IsChecked,
            ShowLevel = ColumnLevelItem.IsChecked,
            ShowSource = ColumnSourceItem.IsChecked,
            ShowContext = ColumnContextItem.IsChecked,
        });

    private void OnColumnResetClick(object? sender, RoutedEventArgs e)
        => CommitColumns(_columns with { TimeWidth = null, SourceWidth = null, ContextWidth = null });

    private double GripWidth(object? grip)
        => ReferenceEquals(grip, TimeGrip) ? _metrics.TimeColumnWidth
            : ReferenceEquals(grip, ContextGrip) ? _metrics.ContextColumnWidth
            : _metrics.SourceColumnWidth;

    private ColumnLayout WithGripWidth(object? grip, double? width)
        => ReferenceEquals(grip, TimeGrip) ? _columns with { TimeWidth = width }
            : ReferenceEquals(grip, ContextGrip) ? _columns with { ContextWidth = width }
            : _columns with { SourceWidth = width };

    private void OnGripDragStarted(object? sender, EventArgs e) => _gripStartWidth = GripWidth(sender);

    // While a header edge is dragged only this tab follows; the layout is saved (and every tab updated) when the drag ends.
    private void OnGripDragDelta(object? sender, double delta) => PreviewColumns(WithGripWidth(sender, _gripStartWidth + delta));

    private void OnGripDragCompleted(object? sender, EventArgs e) => CommitColumns(_columns);

    private void OnGripNudged(object? sender, double delta) => CommitColumns(WithGripWidth(sender, GripWidth(sender) + delta));

    private void OnGripReset(object? sender, EventArgs e) => CommitColumns(WithGripWidth(sender, null));

    private void PreviewColumns(ColumnLayout layout)
    {
        _columns = layout.Normalised();
        ApplyLayout();
    }

    private void CommitColumns(ColumnLayout layout)
    {
        PreviewColumns(layout);
        _settings.Update(s => s with { Columns = _columns });
    }
}
