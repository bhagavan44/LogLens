using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LogLens.Core.Settings;
using LogLens.Core.State;
using LogLens.Desktop.Views;

namespace LogLens.Desktop.Tests;

/// <summary>The tab strip (FR-O2), used with the mouse and the keyboard, and the session it leaves behind (FR-P3).</summary>
public sealed class LogTabsTests : LogViewTest
{
    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public async Task Each_log_has_a_tab_and_a_click_brings_it_to_the_front(ThemePreference theme)
    {
        var window = await OpenAll(theme, "api_server.log", "orders.log", "web.log");
        ViewModel.Tabs[1].IsFollowing = true;
        ViewModel.Tabs[0].IsFollowing = true;
        ViewModel.Tabs[0].IsPaused = true;
        await ViewModel.OpenMergedAsync([PathOf("orders.log"), PathOf("web.log")]);
        await WaitFor(() => ViewModel.Tabs.Count == 4 && ViewModel.Tabs[1].TailTone == ViewModels.TailTone.Live);
        Render(window, $"tabs-{theme}");

        Assert.Equal(["api_server.log", "orders.log", "web.log", ViewModel.Tabs[3].Document.FileName], Tabs(window).Select(t => t.Content));
        Assert.True(Tabs(window)[3].IsSelected);
        Assert.StartsWith("Merged view: ", AutomationProperties.GetName(Tabs(window)[3]), StringComparison.Ordinal);
        Assert.Equal($"{PathOf("orders.log")}\n● Live", ToolTip.GetTip(Tabs(window)[1]));
        Assert.Equal(PathOf("web.log"), ToolTip.GetTip(Tabs(window)[2]));
        Assert.Equal(AutomationControlType.TabItem, ControlAutomationPeer.CreatePeerForElement(Tabs(window)[0]).GetAutomationControlType());

        Click(window, Tabs(window)[1]);

        Assert.Same(ViewModel.Tabs[1], ViewModel.CurrentLog);
        Assert.Same(ViewModel.Tabs[1], View(window).ViewModel);
        Assert.True(Grid(View(window)).IsFocused);
        Assert.Equal("orders.log — LogLens", window.Title);
    }

    [AvaloniaFact]
    public async Task The_close_button_and_the_middle_button_close_a_tab_and_free_its_view()
    {
        var window = await OpenAll(ThemePreference.Light, "a.log", "b.log", "c.log");
        var log = ViewModel.Tabs[2];
        log.IsFollowing = true;
        await WaitFor(() => log.TailTone == ViewModels.TailTone.Live);

        Click(window, Part<Button>(Tabs(window)[2], "PART_Close"));
        Assert.Equal(["a.log", "b.log"], Names(window));
        Assert.Equal("b.log", ViewModel.CurrentLog!.Document.FileName);
        var events = log.Document.Events.Count;
        File.AppendAllLines(PathOf("c.log"), ["2026-11-13 10:16:00.000 +00:00 [INF] After the tab was closed"]);

        // Released elsewhere it is no click; and the tab in front stays there.
        var (first, second) = (Centre(Tabs(window)[0], window), Centre(Tabs(window)[1], window));
        window.MouseDown(first, MouseButton.Middle);
        window.MouseUp(second, MouseButton.Middle);
        Assert.Equal(2, ViewModel.Tabs.Count);
        window.MouseDown(first, MouseButton.Middle);
        Assert.Equal("b.log", ViewModel.CurrentLog!.Document.FileName);
        window.MouseUp(first, MouseButton.Middle);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["b.log"], Names(window));

        await Task.Delay(700, TestContext.Current.CancellationToken); // longer than the tail waits between two looks
        Assert.Equal(events, log.Document.Events.Count);

