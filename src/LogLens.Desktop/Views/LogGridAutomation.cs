using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;

namespace LogLens.Desktop.Views;

/// <summary>
/// Accessibility of the <see cref="LogGrid"/> (UX-5): screen readers see a multi-select list whose items are the visible rows, each with its
/// position in the whole log ("3 of 250,000"), selection state and the row text. The grid only ever has visuals for the rows on screen, so
/// the list reports those as its children and offers scrolling for the rest, the same model a virtualising list uses.
/// </summary>
internal sealed class LogGridAutomationPeer(LogGrid grid) : ControlAutomationPeer(grid), ISelectionProvider, IScrollProvider
{
    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.List;

    protected override IReadOnlyList<AutomationPeer> GetChildrenCore() => [.. grid.VisibleRows().Select(CreatePeerForElement)];

    /// <summary>There are more or fewer rows on screen than before.</summary>
    internal void NotifyRowsChanged() => InvalidateChildren();

    /// <summary>
    /// Other rows are selected. The keyboard focus stays on the grid itself, so this is also what makes a screen reader read the row the
    /// arrow keys moved to.
    /// </summary>
    internal void NotifySelectionChanged() => RaisePropertyChangedEvent(SelectionPatternIdentifiers.SelectionProperty, null, null);

    // ----- ISelectionProvider

    public bool CanSelectMultiple => true;

    public bool IsSelectionRequired => false;

    public IReadOnlyList<AutomationPeer> GetSelection()
        => [.. grid.VisibleRows().Where(r => grid.IsRowSelected(r.Index)).Select(CreatePeerForElement)];

    // ----- IScrollProvider (vertical only)

    public bool HorizontallyScrollable => false;

    public double HorizontalScrollPercent => -1; // not scrollable

    public double HorizontalViewSize => 100;

    public bool VerticallyScrollable => grid.MaxFirstRow > 0;

    public double VerticalScrollPercent => grid.MaxFirstRow > 0 ? 100.0 * grid.FirstRow / grid.MaxFirstRow : -1;

    public double VerticalViewSize => grid.RowCount == 0 ? 100 : Math.Min(100, 100.0 * grid.VisibleRowCount / grid.RowCount);

    public void Scroll(ScrollAmount horizontalAmount, ScrollAmount verticalAmount)
        => grid.ScrollRows(verticalAmount switch
        {
            ScrollAmount.LargeDecrement => -grid.VisibleRowCount,
            ScrollAmount.SmallDecrement => -1,
            ScrollAmount.SmallIncrement => 1,
            ScrollAmount.LargeIncrement => grid.VisibleRowCount,
            _ => 0,
        });

    public void SetScrollPercent(double horizontalPercent, double verticalPercent)
    {
        if (verticalPercent >= 0)
        {
            grid.ScrollToRow((int)Math.Round(grid.MaxFirstRow * Math.Clamp(verticalPercent, 0, 100) / 100));
        }
    }
}

/// <summary>One visible row as a list item: selection and keyboard focus act on the grid's selection model.</summary>
internal sealed class LogRowAutomationPeer(LogRow row) : ControlAutomationPeer(row), ISelectionItemProvider
{
    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ListItem;

    protected override string GetNameCore() => row.AccessibleName;

    protected override AutomationPeer GetParentCore() => CreatePeerForElement(row.Owner);

    protected override int GetPositionInSetCore() => row.Index + 1;

    protected override int GetSizeOfSetCore() => row.Owner.RowCount;

    protected override bool IsKeyboardFocusableCore() => true;

    protected override bool HasKeyboardFocusCore() => row.Owner.IsFocused && ReferenceEquals(row.Owner.ActiveRowVisual(), row);

    protected override void SetFocusCore()
    {
        row.Owner.Focus();
        Select();
    }

    protected override void BringIntoViewCore()
    {
        // a row with a peer is already on screen
    }

    // ----- ISelectionItemProvider

    public bool IsSelected => row.Owner.IsRowSelected(row.Index);

    public ISelectionProvider? SelectionContainer => CreatePeerForElement(row.Owner) as ISelectionProvider;

    public void Select() => row.Owner.SelectRowFromAutomation(row.Index, SelectionChange.Single);

    public void AddToSelection() => row.Owner.SelectRowFromAutomation(row.Index, SelectionChange.Add);

    public void RemoveFromSelection() => row.Owner.SelectRowFromAutomation(row.Index, SelectionChange.Remove);
}

internal enum SelectionChange
{
    Single,
    Add,
    Remove,
}
