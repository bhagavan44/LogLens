using System.ComponentModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using LogLens.Core.Collections;
using LogLens.Core.Models;
using LogLens.Core.Settings;
using LogLens.Desktop.Services;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>
/// One open log: the column headers and the event grid. All state lives in <see cref="LogViewModel"/> and <see cref="SettingsService"/>; this
/// class only moves focus, reveals rows and lays out the columns.
/// </summary>
public sealed partial class LogView : UserControl
{
    private readonly SettingsService _settings;
    private AppSettings _applied = new();
    private ColumnLayout _columns = new();
    private GridMetrics _metrics = GridMetrics.Default;
    private double _gripStartWidth;
    private bool _autoSelected;
    private bool _shownBefore;

    public LogView(LogViewModel viewModel, SettingsService settings)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        DataContext = viewModel;
        InitializeComponent();

        foreach (var grip in new[] { TimeGrip, ContextGrip, SourceGrip })
        {
            grip.DragStarted += OnGripDragStarted;
            grip.DragDelta += OnGripDragDelta;
            grip.DragCompleted += OnGripDragCompleted;
            grip.Nudged += OnGripNudged;
            grip.ResetRequested += OnGripReset;
        }

        EventGrid.IsBookmarked = viewModel.IsBookmarked;
        EventGrid.Source = viewModel.Events;
        EventGrid.AtEndChanged += OnGridAtEndChanged;
        EventGrid.PropertyChanged += OnGridPropertyChanged;
        ApplySettings(settings.Current);
    }

    public LogViewModel ViewModel { get; }

    private TextBlock[] HeaderTexts => [TimeHeaderText, LevelHeaderText, ContextHeaderText, MessageHeaderText, SourceHeaderText];

    /// <summary>Moves the keyboard focus to the list.</summary>
    public void FocusList() => EventGrid.Focus();

    // The view of a tab in the background is out of the window and listens to nothing.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Subscribe();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Unsubscribe();
    }

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        FocusList();
    }

    private void Subscribe()
    {
        Unsubscribe();
        ViewModel.FilterApplied += OnFilterApplied;
        ViewModel.SearchChanged += OnSearchChanged;
        ViewModel.RowsChanged += OnRowsChanged;
        ViewModel.RowsReset += OnRowsReset;
        ViewModel.ScrollToEndRequested += OnScrollToEndRequested;
        ViewModel.BookmarksChanged += OnBookmarksChanged;
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;

        // The order, the layout and the rows may have changed while this tab was in the background.
        SyncOrder();
        SyncTimeColumn();

        // Rows that arrived before the view was shown, or while its tab was in the background (where a tail kept following the end).
        var followLatest = ViewModel.FollowLatest;
        EventGrid.Highlighter = ViewModel.Highlighter;
        OnRowsChanged(ViewModel, new RowsChange(0, 0, ViewModel.Events.Count));
        if (_shownBefore && followLatest)
        {
            EventGrid.ScrollToEnd();
        }

        _shownBefore = true;
        ViewModel.FollowLatest = EventGrid.IsAtEnd;
    }

    private void Unsubscribe()
    {
        ViewModel.FilterApplied -= OnFilterApplied;
        ViewModel.SearchChanged -= OnSearchChanged;
        ViewModel.RowsChanged -= OnRowsChanged;
        ViewModel.RowsReset -= OnRowsReset;
        ViewModel.ScrollToEndRequested -= OnScrollToEndRequested;
        ViewModel.BookmarksChanged -= OnBookmarksChanged;
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(LogViewModel.IsMerged) or nameof(LogViewModel.HasSourceContext):
                ApplyLayout(); // a merged view gets its Source column once the files are known, a structured log its Context column once detected
                break;
            case nameof(LogViewModel.NewestFirst):
                UpdateTimeHeader();
                break;
            case nameof(LogViewModel.ColumnTimeDisplay):
                SyncTimeColumn(); // the log now spans one day, or more than one
                break;
        }
    }

    // ------------------------------------------------------------------ view options (settings, FR-G1, FR-G3, FR-G6)

    /// <summary>
    /// Takes the settings a tab shows: the row order, wrapped messages, the column layout, the log font and row density (FR-P2), how timestamps
    /// are shown (FR-G5, FR-P3) and the hide rules (FR-S6).
    /// </summary>
    public void ApplySettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _applied = settings;
        _columns = settings.Columns;
        ViewModel.NewestFirst = settings.NewestFirst;
        ViewModel.SetTimeDisplay(settings.ToTimeDisplay());
        ViewModel.SetHideRules(settings.HideRules);

        // The column labels are set in the log font, so a label never outsizes the cells under it (FontSize follows the metrics in ApplyLayout).
        var font = AppFonts.TextFont(settings.FontFamily);
        EventGrid.TextFont = font;
        EventGrid.TimeDisplay = ViewModel.TimeDisplay;
        foreach (var header in HeaderTexts)
        {
            header.FontFamily = font;
        }

        SyncOrder();
        SyncTimeColumn();
    }

    /// <summary>What the Time column shows (View ▸ Time column, FR-G5).</summary>
    public TimeColumnMode TimeMode
    {
        get;
        set
        {
            field = value;
            EventGrid.TimeMode = value;
            SyncTimeColumn();
        }
    }

    /// <summary>The grid reads the list in the view-model's order; a tab that was in the background when the order changed catches up here.</summary>
    private void SyncOrder()
    {
        if (EventGrid.NewestFirst != ViewModel.NewestFirst)
        {
            OnFilterApplied(ViewModel, ViewModel.SelectedEvent);
        }

        UpdateTimeHeader();
    }

    /// <summary>
    /// The day the header gives. Only in the timestamp mode: the relative modes need the header for their own name, so their anchor rows keep
    /// the full timestamp.
    /// </summary>
    private DateOnly? HeaderDay => TimeMode == TimeColumnMode.Timestamp ? ViewModel.ColumnDay : null;

    /// <summary>Brings the Time column's cells, header and width in line with the mode and the day the log covers.</summary>
    private void SyncTimeColumn()
    {
        EventGrid.CellTimeDisplay = ViewModel.TimeDisplay.ForColumn(HeaderDay);
        UpdateTimeHeader();
        ApplyLayout();
    }

    private void UpdateTimeHeader()
    {
        var header = TimeColumnHeader.For(TimeMode, HeaderDay, ViewModel.NewestFirst);
        TimeHeaderText.Text = header.Text;
        AutomationProperties.SetName(TimeHeaderText, header.Name);
        ToolTip.SetTip(TimeHeaderText, header.ToolTip);
    }

    /// <summary>Sizes the header and the rows to the column layout and the wrap option; a hidden column is 0 wide.</summary>
    private void ApplyLayout()
    {
        _metrics = GridMetrics.For(
            _columns,
            _applied.WrapMessages,
            ViewModel.IsMerged,
            _applied.FontSize,
            _applied.RowDensity,
            HeaderDay is null ? _applied.TimestampFormat : TimeDisplay.TimeOfDayFormat,
            hasContext: ViewModel.HasSourceContext,
            dateInHeader: HeaderDay is not null);
        foreach (var header in HeaderTexts)
        {
            header.FontSize = _metrics.FontSize;
        }

        var columns = HeaderGrid.ColumnDefinitions;
        columns[0].Width = new GridLength(_metrics.TimeColumnWidth);
        columns[1].Width = new GridLength(_metrics.LevelColumnWidth);
        columns[3].Width = new GridLength(_metrics.ContextColumnWidth);
        columns[5].Width = new GridLength(_metrics.SourceColumnWidth);
        TimeHeaderText.IsVisible = TimeGrip.IsVisible = _metrics.TimeColumnWidth > 0;
        LevelHeaderText.IsVisible = _metrics.LevelColumnWidth > 0;
        ContextHeaderText.IsVisible = ContextGrip.IsVisible = _metrics.ContextColumnWidth > 0;
        SourceHeaderText.IsVisible = SourceGrip.IsVisible = _metrics.SourceColumnWidth > 0;
        EventGrid.Metrics = _metrics;
        AlignHeader();
    }

    /// <summary>The header has the margins of the rows, and leaves out the scroll bar next to them.</summary>
    private void AlignHeader() => HeaderGrid.Margin = new Thickness(GridColumns.Gap, 0, GridColumns.Gap + EventGrid.ScrollBarWidth, 0);

    private void OnGridPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == LogGrid.ScrollBarWidthProperty)
        {
            AlignHeader();
        }
    }

    // ------------------------------------------------------------------ columns (FR-G1)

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

    // ------------------------------------------------------------------ view-model → grid

    private void OnFilterApplied(object? sender, LogEvent? previouslyActive)
    {
        // The list was swapped (or turned round): keep the event the user was looking at in view if it survived the filters.
        EventGrid.NewestFirst = ViewModel.NewestFirst;
        EventGrid.Source = ViewModel.Events;
        var row = previouslyActive is null ? -1 : ViewModel.View.IndexOf(previouslyActive);
        EventGrid.RevealIndex(row >= 0 ? row : 0);
    }

    private void OnRowsChanged(object? sender, RowsChange change)
    {
        EventGrid.RowsChanged(change.FirstRow);

        // The first rows of a file that is still loading: select the first one so the detail pane has something to show.
        if (EventGrid.ActiveIndex < 0 && EventGrid.RowCount > 0 && !_autoSelected)
        {
            _autoSelected = true;
            EventGrid.RevealIndex(0);
        }
    }

    private void OnRowsReset(object? sender, EventArgs e)
    {
        _autoSelected = false;
        EventGrid.Source = ViewModel.Events;
    }

    private void OnScrollToEndRequested(object? sender, EventArgs e) => EventGrid.ScrollToEnd();

    private void OnGridAtEndChanged(object? sender, bool atEnd) => ViewModel.FollowLatest = atEnd;

    private void OnSearchChanged(object? sender, EventArgs e)
    {
        EventGrid.Highlighter = ViewModel.Highlighter;
        EventGrid.Refresh();
    }

    private void OnBookmarksChanged(object? sender, EventArgs e) => EventGrid.Refresh();

    private void OnGridSelectionChanged(object? sender, EventArgs e)
    {
        ViewModel.SelectedEvent = EventGrid.ActiveEvent;
        ViewModel.UpdateActiveRow(EventGrid.ActiveIndex);
    }

    // Picking a row shows that event, whichever view the detail pane was on.
    private void OnRowPicked(object? sender, EventArgs e) => ViewModel.DetailView = DetailView.Event;
}
