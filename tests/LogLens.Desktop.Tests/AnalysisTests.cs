using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LogLens.Core.Models;
using LogLens.Core.Settings;
using LogLens.Desktop.Views;
using LogLens.ViewModels;

namespace LogLens.Desktop.Tests;

/// <summary>The statistics (FR-X1, FR-X2) and the bookmarks (FR-N1) in the detail pane.</summary>
public class AnalysisTests : LogViewTest
{
    private static ActionList List(LogView view, string name) => Part<ActionList>(view, name);

    private static List<ListBoxItem> Rows(ActionList list) => [.. list.GetRealizedContainers().Cast<ListBoxItem>()];

    private static void Invoke(MainWindow window, string item) => window.FindControl<MenuItem>(item)!.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public async Task A_click_on_a_statistics_line_shows_only_its_events(ThemePreference theme)
    {
        var (window, view) = await Open(WriteStructuredLog(), theme);
        Click(window, Part<TabStripItem>(view, "StatisticsTab"));
        await view.ViewModel.WhenSettledAsync();
        Render(window, $"statistics-{theme}");

        Assert.True(window.FindControl<MenuItem>("StatisticsItem")!.IsChecked);
        Assert.False(Part<EventDetails>(view, "Details").IsVisible);
        var row = Assert.Single(Rows(List(view, "MessageList")));
        Assert.Equal("20 times: Order {n} -> shipped", AutomationProperties.GetName(row));

        Click(window, Assert.Single(Rows(List(view, "ExceptionList"))));
        await view.ViewModel.WhenSettledAsync();
        Assert.Equal(6, view.ViewModel.Events.Count);
        Assert.Equal(DetailView.Statistics, view.ViewModel.DetailView);
        Assert.Contains("6 events", Part<TextBlock>(view, "SummaryText").Text, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task New_numbers_leave_the_focus_on_its_message()
    {
        var path = Path.Combine(Folder, "stats.log");
        await File.WriteAllLinesAsync(path, ["2026-11-13 10:15:00.000 +00:00 [INF] alpha", "2026-11-13 10:15:00.000 +00:00 [INF] alpha", "2026-11-13 10:15:01.000 +00:00 [INF] beta"], TestContext.Current.CancellationToken);
        var (window, view) = await Open(path);
        Invoke(window, "StatisticsItem");
        await view.ViewModel.WhenSettledAsync();
        view.ViewModel.IsFollowing = true;
        var list = List(view, "MessageList");
        list.FocusRow(0);
        Press(window, Key.Down);
        Assert.Equal(1, list.FocusedRow);

        await File.AppendAllLinesAsync(path, Enumerable.Repeat("2026-11-13 10:15:02.000 +00:00 [INF] beta", 5), TestContext.Current.CancellationToken);
        await WaitFor(() => view.ViewModel.Statistics.TopMessages[0].Key == "beta");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(0, list.FocusedRow);

        Press(window, Key.Enter);
        await view.ViewModel.WhenSettledAsync();
        Assert.All(view.ViewModel.Events, e => Assert.Equal("beta", e.Message));
        view.ViewModel.IsFollowing = false;
    }

    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public async Task Bookmarks_and_their_notes_come_back_with_the_file(ThemePreference theme)
    {
        var path = WriteStructuredLog();
        var (window, view) = await Open(path, theme);
        Grid(view).RevealIndex(2);
        Press(window, Key.F2, RawInputModifiers.Control);
        Grid(view).RevealIndex(5);
        Press(window, Key.F2, RawInputModifiers.Control);
        Invoke(window, "BookmarksPanelItem");
        Dispatcher.UIThread.RunJobs();

        var list = List(view, "List");
        Assert.Equal(2, Rows(list).Count);
        var note = Rows(list)[0].GetVisualDescendants().OfType<TextBox>().Single();
        Click(window, note);
        window.KeyTextInput("why");
        Press(window, Key.Space); // for the field, not the row
        window.KeyTextInput(" here");
        Assert.True(note.IsFocused);
        Assert.Equal(5, Grid(view).ActiveIndex);
        Render(window, $"bookmarks-{theme}");

        // Closed with the cursor still in the note.
        ViewModel.CloseTab(view.ViewModel);
        await ViewModel.OpenAsync([path]);
        await WaitFor(() => ViewModel.CurrentLog is { HasBookmarks: true });
        Dispatcher.UIThread.RunJobs();
        Assert.Equal([3, 6], ViewModel.CurrentLog!.Bookmarks.Select(b => b.Event.Id + 1));
        Assert.StartsWith("why", ViewModel.CurrentLog.Bookmarks[0].Note, StringComparison.Ordinal);
        Assert.EndsWith("here", ViewModel.CurrentLog.Bookmarks[0].Note, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task Bookmarks_are_gone_to_and_removed()
    {
        var (window, view) = await Open(WriteStructuredLog());
        foreach (var index in new[] { 2, 5, 9 })
        {
            Grid(view).RevealIndex(index);
            view.ToggleBookmark();
        }

        Press(window, Key.F2);
        Assert.Equal(2, Grid(view).ActiveIndex); // round to the first
        Press(window, Key.F2);
        Assert.Equal(5, Grid(view).ActiveIndex);
        Press(window, Key.F2, RawInputModifiers.Shift);
        Assert.Equal(2, Grid(view).ActiveIndex);

        Click(window, Part<TabStripItem>(view, "BookmarksTab"));
        var list = List(view, "List");
        var row = Rows(list)[2];
        Click(window, row.GetVisualDescendants().OfType<TextBlock>().First());
        Assert.Equal(9, Grid(view).ActiveIndex);
        Assert.True(Grid(view).IsKeyboardFocusWithin);
        Assert.Equal(DetailView.Bookmarks, view.ViewModel.DetailView);

        Click(window, Rows(list)[0].GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("subtle")));
        Assert.Equal([6, 10], view.ViewModel.Bookmarks.Select(b => b.Event.Id + 1));
        Assert.Equal(0, list.FocusedRow);

        // Hidden by a filter, the row says so and stays.
        view.ViewModel.ShowOnlyLevel(LogLevel.Warning);
        await view.ViewModel.WhenSettledAsync();
        list.FocusRow(0);
        Press(window, Key.Enter);
        Assert.StartsWith("This event is hidden", Part<BookmarksView>(view, "Bookmarks").Hint, StringComparison.Ordinal);
        Render(window, "bookmarks-hidden");

        Invoke(window, "ClearBookmarksItem");
        Assert.Empty(view.ViewModel.Bookmarks);
        Assert.False(window.FindControl<MenuItem>("ClearBookmarksItem")!.IsEnabled);
        Render(window, "bookmarks-empty");
    }

    [AvaloniaFact]
    public async Task The_menu_shows_a_view_of_a_hidden_pane()
    {
        var (window, view) = await Open(WriteStructuredLog());
        view.ToggleDetailPane();
        Assert.True(view.ViewModel.DetailPaneHidden);

        Invoke(window, "BookmarksPanelItem");
        Assert.False(view.ViewModel.DetailPaneHidden);
        Assert.True(window.FindControl<MenuItem>("BookmarksPanelItem")!.IsChecked);
        Assert.True(Part<TabStripItem>(view, "BookmarksTab").IsSelected);

        Invoke(window, "BookmarksPanelItem");
        Assert.Equal(DetailView.Event, view.ViewModel.DetailView);
    }
}
