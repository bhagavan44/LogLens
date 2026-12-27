using Avalonia.Controls;
using Avalonia.Interactivity;
using LogLens.Core.Export;
using LogLens.Core.Models;
using LogLens.Infrastructure;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>Statistics (FR-X1), bookmarks (FR-N1) and export (FR-E1).</summary>
public sealed partial class LogView
{
    /// <summary>The timeline makes way for the list when that would be lower than this: its header and a few rows.</summary>
    private const double MinListHeight = 120;

    private ExportFormat _lastExportFormat = ExportFormat.Csv;

    // The bars above the list take what they need, so in a small window with many filters there may be no room for the timeline.
    private void FitTimeline()
    {
        var room = Root.Bounds.Height - Filters.Bounds.Height - (Find.IsVisible ? Find.Bounds.Height : 0) - StatusBar.Bounds.Height;
        Timeline.IsVisible = ViewModel.TimelineVisible && room - Timeline.Height >= MinListHeight;
    }

    // ------------------------------------------------------------------ the views of the detail pane

    private void OnDetailTabChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DetailTabs?.SelectedIndex is { } index and >= 0)
        {
            ViewModel.DetailView = (DetailView)index; // the tabs are in the order of the enumeration
        }
    }

    // The view-model says which view shows: the tabs, the menu and the bookmark keys all go through it.
    private void SyncDetailView()
    {
        var view = ViewModel.DetailView;
        DetailTabs.SelectedIndex = (int)view;
        Details.IsVisible = view == DetailView.Event;
        Statistics.IsVisible = view == DetailView.Statistics;
        Bookmarks.IsVisible = view == DetailView.Bookmarks;
    }

    private void ShowDetailPane()
    {
        if (ViewModel.DetailPaneHidden)
        {
            ToggleDetailPane();
        }
    }

    /// <summary>View ▸ Statistics: shows the statistics in the detail pane, or goes back to the event.</summary>
    public void ToggleStatistics()
    {
        var show = !ViewModel.StatisticsVisible; // false while the pane is hidden, so that shows it
        if (show)
        {
            ShowDetailPane();
        }

        ViewModel.StatisticsVisible = show;
    }

    /// <summary>View ▸ Bookmarks: shows the bookmarks in the detail pane, or goes back to the event.</summary>
    public void ToggleBookmarksPanel()
    {
        var show = !ViewModel.BookmarksPanelVisible;
        if (show)
        {
            ShowDetailPane();
        }

        ViewModel.BookmarksPanelVisible = show;
    }

    // ------------------------------------------------------------------ bookmarks (FR-N1)

    /// <summary>Ctrl+F2: bookmarks the active event, or removes its bookmark.</summary>
    public void ToggleBookmark()
    {
        if (EventGrid.ActiveEvent is { } active)
        {
            ViewModel.ToggleBookmark(active);
        }
    }

    /// <summary>F2 / Shift+F2: the next / previous bookmark the filters leave in the list.</summary>
    public void GoToBookmark(bool forward)
    {
        var row = ViewModel.NextBookmarkRow(EventGrid.ActiveIndex, forward);
        if (row >= 0)
        {
            EventGrid.RevealIndex(row);
            Bookmarks.Hint = null;
        }
        else if (ViewModel.HasBookmarks)
        {
            ShowBookmarkHint("The bookmarked events are hidden by the current filters.");
        }
    }

    public void ClearBookmarks() => ViewModel.ClearBookmarks();

    private void OnBookmarksChanged(object? sender, EventArgs e)
    {
        EventGrid.Refresh();
        Bookmarks.Hint = null;
    }

    private void ShowBookmarkHint(string text)
    {
        ShowDetailPane();
        ViewModel.BookmarksPanelVisible = true;
        Bookmarks.Hint = text;
    }

    private void OnBookmarkRequested(object? sender, BookmarkItem item)
    {
        var row = ViewModel.RowOf(item);
        if (row < 0)
        {
            ShowBookmarkHint("This event is hidden by the current filters. Clear the filters to see it.");
            return;
        }

        Bookmarks.Hint = null;
        EventGrid.RevealIndex(row);
        FocusList();
    }

    private void OnRowBookmarkClick(object? sender, RoutedEventArgs e) => ToggleBookmark();

    // ------------------------------------------------------------------ export (FR-E1)

    /// <summary>File ▸ Export: asks for a format and what to export, then for a file, and writes it.</summary>
    public async Task ExportAsync()
    {
        if (TopLevel.GetTopLevel(this) is not MainWindow window)
        {
            return;
        }

        var selected = EventGrid.SelectedEvents().ToList();
        var dialog = new ExportDialog(
            ViewModel.ExportableCount(),
            selected.Count,
            _lastExportFormat,
            dialog => window.PickSavePathAsync("Export events", ViewModel.SuggestedExportName(dialog.Format, dialog.SelectionOnly)),
            (dialog, path, progress, cancellation) => WriteExportAsync(path, dialog.Format, dialog.SelectionOnly ? selected : null, window.ViewModel.OpenFiles, progress, cancellation));
        if (await window.Dialogs.ShowAsync(dialog) == DialogResult.Primary)
        {
            _lastExportFormat = dialog.Format;
        }

        FocusList();
    }

    private async Task WriteExportAsync(
        string path,
        ExportFormat format,
        List<LogEvent>? selection,
        IReadOnlyList<string> openLogs,
        IProgress<double> progress,
        CancellationToken cancellation)
    {
        try
        {
            var written = await OutputFile.WriteAsync(path, openLogs, stream => ViewModel.ExportAsync(format, stream, selection, cancellation, progress), cancellation);
            ViewModel.ReportExported(path, written);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or (IOException and not OpenLogException))
        {
            ViewModel.ReportExportFailed(path, ex);
        }
    }
}