        Press(window, Key.W, RawInputModifiers.Control);
        Assert.Empty(ViewModel.Tabs);
        Assert.False(Part<LogTabs>(window, "Tabs").IsVisible);
        Assert.True(Part<Button>(window, "OpenButton").IsFocused);
    }

    [AvaloniaFact]
    public async Task A_closed_tab_leaves_no_view_behind()
    {
        var window = await OpenAll(ThemePreference.Light, "a.log", "b.log");
        var view = CloseAndForget(window);

        for (var i = 0; i < 20 && view.IsAlive; i++)
        {
            Render(window);
            await Task.Delay(20, TestContext.Current.CancellationToken);
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.False(view.IsAlive);

        WeakReference CloseAndForget(MainWindow from)
        {
            var closing = new WeakReference(View(from));
            ViewModel.CloseTab(ViewModel.CurrentLog!);
            return closing;
        }
    }

    [AvaloniaFact]
    public async Task The_menu_of_a_tab_closes_the_others()
    {
        var window = await OpenAll(ThemePreference.Light, "a.log", "b.log", "c.log");
        var menu = Assert.IsType<MenuFlyout>(Tabs(window)[1].ContextFlyout);
        var at = Centre(Tabs(window)[1], window);
        window.MouseDown(at, MouseButton.Right);
        window.MouseUp(at, MouseButton.Right);
        Render(window, "tab-menu");
        Assert.True(menu.IsOpen);

        var item = (MenuItem)menu.Items[1]!;
        item.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        menu.Hide();

        Assert.Equal(["b.log"], Names(window));
        menu.ShowAt(Tabs(window)[0]);
        Assert.False(item.IsEnabled);
        menu.Hide();
    }

    [AvaloniaFact]
    public async Task Dragging_a_tab_moves_it_and_the_session_remembers_the_order()
    {
        var window = await OpenAll(ThemePreference.Light, "a.log", "a_much_longer_name.log", "c.log");
        var from = Centre(Tabs(window)[0], window);
        var to = Centre(Tabs(window)[2], window);

        window.MouseDown(from, MouseButton.Left);
        Assert.Equal("a.log", ViewModel.CurrentLog!.Document.FileName);
        for (var x = from.X; x <= to.X + 40; x += 5)
        {
            window.MouseMove(new Point(x, from.Y), RawInputModifiers.LeftMouseButton);
        }

        Render(window, "tabs-dragged");
        window.MouseUp(new Point(to.X + 40, from.Y), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["a_much_longer_name.log", "c.log", "a.log"], Names(window));
        Assert.Equal("a.log", ViewModel.CurrentLog!.Document.FileName);
        Assert.True(Tabs(window)[2].IsSelected);
        Assert.Equal(Names(window), Service<IStateStore>().Load().Session.Tabs.Select(t => Path.GetFileName(t.Path)));

        window.MouseMove(from); // the button is up: nothing moves any more
        Assert.Equal("a.log", Names(window)[2]);
    }

    [AvaloniaFact]
    public async Task The_arrow_keys_go_through_the_tabs_and_the_focus_stays_in_the_strip()
    {
        var window = await OpenAll(ThemePreference.Light, "a.log", "b.log", "c.log");
        Tabs(window)[2].Focus(NavigationMethod.Tab);

        Press(window, Key.Left);
        Assert.Equal("b.log", ViewModel.CurrentLog!.Document.FileName);
        Press(window, Key.Left);
        Assert.Equal("a.log", ViewModel.CurrentLog!.Document.FileName);
        Assert.True(Tabs(window)[0].IsFocused);
        Render(window, "tabs-focused");

        Press(window, Key.Tab, RawInputModifiers.Control);
        Assert.Equal("b.log", ViewModel.CurrentLog!.Document.FileName);
        Assert.True(Tabs(window)[1].IsFocused);
    }

    [AvaloniaFact]
    public async Task Tabs_that_do_not_fit_scroll_and_the_one_in_front_is_in_sight()
    {
        var window = await OpenAll(ThemePreference.Light, [.. Enumerable.Range(1, 16).Select(i => $"service-{i:00}-2026-11-13.log")]);
        Dispatcher.UIThread.RunJobs();
        Render(window, "tabs-many");
        Assert.True(Part<RepeatButton>(window, "ScrollLeftButton").IsEnabled);
        Assert.False(Part<RepeatButton>(window, "ScrollRightButton").IsEnabled);
        Assert.True(InSight(15));
        Assert.True(Centre(Part<Button>(window, "AddButton"), window).X < window.ClientSize.Width);

        Press(window, Key.Tab, RawInputModifiers.Control); // round to the first
        Assert.True(InSight(0));

        window.MouseWheel(Centre(Tabs(window)[0], window), new Vector(0, -3));
        Dispatcher.UIThread.RunJobs();
        Assert.False(InSight(0));

        ViewModel.CloseOthers(ViewModel.CurrentLog!);
        Dispatcher.UIThread.RunJobs();
        Assert.False(Part<RepeatButton>(window, "ScrollLeftButton").IsVisible);
        Assert.True(InSight(0));

        bool InSight(int index)
        {
            var tab = Tabs(window)[index];
            var strip = Part<ScrollViewer>(Part<LogTabs>(window, "Tabs"), "Scroller");
            var left = tab.TranslatePoint(default, strip)!.Value.X;
            return left >= -0.5 && left + tab.Bounds.Width <= strip.Bounds.Width + 0.5;
        }
    }

    [AvaloniaFact]
    public async Task A_restored_session_has_its_tabs_merged_views_tail_and_the_one_in_front()
    {
        foreach (var name in new[] { "a.log", "b.log", "c.log" })
        {
            WriteLog(name);
        }

        Service<SessionService>().Save(new SessionState
        {
            Selected = 1,
            Tabs =
            [
                new SessionTab { Path = PathOf("c.log"), Follow = true },
                new SessionTab { MergedFiles = [PathOf("a.log"), PathOf("b.log")] },
                new SessionTab { Path = PathOf("gone.log") },
                new SessionTab { Path = PathOf("a.log") },
            ],
        });

        var window = ShowMainWindow();
        await ViewModel.RestoreSessionAsync();
        Render(window, "session-restored");

        Assert.Equal(["c.log", ViewModel.Tabs[1].Document.FileName, "a.log"], Names(window));
        Assert.Equal([true, false, false], ViewModel.Tabs.Select(t => t.IsFollowing));
        Assert.True(View(window).ViewModel.IsMerged);
        Assert.Equal(6, Grid(View(window)).RowCount);
        Assert.True(Tabs(window)[1].IsSelected);

        File.AppendAllLines(PathOf("c.log"), ["2026-11-13 10:16:00.000 +00:00 [INF] Written later"]);
        await WaitFor(() => ViewModel.Tabs[0].Document.Events.Count == 4);
    }

    private string PathOf(string name) => Path.Combine(Folder, name);

    private async Task<MainWindow> OpenAll(ThemePreference theme, params string[] names)
    {
        var window = ShowMainWindow(theme);
        await ViewModel.OpenAsync([.. names.Select(n => WriteLog(n))]);
        await WaitFor(() => ViewModel.Tabs.Count == names.Length && ViewModel.Tabs.All(t => !t.IsLoading));
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static List<LogTab> Tabs(MainWindow window) => [.. Part<TabStrip>(window, "Strip").Items.OfType<LogTab>()];

    private static List<string?> Names(MainWindow window) => [.. Tabs(window).Select(t => t.Content as string)];
}
