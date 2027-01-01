using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using LogLens.Core.Collections;
using LogLens.Core.Models;
using LogLens.Desktop.Services;

namespace LogLens.Desktop.Views;

/// <summary>
/// A virtualised, read-only log grid (FR-G1). It keeps a small pool of <see cref="LogRow"/> visuals, one per visible row, and re-binds them
/// as the user scrolls, with a <see cref="ScrollBar"/> standing in for the whole list.
/// </summary>
/// <remarks>
/// Not a list control: scroll position and selection live in <see cref="GridViewport"/> and <see cref="SelectionModel"/> (unit-tested in
/// Core), which count rows and not pixels, so the number of rows costs nothing. Every row has the same height.
/// </remarks>
public sealed partial class LogGrid : UserControl
{
    /// <summary>The room the scroll bar takes at the right of the rows; 0 while there is nothing to scroll.</summary>
    public static readonly DirectProperty<LogGrid, double> ScrollBarWidthProperty =
        AvaloniaProperty.RegisterDirect<LogGrid, double>(nameof(ScrollBarWidth), grid => grid.ScrollBarWidth);

    private readonly List<LogRow> _pool = [];
    private readonly GridViewport _viewport = new();
    private readonly SelectionModel _selection = new();
    private readonly WheelAccumulator _wheel = new();
    private readonly PanAccumulator _pan = new();
    private IReadOnlyList<LogEvent>? _source;
    private GridMetrics _metrics = GridMetrics.Default;
    private LogRowLook? _look;
    private Point? _mouse; // where the mouse is over the rows
    private LogEvent? _lastActive;
    private int _shownRows;
    private bool _syncingScrollBar;

    public LogGrid()
    {
        InitializeComponent();
        RowsHost.SizeChanged += (_, _) => LayoutRows();
        RowsHost.PointerPressed += OnRowsPointerPressed;
        RowsHost.PointerMoved += OnRowsPointerMoved;
        RowsHost.PointerExited += OnRowsPointerExited;
        RowsHost.PointerWheelChanged += OnRowsWheelChanged;
        RowsHost.Tapped += OnRowsTapped;
        RowsHost.ContextRequested += OnRowsContextRequested;
        RowsHost.ScrollGesture += OnRowsPanned;
        RowsHost.ScrollGestureEnded += (_, _) => _pan.Reset();
        VerticalBar.ValueChanged += OnScrollBarValueChanged;
        ActualThemeVariantChanged += (_, _) => ChangeLook();
        ResourcesChanged += (_, _) => ChangeLook(); // the accent colour of the system
    }

    /// <summary>
    /// Row height and column widths (FR-G1, FR-G6). Every row has this one height, also when long messages wrap, so the grid still counts rows.
    /// Selection and scroll position are kept.
    /// </summary>
    public GridMetrics Metrics
    {
        get => _metrics;
        set
        {
            if (_metrics != value)
            {
                _metrics = value;
                ChangeLook();
                LayoutRows();
            }
        }
    }

