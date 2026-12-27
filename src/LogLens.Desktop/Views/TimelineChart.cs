using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using LogLens.Core.Analysis;
using LogLens.Core.Filtering;
using LogLens.Core.Models;

namespace LogLens.Desktop.Views;

/// <summary>
/// The bars of the timeline (FR-N2), stacked by level, with a lane under them marking the worst level of each bar (<see cref="TimelineMarks"/>).
/// It draws itself from the shared model: no control per bar. A drag across it, a click on a bar, or the arrow keys and Enter pick a time range
/// (<see cref="RangeSelected"/>); the range applied to the list is outlined and the bars outside it are dimmed.
/// </summary>
public sealed class TimelineChart : Control
{
    public static readonly StyledProperty<TimelineData> DataProperty =
        AvaloniaProperty.Register<TimelineChart, TimelineData>(nameof(Data), TimelineData.Empty, coerce: (_, value) => value ?? TimelineData.Empty);

    /// <summary>The time range the list shows; open for all.</summary>
    public static readonly StyledProperty<TimeRange> AppliedRangeProperty =
        AvaloniaProperty.Register<TimelineChart, TimeRange>(nameof(AppliedRange), TimeRange.Open, coerce: (_, value) => value ?? TimeRange.Open);

    /// <summary>A shorter drag is a click on a bar.</summary>
    private const double DragThreshold = 4;

    private const int PageStep = 10;

    private readonly TimelineCursor _cursor = new();
    private Look? _look;
    private TimelineData _shown = TimelineData.Empty; // what is drawn: Data, but it holds still during a drag
    private IPointer? _dragging;
    private double _dragFrom;
    private double _dragTo;
    private bool _cursorVisible;
    private double? _pointerX;

    static TimelineChart()
    {
        FocusableProperty.OverrideDefaultValue<TimelineChart>(true);
        AffectsRender<TimelineChart>(AppliedRangeProperty);
    }

    public TimelineChart()
    {
        ActualThemeVariantChanged += (_, _) => ChangeLook();
        ResourcesChanged += (_, _) => ChangeLook(); // the accent colour of the system
    }

    /// <summary>The user picked a time range; the times are wall-clock readings in the display zone.</summary>
    public event EventHandler<(DateTime From, DateTime To)>? RangeSelected;

    /// <summary>The user wants the whole time again.</summary>
    public event EventHandler? ClearRequested;

    /// <summary>What a screen reader should say about the bars chosen with the keyboard.</summary>
    public event EventHandler<string>? Announced;

    public TimelineData Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public TimeRange AppliedRange
    {
        get => GetValue(AppliedRangeProperty);
        set => SetValue(AppliedRangeProperty, value);
    }

    /// <summary>The bars chosen with the keyboard; null while none are.</summary>
    internal (int First, int Last)? ChosenBars => _cursorVisible ? _cursor.Bars(_shown) : null;

    /// <summary>What is drawn.</summary>
    internal TimelineLayout Layout => new(_shown, Bounds.Width, Bounds.Height);

