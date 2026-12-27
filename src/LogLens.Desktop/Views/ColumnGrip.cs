using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace LogLens.Desktop.Views;

/// <summary>
/// The draggable edge of a column header (FR-G1). It only reports what the user did (how far the edge was dragged, an arrow-key nudge, a
/// double-click to reset) and the owner decides the width. Focusable, so a column can be resized from the keyboard too.
/// </summary>
public sealed class ColumnGrip : Border
{
    /// <summary>Pixels per arrow-key press.</summary>
    private const double KeyboardStep = 8;

    private IPointer? _dragging;
    private double _startX;
    private bool _moved;

    static ColumnGrip()
    {
        FocusableProperty.OverrideDefaultValue<ColumnGrip>(true);
        BackgroundProperty.OverrideDefaultValue<ColumnGrip>(Brushes.Transparent); // the whole strip takes the pointer, not just the line
    }

    public ColumnGrip()
    {
        Cursor = new Cursor(StandardCursorType.SizeWestEast);
    }

    /// <summary>+1 when moving the grip right widens its column (the grip is on the column's right edge), -1 when it narrows it.</summary>
    public int Direction { get; set; } = 1;

    /// <summary>A drag began; remember the column's width.</summary>
    public event EventHandler? DragStarted;

    /// <summary>The pointer moved: how much wider (negative: narrower) the column should be than when the drag began.</summary>
    public event EventHandler<double>? DragDelta;

    /// <summary>The drag ended; the width can be saved. Not raised for a click that moved nothing.</summary>
    public event EventHandler? DragCompleted;

    /// <summary>An arrow key was pressed: make the column this much wider (negative: narrower).</summary>
    public event EventHandler<double>? Nudged;

    /// <summary>Double-click, or Home: back to the automatic width.</summary>
    public event EventHandler? ResetRequested;

    protected override AutomationPeer OnCreateAutomationPeer() => new GripAutomationPeer(this);

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        e.Handled = true;
        Focus(NavigationMethod.Pointer);
        if (e.ClickCount == 2)
        {
            EndDrag();
            ResetRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        // Window coordinates: the grip itself moves while the column is resized.
        _startX = e.GetPosition(null).X;
        _moved = false;
        _dragging = e.Pointer;
        e.Pointer.Capture(this);
        DragStarted?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!ReferenceEquals(_dragging, e.Pointer))
        {
            return;
        }

        var delta = e.GetPosition(null).X - _startX;
        if (delta != 0 || _moved)
        {
            _moved = true;
            DragDelta?.Invoke(this, delta * Direction);
        }

        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (ReferenceEquals(_dragging, e.Pointer) && e.InitialPressMouseButton == MouseButton.Left)
        {
            EndDrag();
            e.Handled = true;
        }
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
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
        if (_moved)
        {
            DragCompleted?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Left:
                Nudged?.Invoke(this, -KeyboardStep * Direction);
                break;
            case Key.Right:
                Nudged?.Invoke(this, KeyboardStep * Direction);
                break;
            case Key.Home:
                ResetRequested?.Invoke(this, EventArgs.Empty);
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private sealed class GripAutomationPeer(ColumnGrip grip) : ControlAutomationPeer(grip)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Thumb;
    }
}