    /// <summary>The font of the log text (FR-P2).</summary>
    public FontFamily TextFont
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                ChangeLook();
            }
        }
    } = FontFamily.Default;

    /// <summary>The zone and format of the timestamps (FR-G5, FR-P3), as screen readers say them.</summary>
    public TimeDisplay TimeDisplay { get; set; } = TimeDisplay.Default;

    /// <summary>How the Time cells are written: <see cref="TimeDisplay"/>, or without the date when the column header gives it.</summary>
    public TimeDisplay CellTimeDisplay
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                BindRows();
            }
        }
    } = TimeDisplay.Default;

    /// <summary>The rows run from the newest event down (FR-G3): new events arrive at the top. Set before the source is replaced.</summary>
    public bool NewestFirst { get; set; }

    /// <summary>What the Time column shows (FR-G5).</summary>
    public TimeColumnMode TimeMode
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                BindRows();
            }
        }
    }

    /// <inheritdoc cref="ScrollBarWidthProperty"/>
    public double ScrollBarWidth
    {
        get;
        private set => SetAndRaise(ScrollBarWidthProperty, ref field, value);
    }

    /// <summary>Raised when the active row or the set of selected rows changes.</summary>
    public event EventHandler? SelectionChanged;

    /// <summary>
    /// Raised when the user picks a row: a click or tap, a movement key, or a screen reader selecting it. Not when code moves
    /// the selection (Find, Go to, bookmarks), and not for a right-click, which is only asking for the row's menu.
    /// </summary>
    public event EventHandler? RowPicked;

    /// <summary>Raised for Ctrl+C (<c>raw: false</c>) and Ctrl+Shift+C (<c>raw: true</c>), Cmd on macOS (FR-G4).</summary>
    public event EventHandler<bool>? CopyRequested;

    /// <summary>The events to show. Setting it resets the selection and scrolls to the top.</summary>
    public IReadOnlyList<LogEvent>? Source
    {
        get => _source;
        set
        {
            _source = value;
            _selection.Reset(RowCount);
            _viewport.Configure(RowCount, _viewport.VisibleRows);
            _viewport.ScrollTo(0);
            BindRows();
            RaiseSelectionChanged();
        }
    }

    /// <summary>The row with keyboard focus (what the detail pane shows), or null.</summary>
    public LogEvent? ActiveEvent => _source is { } s && _selection.Active >= 0 && _selection.Active < s.Count ? s[_selection.Active] : null;

    /// <summary>Index of the active row; -1 when there is none.</summary>
    public int ActiveIndex => _selection.Active;

    public int SelectedCount => _selection.Count;

    /// <summary>Returns the ranges of a row's message to highlight (find bar, FR-S3); null for none. Call <see cref="Refresh"/> after changing it.</summary>
    public Func<string, IReadOnlyList<(int Start, int Length)>>? Highlighter { get; set; }

    /// <summary>Says whether an event is bookmarked, for the row marker (FR-N1). Call <see cref="Refresh"/> after the bookmarks changed.</summary>
    public Func<LogEvent, bool>? IsBookmarked { get; set; }

    /// <summary>Binds the visible rows again; selection and scroll position are kept.</summary>
    public void Refresh() => BindRows();

    /// <summary>
    /// The source changed (rows appended, or the last ones replaced, while a log loads or is tailed): the scroll position and the selection
    /// are kept. Oldest first the change is at <paramref name="firstRow"/>; newest first it is at the top, and every other row moved down with
    /// its event.
    /// </summary>
    public void RowsChanged(int firstRow, int retainedRow = -1)
    {
        var count = RowCount;
        if (retainedRow >= 0 && _selection.Count == 1)
        {
            var shift = retainedRow - _selection.Active;
            var atLatest = IsAtEnd;
            _selection.Reset(count);
            _selection.SelectSingle(retainedRow);
            _viewport.Configure(count, _viewport.VisibleRows);
            if (!atLatest)
            {
                _viewport.ScrollBy(shift);
            }

            BindRows();
            RaiseSelectionChanged();
            return;
        }

        if (NewestFirst)
        {
            // The selection moves with its events; the rows on screen stay put unless the newest event is showing, in which case the
            // new ones come into view.
            var inserted = count - _selection.ItemCount;
            var atLatest = _viewport.First == 0;
            if (inserted > 0)
            {
                _selection.InsertAtStart(inserted);
            }
            else
            {
                _selection.Resize(count);
            }

            _viewport.Configure(count, _viewport.VisibleRows);
            if (inserted > 0 && !atLatest)
            {
                _viewport.ScrollBy(inserted);
            }

            BindRows();
            if (!ReferenceEquals(ActiveEvent, _lastActive))
            {
                RaiseSelectionChanged(); // the active event object was replaced: the detail pane re-reads it
            }

            return;
        }

        var activeAffected = _selection.Active >= firstRow;
        _selection.Resize(count);
        _viewport.Configure(count, _viewport.VisibleRows);
        BindRows();
        if (activeAffected)
        {
            RaiseSelectionChanged(); // the active row now shows another (or a replaced) event: the detail pane re-reads it
        }
    }

    /// <summary>The newest event's row is in view (the last row, or the first when newest first), so new events show on screen (FR-T2).</summary>
    public bool IsAtEnd { get; private set; } = true;

    /// <summary>Raised when the view moves to or away from the newest event (scrolling, or the list growing).</summary>
    public event EventHandler<bool>? AtEndChanged;

    /// <summary>Scrolls so the newest event is in view (the last row, or the first when newest first); the selection stays.</summary>
    public void ScrollToEnd()
    {
        _viewport.ScrollTo(NewestFirst ? 0 : _viewport.MaxFirst);
        BindRows();
    }

    /// <summary>Selects row <paramref name="index"/> and scrolls it into view, centred when it was off-screen.</summary>
    public void RevealIndex(int index)
    {
        if (index < 0 || index >= RowCount)
        {
            return;
        }

        _selection.SelectSingle(index);
        if (index < _viewport.First || index >= _viewport.First + _viewport.VisibleRows)
        {
            _viewport.Center(index);
        }

        BindRows();
        RaiseSelectionChanged();
    }

    public IEnumerable<LogEvent> SelectedEvents()
    {
        if (_source is null)
        {
            yield break;
        }

        foreach (var index in _selection.SelectedIndices())
        {
            yield return _source[index];
        }
    }

    /// <summary>Tells listeners (the detail pane) and screen readers that the active row or the selection changed.</summary>
    private void RaiseSelectionChanged()
    {
        _lastActive = ActiveEvent;
        SelectionChanged?.Invoke(this, EventArgs.Empty);
        (ControlAutomationPeer.FromElement(this) as LogGridAutomationPeer)?.NotifySelectionChanged();
    }

    // ------------------------------------------------------------------ accessibility (see LogGridAutomation.cs)

    protected override AutomationPeer OnCreateAutomationPeer() => new LogGridAutomationPeer(this);

    internal IEnumerable<LogRow> VisibleRows() => _pool.Where(r => r.Index >= 0);

    internal LogRow? ActiveRowVisual() => _pool.Find(r => r.Index >= 0 && r.Index == _selection.Active);

    internal bool IsRowSelected(int index) => index >= 0 && index < RowCount && _selection.IsSelected(index);

    internal int RowCount => _source?.Count ?? 0;

    internal int FirstRow => _viewport.First;

    internal int MaxFirstRow => _viewport.MaxFirst;

    internal int VisibleRowCount => _viewport.VisibleRows;

    /// <summary>How wide the rows are.</summary>
    internal double RowsWidth => RowsHost.Bounds.Width;

    /// <summary>Scrolls by <paramref name="rows"/>; false when the list was already at that end.</summary>
    internal bool ScrollRows(int rows)
    {
        var moved = _viewport.ScrollBy(rows);
        if (moved)
        {
            BindRows();
        }

        return moved;
    }

    internal void ScrollToRow(int first)
    {
        if (_viewport.ScrollTo(first))
        {
            BindRows();
        }
    }

    internal void SelectRowFromAutomation(int index, SelectionChange change)
    {
        if (index < 0 || index >= RowCount)
        {
            return;
        }

        switch (change)
        {
            case SelectionChange.Single:
                _selection.SelectSingle(index);
                break;
            case SelectionChange.Add when !_selection.IsSelected(index):
            case SelectionChange.Remove when _selection.IsSelected(index):
                _selection.Toggle(index);
                break;
        }

        _viewport.EnsureVisible(index);
        BindRows();
        RaiseSelectionChanged();
        if (change == SelectionChange.Single)
        {
            RowPicked?.Invoke(this, EventArgs.Empty);
        }
    }

    // ------------------------------------------------------------------ layout

    /// <summary>The brushes, the font or the metrics changed: every row is laid out and drawn again.</summary>
    private void ChangeLook()
    {
        var old = _look;
        _look = null;
        BindRows();
        old?.Dispose(); // no row draws with it any more
    }

    /// <summary>Makes a visual for every row that fits, and binds them.</summary>
    private void LayoutRows()
    {
        var size = RowsHost.Bounds.Size;
        ScrollBarWidth = VerticalBar.DesiredSize.Width; // the grid's own width is still the old one while its rows are resized
        if (size.Height <= 0)
        {
            return;
        }

        RowsHost.RowHeight = _metrics.RowHeight;
        var visible = Math.Max(1, (int)(size.Height / _metrics.RowHeight));
        _viewport.Configure(RowCount, visible);

        // One extra row so a partially visible row at the bottom is drawn too.
        var needed = visible + 1;
        while (_pool.Count < needed)
        {
            var row = new LogRow(this);
            _pool.Add(row);
            RowsHost.Children.Add(row);
        }

        while (_pool.Count > needed)
        {
            RowsHost.Children.Remove(_pool[^1]);
            _pool.RemoveAt(_pool.Count - 1);
        }

        BindRows();
    }

    /// <summary>Gives every visual the event of the row it stands for, and brings the scroll bar in line.</summary>
    private void BindRows()
    {
        // A tab in the background, or on its way there, has no theme and nothing to show. It catches up when it comes to the front.
        if (this.IsAttachedToVisualTree() && ActualThemeVariant is { } theme)
        {
            BindVisuals(theme);
        }

        SyncScrollBar();
        var atEnd = NewestFirst ? _viewport.First == 0 : _viewport.First >= _viewport.MaxFirst;
        if (atEnd != IsAtEnd)
        {
            IsAtEnd = atEnd;
            AtEndChanged?.Invoke(this, atEnd);
        }
    }

    private void BindVisuals(ThemeVariant theme)
    {
        if (_pool.Count > 0)
        {
            _look ??= new LogRowLook(theme, TextFont, _metrics);
        }

        var count = RowCount;
        var selectedReference = TimeMode == TimeColumnMode.SinceSelected ? ActiveEvent : null;

        // "Since previous" measures from the event before in time: the row above, or the row below when the newest event is first.
        var previousOffset = NewestFirst ? 1 : -1;
        var shown = 0;
        for (var i = 0; i < _pool.Count; i++)
        {
            var index = _viewport.First + i;
            if (_source is null || index >= count)
            {
                _pool[i].Clear();
                continue;
            }

            shown++;
            var e = _source[index];
            var previous = index + previousOffset;
            var reference = TimeMode == TimeColumnMode.SincePrevious
                ? (previous >= 0 && previous < count ? _source[previous] : null)
                : selectedReference;
            _pool[i].Bind(
                index,
                e,
                _look!,
                CellTimeDisplay.TimeCell(e, reference, TimeMode),
                _selection.IsSelected(index),
                IsFocused && index == _selection.Active,
                IsBookmarked?.Invoke(e) == true,
                Highlighter);
        }

        ShowHover();
        if (shown != _shownRows)
        {
            _shownRows = shown;
            (ControlAutomationPeer.FromElement(this) as LogGridAutomationPeer)?.NotifyRowsChanged();
        }
    }

    private void SyncScrollBar()
    {
        _syncingScrollBar = true;
        try
        {
            VerticalBar.Maximum = _viewport.MaxFirst;
            VerticalBar.ViewportSize = _viewport.VisibleRows;
            VerticalBar.LargeChange = _viewport.PageSize;

            // While its thumb is dragged the bar stands between two rows. Rounding that would throw away every movement of less than a row,
            // and in a short list the thumb would never get anywhere.
            if ((int)Math.Round(VerticalBar.Value) != _viewport.First)
            {
                VerticalBar.Value = _viewport.First;
            }

            VerticalBar.IsVisible = _viewport.MaxFirst > 0;
        }
        finally
        {
            _syncingScrollBar = false;
        }
    }

    private void OnScrollBarValueChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        if (!_syncingScrollBar)
        {
            ScrollToRow((int)Math.Round(e.NewValue));
        }
    }

    // ------------------------------------------------------------------ mouse, wheel and touch

    /// <summary>The row at <paramref name="position"/> of the rows; -1 when there is none.</summary>
    private int RowAt(Point position)
    {
        var index = position.Y < 0 ? -1 : _viewport.First + (int)(position.Y / _metrics.RowHeight);
        return index < RowCount ? index : -1;
    }

    private void OnRowsPointerMoved(object? sender, PointerEventArgs e)
    {
        _mouse = e.Pointer.Type == PointerType.Mouse ? e.GetPosition(RowsHost) : null;
        ShowHover();
    }

    private void OnRowsPointerExited(object? sender, PointerEventArgs e)
    {
        _mouse = null;
        ShowHover();
    }

    // Also after scrolling: another row is then under a mouse that did not move.
    private void ShowHover()
    {
        var hovered = _mouse is { } position && new Rect(RowsHost.Bounds.Size).Contains(position) ? RowAt(position) : -1;
        foreach (var row in _pool)
        {
            row.IsHovered = row.Index >= 0 && row.Index == hovered;
        }
    }

    private void OnRowsWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        // A tilt wheel or a sideways touchpad swipe has nothing to scroll here (rows never extend sideways): leave it unhandled for
        // whatever sits around the grid, rather than turning it into vertical movement.
        if (Math.Abs(e.Delta.Y) <= Math.Abs(e.Delta.X))
        {
            return;
        }

        // One notch is a delta of 1. Precision wheels and touchpads send many small parts of it; the accumulator keeps the part of a row
        // that has not yet been scrolled.
        var rows = _wheel.Add(e.Delta.Y * WheelAccumulator.NotchDelta);
        if (rows != 0 && !ScrollRows(rows))
        {
            _wheel.Reset(); // already at the first or last row: do not store up movement the other way would have to work off
        }

        e.Handled = true;
    }

    private void OnRowsPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        Focus(NavigationMethod.Pointer);

        // A finger or pen that lands may be the start of a drag that scrolls the list, so it selects when it is lifted as a tap
        // (OnRowsTapped), not on contact. Only the mouse selects on press.
        if (e.Pointer.Type != PointerType.Mouse)
        {
            return;
        }

        var rightButton = e.Properties.IsRightButtonPressed;
        if (SelectAt(e.GetPosition(RowsHost), e.KeyModifiers, rightButton))
        {
            e.Handled = true;
        }
    }

    /// <summary>
    /// Selects the row at <paramref name="position"/> (Shift extends the selection, Ctrl toggles the row). Returns false when no row is
    /// there, or when a right-click landed on a selected row, which keeps a multi-row selection for the context menu.
    /// </summary>
    private bool SelectAt(Point position, KeyModifiers modifiers, bool rightButton)
    {
        var index = RowAt(position);
        if (index < 0 || (rightButton && _selection.IsSelected(index)))
        {
            return false;
        }

        if (modifiers.HasFlag(KeyModifiers.Shift))
        {
            _selection.ExtendTo(index);
        }
        else if (modifiers.HasFlag(Shortcuts.Current.Command))
        {
            _selection.Toggle(index);
        }
        else
        {
            _selection.SelectSingle(index);
        }

        BindRows();
        RaiseSelectionChanged();
        if (!rightButton)
        {
            RowPicked?.Invoke(this, EventArgs.Empty);
        }

        return true;
    }

    /// <summary>A tap of a finger or pen selects the row. (The mouse selected on press; a drag that scrolled the list is not a tap.)</summary>
    private void OnRowsTapped(object? sender, TappedEventArgs e)
    {
        if (e.Pointer.Type != PointerType.Mouse)
        {
            SelectAt(e.GetPosition(RowsHost), e.KeyModifiers, rightButton: false);
        }
    }

    /// <summary>
    /// Press and hold with a finger opens the row menu without any press having selected a row: select the row under the finger first, so
    /// the menu acts on it. A selection that already contains the row stays as it is. The menu key has no position and changes nothing.
    /// </summary>
    private void OnRowsContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (e.TryGetPosition(RowsHost, out var position) && RowAt(position) is >= 0 and var index && !_selection.IsSelected(index))
        {
            _selection.SelectSingle(index);
            BindRows();
            RaiseSelectionChanged();
        }
    }

    /// <summary>A finger or pen drags the list: the rows follow it, and keep moving a little after it lifts (inertia).</summary>
    private void OnRowsPanned(object? sender, ScrollGestureEventArgs e)
    {
        // The gesture says how far the content scrolls, the accumulator wants the way the finger went.
        var rows = _pan.Add(-e.Delta.Y, _metrics.RowHeight);
        if (rows != 0 && !ScrollRows(rows))
        {
            _pan.Reset(); // at the first or last row: do not store up movement the other way would have to work off
            e.ShouldEndScrollGesture = true; // a coasting list has run out of rows
        }

        e.Handled = true;
    }

    // ------------------------------------------------------------------ keyboard

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || RowCount == 0 || e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            return;
        }

        var command = e.KeyModifiers.HasFlag(Shortcuts.Current.Command);
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var active = _selection.Active < 0 ? _viewport.First : _selection.Active;
        var last = RowCount - 1;

        int? target = e.Key switch
        {
            Key.Up => active - 1,
            Key.Down => active + 1,
            Key.PageUp => active - _viewport.PageSize,
            Key.PageDown => active + _viewport.PageSize,
            Key.Home => 0,
            Key.End => last,
            _ => null,
        };

        if (target is { } t)
        {
            // With nothing selected yet, the first arrow press selects the top visible row rather than skipping it.
            t = _selection.Active < 0 && e.Key is Key.Down or Key.Up ? active : Math.Clamp(t, 0, last);
            if (shift)
            {
                _selection.ExtendTo(t);
            }
            else
            {
                _selection.SelectSingle(t);
            }

            _viewport.EnsureVisible(t);
            BindRows();
            RaiseSelectionChanged();
            RowPicked?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }
        else if (command && e.Key == Key.A)
        {
            _selection.SelectAll();
            BindRows();
            RaiseSelectionChanged();
            e.Handled = true;
        }
        else if (command && e.Key == Key.C && _selection.Count > 0)
        {
            CopyRequested?.Invoke(this, shift);
            e.Handled = true;
        }
    }

    // The rows may be out of date, and the theme another one, when the tab of the grid comes to the front.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ChangeLook();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsFocusedProperty)
        {
            BindRows(); // shows / hides the focus outline
        }
    }
}