    protected override AutomationPeer OnCreateAutomationPeer() => new ChartAutomationPeer(this);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DataProperty)
        {
            ShowData();
        }
        else if (change.Property == AppliedRangeProperty && !IsFocused)
        {
            _cursor.Clear(); // the next use of the keyboard starts at the new range
        }
    }

    // New events of a tail wait until the drag is over: the bars would move under the pointer.
    private void ShowData()
    {
        if (_dragging is null && !ReferenceEquals(_shown, Data))
        {
            _shown = Data;
            UpdateToolTip();
            InvalidateVisual();
        }
    }

    // ------------------------------------------------------------------ drawing

    private void ChangeLook()
    {
        _look = null;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size)); // the space between the bars takes the pointer too
        var layout = Layout;
        if (!layout.IsVisible)
        {
            return;
        }

        var look = _look ??= new Look(this);
        DrawBars(context, layout, look);
        if (!AppliedRange.IsOpen)
        {
            var (left, right) = layout.Outline(AppliedRange);
            DrawOutline(context, look.RangePen, left, right);
        }

        if (_dragging is not null)
        {
            DrawOutline(context, look.ChoicePen, Math.Min(_dragFrom, _dragTo), Math.Max(_dragFrom, _dragTo));
        }
        else if (ChosenBars is var (first, last))
        {
            DrawOutline(context, look.ChoicePen, layout.Left(first), layout.Left(last + 1));
        }
    }

    // On whole pixels, so that bars of the same height look the same and the levels in a bar meet without a seam.
    private void DrawBars(DrawingContext context, in TimelineLayout layout, Look look)
    {
        var scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        double Snap(double value) => Math.Round(value * scale) / scale;

        var data = layout.Data;
        var applied = AppliedRange;
        var gap = layout.Width / data.BucketCount >= 3 ? 1 : 0;
        var bottom = Snap(layout.BarsBottom);
        for (var bucket = 0; bucket < data.BucketCount; bucket++)
        {
            var total = data.Totals[bucket];
            if (total == 0)
            {
                continue;
            }

            // Bars outside the applied range are dimmed, so the range the list is showing stands out.
            var dimmed = (applied.From is { } from && data.BucketStart(bucket + 1) <= from) || (applied.To is { } to && data.BucketStart(bucket) > to);
            var left = Snap(layout.Left(bucket));
            var width = Math.Max(1, Snap(layout.Left(bucket + 1)) - left - gap);
            var height = layout.BarHeight(bucket);
            var below = 0;
            foreach (var level in Look.StackOrder)
            {
                var count = data.CountsByLevel[(int)level][bucket];
                if (count == 0)
                {
                    continue;
                }

                var segmentBottom = Snap(bottom - (height * below / total));
                below += count;
                var segmentTop = Snap(bottom - (height * below / total));
                if (segmentBottom > segmentTop)
                {
                    context.FillRectangle(look.Mark(level, dimmed), new Rect(left, segmentTop, width, segmentBottom - segmentTop));
                }
            }

            if (data.WorstLevel(bucket) is { } worst)
            {
                context.FillRectangle(look.Mark(worst, dimmed), new Rect(left, Snap(layout.LaneTop), Math.Max(2, width), TimelineMarks.Height(worst)));
            }
        }
    }

    private void DrawOutline(DrawingContext context, IPen pen, double left, double right)
        => context.DrawRectangle(null, pen, new Rect(left, 0, Math.Max(right - left, pen.Thickness), Bounds.Height).Deflate(pen.Thickness / 2), 2, 2);

    // ------------------------------------------------------------------ pointer

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var point = e.GetCurrentPoint(this);
        if (_dragging is not null || !Layout.IsVisible || !point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        e.Handled = true;
        Focus(NavigationMethod.Pointer);
        _cursorVisible = false;
        _dragging = e.Pointer;
        _dragFrom = _dragTo = Math.Clamp(point.Position.X, 0, Bounds.Width);
        e.Pointer.Capture(this);
        InvalidateVisual();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        _pointerX = e.GetPosition(this).X;
        UpdateToolTip();
        if (ReferenceEquals(_dragging, e.Pointer))
        {
            _dragTo = Math.Clamp(_pointerX.Value, 0, Bounds.Width);
            e.Handled = true;
            InvalidateVisual();
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!ReferenceEquals(_dragging, e.Pointer) || e.InitialPressMouseButton != MouseButton.Left)
        {
            return;
        }

        _dragTo = Math.Clamp(e.GetPosition(this).X, 0, Bounds.Width);
        var layout = Layout;
        var bar = layout.BucketAt(_dragTo);
        var range = Math.Abs(_dragTo - _dragFrom) < DragThreshold ? layout.Data.RangeOf(bar, bar) : layout.RangeBetween(_dragFrom, _dragTo);
        e.Handled = true;
        EndDrag();
        _cursor.Clear(); // the arrow keys go on from here
        RangeSelected?.Invoke(this, range);
    }

    // Another window took the pointer, or a finger became a gesture of the system: nothing was picked.
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (ReferenceEquals(_dragging, e.Pointer))
        {
            EndDrag();
        }
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _pointerX = null;
        UpdateToolTip();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _pointerX = null;
        EndDrag();
    }

    private void EndDrag()
    {
        if (_dragging is not { } pointer)
        {
            return;
        }

        _dragging = null; // first: letting go of the pointer comes back here
        pointer.Capture(null);
        ShowData();
        InvalidateVisual();
    }

    private void UpdateToolTip()
        => ToolTip.SetTip(this, _pointerX is { } x && Layout is { IsVisible: true } layout && layout.BucketAt(x) is var bar ? TimelineText.Describe(_shown, bar, bar) : null);

    // ------------------------------------------------------------------ keyboard (UX-1, UX-5)

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        if (e.NavigationMethod != NavigationMethod.Pointer && !_shown.IsEmpty)
        {
            ShowCursor();
        }
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        _cursorVisible = false;
        InvalidateVisual();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if ((e.KeyModifiers & ~KeyModifiers.Shift) != KeyModifiers.None)
        {
            return;
        }

        if (_dragging is not null)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                EndDrag();
            }

            return;
        }

        var extend = e.KeyModifiers == KeyModifiers.Shift;
        switch (e.Key)
        {
            case Key.Left:
                Move(-1);
                break;
            case Key.Right:
                Move(1);
                break;
            case Key.PageUp:
                Move(-PageStep);
                break;
            case Key.PageDown:
                Move(PageStep);
                break;
            case Key.Home:
                Move(-_shown.BucketCount);
                break;
            case Key.End:
                Move(_shown.BucketCount);
                break;
            case Key.Enter or Key.Space when ChosenBars is var (first, last):
                e.Handled = true;
                RangeSelected?.Invoke(this, _shown.RangeOf(first, last));
                Announce("Time range applied");
                break;
            case Key.Escape or Key.Delete when !AppliedRange.IsOpen:
                e.Handled = true;
                ClearRequested?.Invoke(this, EventArgs.Empty);
                Announce("Time range cleared");
                break;
        }

        void Move(int bars)
        {
            if (_shown.IsEmpty)
            {
                return;
            }

            e.Handled = true;
            if (!_cursor.IsPlaced)
            {
                _cursor.Place(_shown, AppliedRange);
            }

            _cursor.Move(_shown, bars, extend);
            ShowCursor();
        }
    }

    /// <summary>Outlines the bars chosen with the keyboard and tells a screen reader what they hold.</summary>
    private void ShowCursor()
    {
        if (!_cursor.IsPlaced)
        {
            _cursor.Place(_shown, AppliedRange);
        }

        _cursorVisible = true;
        InvalidateVisual();
        if (ChosenBars is var (first, last))
        {
            var text = TimelineText.Describe(_shown, first, last).Replace('\n', ' ');
            Announce(text + (first == last ? ". Press Enter to show only this time." : ". Press Enter to show only this range."));
        }
    }

    private void Announce(string text)
    {
        AutomationProperties.SetItemStatus(this, text);
        Announced?.Invoke(this, text);
    }

    /// <summary>The brushes of one theme, made once and not for every frame.</summary>
    private sealed class Look
    {
        public static readonly LogLevel[] StackOrder = [.. TimelineText.StackOrder];

        private readonly IBrush?[] _marks = new IBrush?[Enum.GetValues<LogLevel>().Length];
        private readonly IBrush?[] _dimmed = new IBrush?[Enum.GetValues<LogLevel>().Length];

        public Look(TimelineChart chart)
        {
            foreach (var level in StackOrder)
            {
                var colour = Colour($"LevelMark{level}Brush");
                _marks[(int)level] = new ImmutableSolidColorBrush(colour);
                _dimmed[(int)level] = new ImmutableSolidColorBrush(colour, 0.35);
            }

            RangePen = new ImmutablePen(Colour("AccentFillColorDefaultBrush").ToUInt32(), 2);
            ChoicePen = new ImmutablePen(Colour("TextFillColorPrimaryBrush").ToUInt32());

            Color Colour(string key)
                => chart.TryFindResource(key, chart.ActualThemeVariant, out var value) && value is ISolidColorBrush brush
                    ? brush.Color
                    : throw new KeyNotFoundException($"There is no brush {key}.");
        }

        /// <summary>The outline of the applied range. An outline, since it reads without relying on colour.</summary>
        public IPen RangePen { get; }

        /// <summary>The outline of what is being chosen.</summary>
        public IPen ChoicePen { get; }

        public IBrush Mark(LogLevel level, bool dimmed) => (dimmed ? _dimmed : _marks)[(int)level]!;
    }

    private sealed class ChartAutomationPeer(TimelineChart chart) : ControlAutomationPeer(chart)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Custom;
    }
}
