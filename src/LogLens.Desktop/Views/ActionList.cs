using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace LogLens.Desktop.Views;

/// <summary>
/// A list whose rows do something: a click, Enter or the space bar raises <see cref="RowInvoked"/>, as a click on an item of a WinUI
/// <c>ListView</c>. The arrow keys move between the rows. Buttons and fields inside a row keep their clicks and keys.
/// </summary>
public sealed class ActionList : ListBox
{
    public ActionList()
    {
        Classes.Add("actions");
        AddHandler(TappedEvent, OnTapped);
    }

    /// <summary>The item of the row.</summary>
    public event EventHandler<object>? RowInvoked;

    /// <summary>The row that has the keyboard focus, or a control in it; -1 for none.</summary>
    public int FocusedRow => GetRealizedContainers().FirstOrDefault(c => c.IsKeyboardFocusWithin) is { } row ? IndexFromContainer(row) : -1;

    protected override Type StyleKeyOverride => typeof(ListBox);

    /// <summary>Moves the keyboard focus to a row, or to the last one.</summary>
    public void FocusRow(int index)
    {
        if (ItemCount == 0)
        {
            return;
        }

        index = Math.Clamp(index, 0, ItemCount - 1);
        SelectedIndex = index;
        UpdateLayout(); // a row that was just added has no control yet
        ScrollIntoView(index);
        ContainerFromIndex(index)?.Focus(NavigationMethod.Directional);
    }

    // Enter and the space bar would select the row and go no further.
    protected override bool ShouldTriggerSelection(Visual selectable, KeyEventArgs eventArgs) => false;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Source is not Control source || (source != this && ContainerOf(source) != source))
        {
            return; // typed into a field of a row
        }

        if (e.Key is Key.Enter or Key.Space && e.KeyModifiers == KeyModifiers.None && ItemFromContainer(source) is { } item)
        {
            e.Handled = true;
            RowInvoked?.Invoke(this, item);
            return;
        }

        base.OnKeyDown(e);
    }

    private void OnTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is Visual source && ContainerOf(source) is { } row
            && !source.GetSelfAndVisualAncestors().TakeWhile(v => v != row).Any(v => v is Button or TextBox)
            && ItemFromContainer(row) is { } item)
        {
            RowInvoked?.Invoke(this, item);
        }
    }

    private Control? ContainerOf(Visual visual) => visual.FindAncestorOfType<ListBoxItem>(includeSelf: true) is { } row && IndexFromContainer(row) >= 0 ? row : null;
}
