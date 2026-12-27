using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LogLens.Core.Collections;
using LogLens.Core.Settings;
using LogLens.Desktop.Views;
using LogLens.ViewModels;

namespace LogLens.Desktop.Tests;

/// <summary>The detail pane of a log (FR-D1 … FR-D6).</summary>
public sealed class DetailPaneTests : LogViewTest
{
    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public async Task The_pane_follows_the_selection(ThemePreference theme)
    {
        var (window, view) = await Open(WriteStructuredLog(), theme);
        Assert.Equal("Order 1 -> shipped", BoxOf(view, "MessageText").Text);
        Assert.False(Part<StackPanel>(view, "ExceptionSection").IsVisible);

        Press(window, Key.Down);
        Press(window, Key.Down);
        Part<Expander>(view, "RawSection").IsExpanded = true;
        Render(window, $"details-{theme}");

        Assert.Equal("Order 3 -> shipped", BoxOf(view, "MessageText").Text);
        Assert.StartsWith("Error", Part<SelectableTextBlock>(view, "HeaderText").Text, StringComparison.Ordinal);
        Assert.Equal("System.InvalidOperationException: Declined", BoxOf(view, "ExceptionText").Text);
        Assert.Equal(view.ViewModel.RawText, BoxOf(view, "RawText").Text);
        Assert.True(BoxOf(view, "MessageText").IsReadOnly);
        Assert.Equal("Exception", AutomationProperties.GetName(BoxOf(view, "ExceptionText")));
        Assert.Equal(["SourceContext: Orders.Api"], Part<ListBox>(view, "PropertiesList").GetVisualDescendants().OfType<ListBoxItem>().Select(AutomationProperties.GetName));

        Click(window, Part<Button>(view, "CopyExceptionButton"));
        Assert.Equal("System.InvalidOperationException: Declined", await window.Clipboard!.TryGetTextAsync());
    }

    [AvaloniaFact]
    public async Task A_property_filters_excludes_and_copies()
    {
        var (window, view) = await Open(WriteStructuredLog());
        var item = Part<ListBox>(view, "PropertiesList").GetVisualDescendants().OfType<ListBoxItem>().Single();

        Click(window, item.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == "Filter to this value"));
        await view.ViewModel.WhenSettledAsync();
        Assert.Equal(10, Grid(view).RowCount);
        view.ClearFilters();
        await view.ViewModel.WhenSettledAsync();
        Dispatcher.UIThread.RunJobs();

        item = Part<ListBox>(view, "PropertiesList").GetVisualDescendants().OfType<ListBoxItem>().Single();
        item.Focus(NavigationMethod.Tab);
        Press(window, Key.Apps);
        Press(window, Key.Up); // the last item: Copy value
        Press(window, Key.Enter);
        Assert.Equal("Orders.Api", await window.Clipboard!.TryGetTextAsync());
    }

    [AvaloniaFact]
    public async Task Dragging_the_edge_resizes_the_pane_and_it_is_remembered()
    {
        var (window, view) = await Open(WriteStructuredLog());
        var grip = Grip(view, "PaneGrip");
        var width = PaneWidth(view);
        Assert.Equal(DetailPaneSize.Width(null, view.Bounds.Width), width);
        var from = Centre(grip, window);

        window.MouseDown(from, MouseButton.Left);
        window.MouseMove(from + new Point(-60, 0));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(width + 60, PaneWidth(view));
        Assert.Null(Settings.Current.DetailPaneWidth);
        window.MouseUp(from + new Point(-60, 0), MouseButton.Left);
        Assert.Equal(width + 60, Settings.Current.DetailPaneWidth);

        Press(window, Key.Right);
        Assert.Equal(width + 52, Settings.Current.DetailPaneWidth);
        Press(window, Key.Home);
        Assert.Null(Settings.Current.DetailPaneWidth);
        Assert.Equal(width, PaneWidth(view));
    }

    [AvaloniaFact]
    public async Task Hiding_the_pane_gives_the_list_its_room_and_the_focus()
    {
        var (window, view) = await Open(WriteStructuredLog());
        BoxOf(view, "MessageText").Focus();

        Press(window, Key.D, RawInputModifiers.Control);
        Render(window, "details-hidden");

        Assert.True(Settings.Current.DetailPaneHidden);
        Assert.Equal(view.Bounds.Width, Grid(view).Bounds.Width);
        Assert.True(Grid(view).IsFocused);
        var button = Part<Button>(view, "DetailPaneButton");
        Assert.Equal("Show details", AutomationProperties.GetName(button));

        Click(window, button);
        Assert.False(Settings.Current.DetailPaneHidden);
        Assert.True(Part<Border>(view, "DetailPane").IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public async Task Of_a_huge_message_only_the_start_shows_until_the_rest_is_asked_for()
    {
        var path = Path.Combine(Folder, "huge.log");
        var message = string.Concat(Enumerable.Repeat("payload ", 40_000)).Trim();
        await File.WriteAllLinesAsync(path, [$"2026-11-13 10:15:00.000 +00:00 [INF] {message}"], TestContext.Current.CancellationToken);
        var (window, view) = await Open(path);
        var text = Part<DetailText>(view, "MessageText");
        var all = Part<HyperlinkButton>(text, "ShowAllButton");

        Assert.Equal(DetailText.MaxStartLength, BoxOf(view, "MessageText").Text!.Length);
        Assert.Equal("Show all 319,999 characters", all.Content);

        all.Focus();
        Press(window, Key.Enter);
        Assert.Equal(message, BoxOf(view, "MessageText").Text);
        Assert.False(all.IsVisible);
        Assert.True(BoxOf(view, "MessageText").IsFocused);
    }

    [AvaloniaFact]
    public async Task Everything_fits_the_smallest_window()
    {
        var (window, view) = await Open(WriteStructuredLog());
        Settings.Update(s => s with { HideRules = [new HideRule { Name = "Verbose", Query = "@l = 'Verbose'" }] });
        view.ViewModel.ShowOnlyLike(view.ViewModel.SelectedEvent!);
        Press(window, Key.F, RawInputModifiers.Control);
        window.Width = window.MinWidth;
        window.Height = window.MinHeight;
        await view.ViewModel.WhenSettledAsync();
        Render(window, "log-minimum");

        foreach (var name in new[] { "TailButton", "RefreshButton", "DetailPaneButton", "HideRulesButton", "PinChip", "ClearFiltersLink" })
        {
            var control = Part<Button>(view, name);
            var right = control.TranslatePoint(new Point(control.Bounds.Width, 0), view)!.Value.X;
            Assert.True(right <= view.Bounds.Width, $"{name} ends at {right}");
        }

        Assert.True(Grid(view).Bounds.Height > 60, $"The list is {Grid(view).Bounds.Height} high");
    }

    private static double PaneWidth(LogView view) => Part<Border>(view, "DetailPane").Bounds.Width;

    private static TextBox BoxOf(LogView view, string name) => Part<TextBox>(Part<DetailText>(view, name), "Box");
}
