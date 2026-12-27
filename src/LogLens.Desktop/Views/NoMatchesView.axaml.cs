using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>Shown over the list when the filters leave no event (DESIGN.md, Empty Results): which ones are on, and removing them one by one.</summary>
public sealed partial class NoMatchesView : UserControl
{
    public NoMatchesView() => InitializeComponent();

    public event EventHandler? ClearRequested;

    private void OnClearClick(object? sender, RoutedEventArgs e) => ClearRequested?.Invoke(this, EventArgs.Empty);

    // Removing one filter can leave the list empty with other lines, so the focus stays among them; once events are back, it is on the list.
    private async void OnRemoveClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: ActiveFilter filter } button || DataContext is not LogViewModel viewModel)
        {
            return;
        }

        var method = button.Classes.Contains(":focus-visible") ? NavigationMethod.Tab : NavigationMethod.Unspecified;
        var index = viewModel.NoMatchFilters.IndexOf(filter);
        filter.Remove();
        await viewModel.WhenSettledAsync();
        if (!viewModel.ShowNoMatches || TopLevel.GetTopLevel(this) is not { FocusManager: { } focus } || focus.GetFocusedElement() is not (null or LogGrid))
        {
            return; // events are back, or the user has moved on
        }

        UpdateLayout();
        var next = Math.Clamp(index, 0, Math.Max(0, viewModel.NoMatchFilters.Count - 1));
        Filters.ContainerFromIndex(next)?.FindDescendantOfType<Button>()?.Focus(method);
    }
}
