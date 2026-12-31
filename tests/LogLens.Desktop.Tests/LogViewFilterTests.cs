using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LogLens.Core.Models;
using LogLens.Core.Settings;
using LogLens.Desktop.Views;

namespace LogLens.Desktop.Tests;

/// <summary>The filter bar, the find bar and the empty list (FR-S1 … FR-S7), used with keys and mouse.</summary>
public sealed class LogViewFilterTests : LogViewTest
{
    [AvaloniaFact]
    public async Task Typing_a_query_filters_the_list_and_Enter_goes_to_it()
    {
        var (window, view) = await Open(WriteStructuredLog());

        await Type(window, "@l = 'Error'");
        Press(window, Key.Enter);
        await view.ViewModel.WhenSettledAsync();

        Assert.Equal(3, Grid(view).RowCount);
        Assert.All(Grid(view).VisibleRows(), row => Assert.Equal(LogLevel.Error, row.Event!.Level));
        Assert.True(Grid(view).IsFocused);
    }

    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public async Task Typing_plain_text_filters_the_list_without_an_error_or_suggestions(ThemePreference theme)
    {
        var (window, view) = await Open(WriteStructuredLog(), theme);
        Assert.Contains("type text", QueryText(view).PlaceholderText, StringComparison.Ordinal);
        Render(window, $"log-query-empty-{theme}");

        await Type(window, "order ");
        Assert.False(Suggestions(view).IsOpen);
        await Type(window, "17");
        Assert.False(Suggestions(view).IsOpen);
        await WaitFor(() => Grid(view).RowCount == 1);
        Render(window, $"log-query-text-{theme}");
        Assert.False(view.ViewModel.HasQueryError);

        Press(window, Key.Escape);
        await Type(window, "not shipped");
        await WaitFor(() => view.ViewModel.HasQueryError);
        Render(window, $"log-query-text-error-{theme}");
        Assert.Contains("quotes", Part<TextBlock>(view, "QueryErrorText").Text, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task An_invalid_query_says_why_and_keeps_the_last_valid_one()
    {
        var (window, view) = await Open(WriteStructuredLog());
        await Type(window, "@l = 'Error'");
        await WaitFor(() => Grid(view).RowCount == 3);

        await Type(window, " and (");
        Assert.Equal("@l = 'Error' and (", QueryText(view).Text);
        await WaitFor(() => view.ViewModel.HasQueryError);
        Render(window, "log-query-error");

        var error = Part<TextBlock>(view, "QueryErrorText");
        Assert.True(error.IsEffectivelyVisible);
        Assert.Equal(view.ViewModel.QueryError, error.Text);
        Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(error));
        Assert.Equal(3, Grid(view).RowCount);
    }

    [AvaloniaTheory]
    [InlineData(Key.Enter)]
    [InlineData(Key.Tab)]
    public async Task A_suggestion_is_chosen_with_the_arrows_and_written_with_Enter_or_Tab(Key accept)
    {
        var (window, view) = await Open(WriteStructuredLog());
        var box = QueryText(view);

        await Type(window, "Source");
        Assert.True(Suggestions(view).IsOpen);
        Render(window, $"log-suggestions-{accept}");
        Press(window, Key.Down);
        Assert.Equal(0, view.ViewModel.SuggestionIndex);
        Assert.Contains("SourceContext", Part<Announcer>(Part<QueryBox>(view, "Query"), "Announcer").Text, StringComparison.Ordinal);
        Press(window, accept);

        Assert.StartsWith("SourceContext", box.Text, StringComparison.Ordinal);
        Assert.Equal(box.Text!.Length, box.CaretIndex);
        Assert.True(box.IsFocused);
        Assert.Equal(20, Grid(view).RowCount); // accepting is not applying
    }

    [AvaloniaFact]
    public async Task Escape_closes_the_suggestions_first_and_then_clears_the_query()
    {
        var (window, view) = await Open(WriteStructuredLog());
        await Type(window, "Source");

        Press(window, Key.Escape);
        Assert.False(Suggestions(view).IsOpen);
        Assert.Equal("Source", QueryText(view).Text);

        Press(window, Key.Escape);
        Assert.Equal(string.Empty, QueryText(view).Text);
        Assert.True(QueryText(view).IsFocused);
    }

    [AvaloniaFact]
    public async Task Tab_without_a_chosen_suggestion_leaves_the_box_and_closes_the_list()
    {
        var (window, view) = await Open(WriteStructuredLog());
        await Type(window, "Source");

        Press(window, Key.Tab);

        Assert.False(Suggestions(view).IsOpen);
        Assert.Equal("Filter syntax help", FocusedName(window));
    }

    [AvaloniaFact]
    public async Task A_suggestion_is_taken_with_a_click()
    {
        var (window, view) = await Open(WriteStructuredLog());
        await Type(window, "Source");
        var item = Suggestions(view).Child!.GetVisualDescendants().OfType<ListBoxItem>().First();

        var root = TopLevel.GetTopLevel(item)!;
        var at = item.TranslatePoint(new Point(20, item.Bounds.Height / 2), root)!.Value;
        root.MouseDown(at, MouseButton.Left);
        root.MouseUp(at, MouseButton.Left);

        Dispatcher.UIThread.RunJobs();
        Assert.StartsWith("SourceContext", QueryText(view).Text, StringComparison.Ordinal);
        Assert.True(QueryText(view).IsFocused);
        Assert.DoesNotContain(view.ViewModel.Suggestions, s => s.Text == "SourceContext"); // what follows a property is suggested now
    }

    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public async Task A_level_button_hides_its_level(ThemePreference theme)
    {
        var (window, view) = await Open(WriteStructuredLog(), theme);
        var warnings = LevelButton(view, "WRN");

        Click(window, warnings);
        await view.ViewModel.WhenSettledAsync();
        Render(window, $"log-level-off-{theme}");

        Assert.Equal(16, Grid(view).RowCount);
        Assert.False(warnings.IsChecked);
        Assert.Contains("Warning", AutomationProperties.GetName(warnings), StringComparison.Ordinal);
        Assert.Equal(0, warnings.GetVisualDescendants().OfType<LevelStripe>().Single().Opacity);
        Assert.Equal(-1, Part<ComboBox>(view, "MinLevelBox").SelectedIndex);
    }

    [AvaloniaFact]
    public async Task The_minimum_level_sets_the_buttons()
    {
        var (_, view) = await Open(WriteStructuredLog());

        Part<ComboBox>(view, "MinLevelBox").SelectedIndex = view.ViewModel.MinLevelOptions.ToList().FindIndex(o => o.Contains("Error", StringComparison.Ordinal));
        await view.ViewModel.WhenSettledAsync();

        Assert.Equal(6, Grid(view).RowCount);
        Assert.False(LevelButton(view, "WRN").IsChecked);
        Assert.True(LevelButton(view, "FTL").IsChecked);
    }

    [AvaloniaFact]
    public async Task The_time_form_filters_and_stays_open_when_a_time_cannot_be_read()
    {
        var (window, view) = await Open(WriteStructuredLog());
        var button = Part<DropDownButton>(view, "TimeButton");
        Click(window, button);
        var form = Assert.IsType<TimeFilterForm>(((Flyout)button.Flyout!).Content);
        Render(TopLevel.GetTopLevel(form)!, "time-form");

        form.FindControl<TextBox>("FromBox")!.Text = "nonsense";
        Enter();
        Assert.True(button.Flyout!.IsOpen);
        Assert.True(view.ViewModel.HasTimeError);

        form.FindControl<TextBox>("FromBox")!.Text = "10:15:18";
        Enter();
        await view.ViewModel.WhenSettledAsync();
        Assert.False(button.Flyout.IsOpen);
        Assert.Equal(3, Grid(view).RowCount);

        void Enter()
        {
            form.FindControl<TextBox>("FromBox")!.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public async Task A_filter_is_saved_under_a_name_and_recalled()
    {
        var (window, view) = await Open(WriteStructuredLog());
        view.ViewModel.QueryText = "@l = 'Error'";
        view.ViewModel.ApplyQueryNow();
        await view.ViewModel.WhenSettledAsync();
        var button = Part<DropDownButton>(view, "SavedFiltersButton");

        Choose("Save current filter…");
        var form = Assert.IsType<SaveFilterForm>(((Flyout)FlyoutBase.GetAttachedFlyout(button)!).Content);
        var name = form.FindControl<TextBox>("NameBox")!;
        Assert.True(name.IsFocused);
        Assert.False(form.FindControl<Button>("SaveButton")!.IsEnabled);
        name.Text = "Only_errors";
        Press(window, Key.Enter);
        Assert.Equal(["Only_errors"], Settings.Current.SavedFilters.Select(f => f.Name));

        view.ClearFilters();
        await view.ViewModel.WhenSettledAsync();
        Assert.Equal(20, Grid(view).RowCount);

        Choose("Only_errors");
        await view.ViewModel.WhenSettledAsync();
        Assert.Equal(3, Grid(view).RowCount);
        Assert.True(Grid(view).IsFocused);

        void Choose(string text)
        {
            Click(window, button);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick(); // lays the menu out
            var menu = TopLevel.GetTopLevel((Visual)window.FocusManager.GetFocusedElement()!)!;
            Render(menu, "saved-menu");
            menu.GetVisualDescendants().OfType<MenuItem>().Single(i => (i.Header as TextBlock)?.Text == text || i.Header as string == text).Focus();
            Press(window, Key.Enter);
        }
    }

    [AvaloniaFact]
    public async Task Hide_rules_are_switched_off_with_one_click()
    {
        Settings.Update(s => s with { HideRules = [new HideRule { Name = "Verbose", Query = "@l = 'Verbose'" }] });
        var (window, view) = await Open(WriteStructuredLog());
        await view.ViewModel.WhenSettledAsync();
        Assert.Equal(17, Grid(view).RowCount);

        Click(window, Part<ToggleButton>(view, "HideRulesButton"));
        await view.ViewModel.WhenSettledAsync();

        Assert.Equal(20, Grid(view).RowCount);
    }

    [AvaloniaFact]
    public async Task Closing_the_last_chip_keeps_the_focus_in_the_filter_bar()
    {
        var (window, view) = await Open(WriteStructuredLog());
        view.ViewModel.ShowOnlyLike(view.ViewModel.SelectedEvent!);
        await view.ViewModel.WhenSettledAsync();
        Dispatcher.UIThread.RunJobs();
        Render(window, "log-chip");
        var chip = Part<Button>(view, "PinChip");
        chip.Focus(NavigationMethod.Tab);

        Press(window, Key.Space);
        await view.ViewModel.WhenSettledAsync();

        Assert.False(chip.IsEffectivelyVisible);
        Assert.True(QueryText(view).IsFocused);
    }

    // ------------------------------------------------------------------ the empty list

    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public async Task With_no_events_left_the_filters_are_removed_one_at_a_time(ThemePreference theme)
    {
        var (window, view) = await Open(WriteStructuredLog(), theme);
        view.ViewModel.QueryText = "@m contains 'nothing like this'";
        view.ViewModel.ApplyQueryNow();
        Click(window, LevelButton(view, "WRN"));
        await WaitFor(() => view.ViewModel.ShowNoMatches && view.ViewModel.NoMatchFilters.Count == 2);
        Render(window, $"log-no-matches-{theme}");

        Assert.Equal("No events match these filters", view.FindControl<Announcer>("Announcer")!.Text);
        var remove = RemoveButtons(view);
        Assert.Equal(2, remove.Count);
        Assert.All(remove, b => Assert.False(string.IsNullOrEmpty(AutomationProperties.GetName(b))));

        // The level filter: the query still leaves nothing, so the focus stays on the line that is left.
        var level = remove.FindIndex(b => !AutomationProperties.GetName(b)!.Contains("nothing like this", StringComparison.Ordinal));
        remove[level].Focus(NavigationMethod.Tab);
        Press(window, Key.Space);
        await WaitFor(() => RemoveButtons(view) is [{ IsFocused: true }]);
        Assert.True(LevelButton(view, "WRN").IsChecked);

        Press(window, Key.Space);
        await WaitFor(() => Grid(view).IsFocused);
        Assert.Equal(20, Grid(view).RowCount);
        Assert.Equal(string.Empty, QueryText(view).Text);
    }

    // ------------------------------------------------------------------ find bar

    [AvaloniaFact]
    public async Task Find_steps_through_the_matches()
    {
        var (window, view) = await Open(WriteStructuredLog());

        Press(window, Key.F, RawInputModifiers.Control);
        Assert.True(Part<TextBox>(Part<FindBar>(view, "Find"), "Box").IsFocused);
        window.KeyTextInput("Order 1");
        await WaitFor(() => view.ViewModel.MatchSummary.Contains("11", StringComparison.Ordinal)); // 1 and 10 to 19
        Render(window, "log-find-bar");

        Press(window, Key.F3);
        Assert.Equal(9, Grid(view).ActiveIndex);
        Press(window, Key.Enter);
        Assert.Equal(10, Grid(view).ActiveIndex);
        Press(window, Key.F3, RawInputModifiers.Shift);
        Press(window, Key.Enter, RawInputModifiers.Shift);
        Assert.Equal(0, Grid(view).ActiveIndex);
        Assert.Equal("Order 1 -> shipped", view.ViewModel.SelectedEvent!.Message);

        Press(window, Key.Escape);
        Assert.False(view.ViewModel.FindBarVisible);
        Assert.True(Grid(view).IsFocused);
    }

    [AvaloniaFact]
    public async Task Only_matches_lists_the_matches_with_their_context()
    {
        var (window, view) = await Open(WriteStructuredLog());
        Press(window, Key.F, RawInputModifiers.Control);
        window.KeyTextInput("Order 5 ");
        view.ViewModel.OnlyMatches = true;
        await WaitFor(() => Grid(view).RowCount == 1);

        Part<NumericUpDown>(view, "ContextBox").Value = 2;
        await WaitFor(() => Grid(view).RowCount == 5);
        Part<NumericUpDown>(view, "ContextBox").Value = null;
        await WaitFor(() => Grid(view).RowCount == 1);

        view.ClearFilters();
        await view.ViewModel.WhenSettledAsync();
        Assert.Equal(0, view.ViewModel.ContextEvents);
    }

    // ------------------------------------------------------------------ shortcuts and focus

    [AvaloniaFact]
    public async Task The_shortcuts_act_on_the_log_in_front()
    {
        var (window, view) = await Open(WriteStructuredLog());

        Press(window, Key.L, RawInputModifiers.Control);
        Assert.True(QueryText(view).IsFocused);
        Press(window, Key.E, RawInputModifiers.Control);
        Assert.Equal(1, Grid(view).ActiveIndex); // the first warning
        Press(window, Key.E, RawInputModifiers.Control);
        Press(window, Key.E, RawInputModifiers.Control | RawInputModifiers.Shift);
        Assert.Equal(1, Grid(view).ActiveIndex);
        Press(window, Key.T, RawInputModifiers.Control);
        Assert.True(view.ViewModel.IsFollowing);
        Press(window, Key.P, RawInputModifiers.Control | RawInputModifiers.Shift);
        Assert.True(view.ViewModel.IsPaused);
        Press(window, Key.T, RawInputModifiers.Control);
        Assert.False(view.ViewModel.IsFollowing);
    }

    [AvaloniaFact]
    public async Task When_the_tail_stops_the_focus_moves_from_Pause_to_Tail()
    {
        var (window, view) = await Open(WriteStructuredLog());
        Press(window, Key.T, RawInputModifiers.Control);
        var pause = Part<ToggleButton>(view, "PauseButton");
        Assert.True(pause.IsEffectivelyVisible);
        Assert.False(Part<Button>(view, "RefreshButton").IsEffectivelyVisible);
        pause.Focus(NavigationMethod.Tab);

        Press(window, Key.T, RawInputModifiers.Control);

        Assert.True(Part<ToggleButton>(view, "TailButton").IsFocused);
    }

    [AvaloniaFact]
    public async Task Tab_goes_through_the_view_from_the_query_to_the_details()
    {
        var (window, view) = await Open(WriteStructuredLog());
        Press(window, Key.L, RawInputModifiers.Control);
        var names = new List<string?>();
        for (var i = 0; i < 40 && names.LastOrDefault() != "Raw text"; i++)
        {
            names.Add(FocusedName(window));
            Press(window, Key.Tab);
        }

        string[] expected =
        [
            "Filter query", "Filter syntax help", "Tail", "Refresh", "Verbose", "Debug", "Information", "Warning", "Error", "Fatal", "Minimum level",
            "Time window", "Saved filters", "Hide details", "Width of the Time column", "Width of the Context column", "Log events", "Message",
        ];
        var next = 0;
        foreach (var name in names)
        {
            if (next < expected.Length && name?.StartsWith(expected[next], StringComparison.Ordinal) == true)
            {
                next++;
            }
        }

        Assert.True(next == expected.Length, $"Missing {(next < expected.Length ? expected[next] : "")} in: {string.Join(" | ", names)}");
        Assert.NotNull(window.FocusManager.GetFocusedElement());
        Assert.NotNull(view);
    }

    // ------------------------------------------------------------------ row menu, clipboard

    [AvaloniaFact]
    public async Task The_row_menu_opens_at_the_row_and_filters()
    {
        var (window, view) = await Open(WriteStructuredLog());
        var menu = (MenuFlyout)Grid(view).ContextFlyout!;
        var rows = Grid(view).VisibleRows().ToList();

        window.MouseDown(Centre(rows[1], window), MouseButton.Right);
        window.MouseUp(Centre(rows[1], window), MouseButton.Right);
        Dispatcher.UIThread.RunJobs();
        Assert.True(menu.IsOpen);
        Render(TopLevel.GetTopLevel((Visual)menu.Items[0]!)!, "row-menu");
        Item("Show only this level").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        menu.Hide();
        await view.ViewModel.WhenSettledAsync();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(4, Grid(view).RowCount);
        Assert.True(Grid(view).IsFocused);

        Press(window, Key.Apps);
        Assert.True(menu.IsOpen);

        Item("Hide events like this one").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        menu.Hide();
        await view.ViewModel.WhenSettledAsync();
        Assert.True(view.ViewModel.HasHiddenGroups);

        MenuItem Item(string text) => menu.Items.OfType<MenuItem>().Single(i => i.Header as string == text);
    }

    [AvaloniaFact]
    public async Task The_copy_keys_copy_the_selection()
    {
        var (window, view) = await Open(WriteStructuredLog());
        Press(window, Key.Down, RawInputModifiers.Shift);

        Press(window, Key.C, RawInputModifiers.Control);
        Assert.Equal(view.ViewModel.BuildCopyText(view.ViewModel.Events.Take(2), raw: false), await window.Clipboard!.TryGetTextAsync());

        Press(window, Key.C, RawInputModifiers.Control | RawInputModifiers.Shift);
        Assert.Equal(view.ViewModel.BuildCopyText(view.ViewModel.Events.Take(2), raw: true), await window.Clipboard!.TryGetTextAsync());

        var markdown = ((MenuFlyout)Grid(view).ContextFlyout!).Items.OfType<MenuItem>().Single(i => i.Header as string == "Copy as Markdown table");
        markdown.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        var expected = await view.ViewModel.BuildMarkdownAsync(view.ViewModel.Events.Take(2).ToList());
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.Equal(expected, await window.Clipboard!.TryGetTextAsync());
    }

    // ------------------------------------------------------------------ tail

    [AvaloniaFact]
    public async Task New_events_while_scrolled_away_are_offered_by_a_button()
    {
        var path = WriteLog("tail.log", 200);
        var (window, view) = await Open(path);
        Press(window, Key.T, RawInputModifiers.Control);
        await WaitFor(() => view.ViewModel.IsFollowing);
        Press(window, Key.Home);

        await File.AppendAllLinesAsync(path, ["2026-11-13 10:20:00.000 +00:00 [ERR] New one"], TestContext.Current.CancellationToken);
        await WaitFor(() => view.ViewModel.HasPendingNewEvents);
        Dispatcher.UIThread.RunJobs();
        Render(window, "log-new-events");
        var button = Part<Button>(view, "NewEventsButton");
        Assert.Equal(view.ViewModel.PendingNewEventsLabel, AutomationProperties.GetName(button));

        Click(window, button);
        Assert.Equal("New one", Grid(view).VisibleRows().Last().MessageText);
        Assert.True(Grid(view).IsFocused);
        Assert.False(button.IsEffectivelyVisible);
    }

    // ------------------------------------------------------------------ helpers

    private static async Task Type(Window window, string text)
    {
        Press(window, Key.L, RawInputModifiers.Control);
        Press(window, Key.End);
        window.KeyTextInput(text);
        await Task.Yield();
        Dispatcher.UIThread.RunJobs();
    }

    private static TextBox QueryText(LogView view) => Part<TextBox>(Part<QueryBox>(view, "Query"), "Box");

    private static Popup Suggestions(LogView view) => Part<QueryBox>(view, "Query").FindControl<Popup>("SuggestionPopup")!;

    private static ToggleButton LevelButton(LogView view, string label)
        => view.GetVisualDescendants().OfType<ToggleButton>().Single(b => b.Classes.Contains("level") && ((LogLens.ViewModels.LevelToggle)b.DataContext!).Label == label);

    private static List<Button> RemoveButtons(LogView view)
        => [.. Part<NoMatchesView>(view, "NoMatches").GetVisualDescendants().OfType<Button>().Where(b => b.Content as string == "Remove")];

    private static string? FocusedName(Window window) => window.FocusManager.GetFocusedElement() is Control control ? AutomationProperties.GetName(control) ?? control.Name : null;
}
