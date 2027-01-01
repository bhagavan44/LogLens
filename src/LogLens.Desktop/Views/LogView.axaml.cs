using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Interactivity;
using Avalonia.Media;
using LogLens.Core.Collections;
using LogLens.Core.Models;
using LogLens.Core.Settings;
using LogLens.Desktop.Services;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>
/// One open log: filters, find bar, timeline, event grid and detail pane. All state lives in <see cref="LogViewModel"/> and <see cref="SettingsService"/>; this
/// class only moves focus, reveals rows and lays out the columns and the detail pane.
/// </summary>
public sealed partial class LogView : UserControl
{
    // A day and a month with long names, should the format have them.
    private static readonly DateTimeOffset WideTimestamp = new(2028, 9, 27, 20, 48, 58, 888, TimeSpan.Zero);

    private readonly SettingsService _settings;
    private AppSettings _applied = new();
    private GridMetrics _metrics = GridMetrics.Default;
    private bool _autoSelected;
    private bool _shownBefore;
    private bool _announcedNoMatches;

    public LogView(LogViewModel viewModel, SettingsService settings)
    {
        ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        DataContext = viewModel;
        InitializeComponent();
        Header.SizeChanged += (_, _) => ApplyLayout(); // a narrow list narrows its columns
        TextElement.SetFontFeatures(this, AppFonts.Verbatim); // what is in the log, and only that, wherever it is shown
        Filters.Settings = settings;
        RowCopyItem.InputGesture = Shortcuts.Current.Copy; // the grid handles them
        RowCopyRawItem.InputGesture = Shortcuts.Current.CopyRaw;
        RowBookmarkItem.InputGesture = Shortcuts.Current.ToggleBookmark; // in the menu bar, as is
        RowFindAllItem.InputGesture = Shortcuts.Current.FindAll;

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
        EventGrid.AddHandler(ContextRequestedEvent, OnRowMenuRequested, RoutingStrategies.Tunnel);
        AddHandler(GotFocusEvent, OnDescendantGotFocus, handledEventsToo: true);
        foreach (var part in new Control[] { Root, Filters, Find, StatusBar })
        {
            part.SizeChanged += (_, _) => FitTimeline();
        }

        ApplySettings(settings.Current);
    }

    public LogViewModel ViewModel { get; }

    /// <summary>Whether the list takes the focus when the view comes to the front.</summary>
    public bool FocusOnLoad { get; set; } = true;

    private TextBlock[] HeaderTexts => [TimeHeaderText, LevelHeaderText, ContextHeaderText, MessageHeaderText, SourceHeaderText];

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
        if (FocusOnLoad)
        {
            FocusList();
        }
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
        SyncTailTone();
        SyncDetailView();
        FitTimeline();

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
            case nameof(LogViewModel.SelectedEvent):
                Details.Reset();
                break;
            case nameof(LogViewModel.TimelineVisible) or nameof(LogViewModel.FindBarVisible):
                FitTimeline();
                break;
            case nameof(LogViewModel.DetailView):
                SyncDetailView();
                break;
            case nameof(LogViewModel.DetailPaneHidden):
                ApplyDetailPane();
                break;
            case nameof(LogViewModel.TailTone):
                SyncTailTone();
                break;
            case nameof(LogViewModel.ShowNoMatches):
                AnnounceNoMatches();
                break;
        }
    }

    private void SyncTailTone()
    {
        TailStatusText.Classes.Set("live", ViewModel.TailTone == TailTone.Live);
        TailStatusText.Classes.Set("attention", ViewModel.TailTone == TailTone.Attention);
    }

    // The empty list replaces the rows without moving the focus, so a screen reader has to be told once.
    private void AnnounceNoMatches()
    {
        if (ViewModel.ShowNoMatches && !_announcedNoMatches)
        {
            Announcer.Say("No events match these filters");
        }

        _announcedNoMatches = ViewModel.ShowNoMatches;
    }

    // ------------------------------------------------------------------ view options (settings, FR-G1, FR-G3, FR-G6)

    /// <summary>
    /// Takes the settings a tab shows: the row order, wrapped messages, the timeline, the column layout, the log font and row density (FR-P2), how
    /// timestamps are shown (FR-G5, FR-P3), the hide rules (FR-S6) and the detail pane (FR-D6).
    /// </summary>
    public void ApplySettings(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _applied = settings;
        _columns = settings.Columns;
        ViewModel.TimelineVisible = settings.ShowTimeline;
        ViewModel.NewestFirst = settings.NewestFirst;
        ViewModel.SetTimeDisplay(settings.ToTimeDisplay());
        ViewModel.SetHideRules(settings.HideRules);
        ViewModel.DetailPaneHidden = settings.DetailPaneHidden;
        _paneWidth = settings.DetailPaneWidth;
        ApplyDetailPane();

        // The column labels are set in the log font, so a label never outsizes the cells under it (FontSize follows the metrics in ApplyLayout).
        var font = AppFonts.TextFont(settings.FontFamily);
        EventGrid.TextFont = font;
        Details.SetTextFont(font, settings.FontSize);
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

    /// <summary>The room a timestamp takes in the log font: many fonts, most with a fixed pitch, are wider than <see cref="GridMetrics"/> reckons with.</summary>
    private double TimestampWidth()
    {
        var sample = ViewModel.TimeDisplay.ForColumn(HeaderDay).Time(WideTimestamp);
        var text = new FormattedText(sample, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(EventGrid.TextFont), _metrics.FontSize, null);
        text.SetFontFeatures(AppFonts.Tabular);
        return Math.Ceiling(text.WidthIncludingTrailingWhitespace) + 2;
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
        if (_columns is { ShowTime: true, TimeWidth: null })
        {
            _metrics = _metrics with { TimeColumnWidth = Math.Max(_metrics.TimeColumnWidth, TimestampWidth()) };
        }

        _metrics = _metrics.FitTo(Header.Bounds.Width - EventGrid.ScrollBarWidth);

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
            ApplyLayout(); // the rows got narrower or wider
        }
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
        EventGrid.RowsChanged(change.FirstRow, change.RetainedRow);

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

    private void OnGridSelectionChanged(object? sender, EventArgs e)
    {
        ViewModel.SelectedEvent = EventGrid.ActiveEvent;
        ViewModel.UpdateActiveRow(EventGrid.ActiveIndex);
    }

    // Picking a row shows that event, whichever view the detail pane was on.
    private void OnRowPicked(object? sender, EventArgs e) => ViewModel.DetailView = DetailView.Event;
}
