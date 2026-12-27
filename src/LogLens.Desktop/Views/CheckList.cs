using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace LogLens.Desktop.Views;

/// <summary>
/// A list to tick rows in: a click or the space bar turns one on or off. The arrow keys, Page Up / Down, Home and End only move the focus;
/// in a plain <see cref="ListBox"/> whose rows toggle they would turn every row they pass.
/// </summary>
public sealed class CheckList : ListBox
{
    public CheckList()
    {
        SelectionMode = SelectionMode.Multiple | SelectionMode.Toggle;
        Classes.Add("checks");
        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
    }

    protected override Type StyleKeyOverride => typeof(ListBox);

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None || ItemCount == 0)
        {
            return;
        }

        var page = Math.Max(1, GetRealizedContainers().Count(c => c.IsEffectivelyVisible) - 2);
        var from = GetRealizedContainers().FirstOrDefault(c => c.IsKeyboardFocusWithin) is { } focused ? IndexFromContainer(focused) : -1;
        int? to = e.Key switch
        {
            Key.Up => from - 1,
            Key.Down => from + 1,
            Key.PageUp => from - page,
            Key.PageDown => from + page,
            Key.Home => 0,
            Key.End => ItemCount - 1,
            _ => null,
        };
        if (to is not { } index)
        {
            return;
        }

        e.Handled = true;
        index = Math.Clamp(index, 0, ItemCount - 1);
        ScrollIntoView(index);
        ContainerFromIndex(index)?.Focus(NavigationMethod.Directional);
    }
}
