using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using LogLens.Core.Models;
using LogLens.Core.Settings;
using LogLens.Desktop.Views;

namespace LogLens.Desktop.Tests;

/// <summary>The timeline above the list (FR-N2).</summary>
public class TimelineTests : LogViewTest
{
    private static readonly DateTime Start = new(2026, 11, 13, 10, 15, 0);

    /// <summary>One event a minute for an hour: the bars are half a minute or more each.</summary>
    private string WriteHour()
    {
        var path = Path.Combine(Folder, "hour.log");
        File.WriteAllLines(path, Enumerable.Range(0, 61).Select(i => Line(Start.AddMinutes(i), i)));
        return path;
    }

    private static string Line(DateTime time, int i)
        => string.Create(CultureInfo.InvariantCulture, $"{time:yyyy-MM-dd HH:mm:ss}.000 +00:00 [{(i % 10 == 0 ? "ERR" : i % 7 == 0 ? "WRN" : "INF")}] Order {i} shipped");

    private static TimelineChart Chart(LogView view) => Part<TimelineChart>(view, "Chart");

    private async Task<(MainWindow Window, LogView View, TimelineChart Chart)> OpenHour(ThemePreference theme = ThemePreference.Light)
    {
        var (window, view) = await Open(WriteHour(), theme);
        await view.ViewModel.WhenSettledAsync();
        Dispatcher.UIThread.RunJobs();
        return (window, view, Chart(view));
    }

    private static Point At(TimelineChart chart, Window window, double part) => chart.TranslatePoint(new Point(chart.Bounds.Width * part, 20), window)!.Value;

    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public async Task A_drag_shows_only_that_time_range(ThemePreference theme)
    {
        var (window, view, chart) = await OpenHour(theme);
        Render(window, $"timeline-{theme}");

        window.MouseMove(At(chart, window, 0.25));
        window.MouseDown(At(chart, window, 0.25), MouseButton.Left);
        window.MouseMove(At(chart, window, 0.4));
        window.MouseMove(At(chart, window, 0.5));
        Assert.True(view.ViewModel.TimeWindow.IsOpen); // not before the button is let go
        Render(window, $"timeline-drag-{theme}");
        window.MouseUp(At(chart, window, 0.5), MouseButton.Left);
        await view.ViewModel.WhenSettledAsync();

        Assert.Equal(Start.AddMinutes(15), view.ViewModel.TimeWindow.From!.Value, TimeSpan.FromMinutes(1));
        Assert.Equal(Start.AddMinutes(30), view.ViewModel.TimeWindow.To!.Value, TimeSpan.FromMinutes(1));
        Assert.InRange(view.ViewModel.Events.Count, 14, 17);
        Assert.Equal(61, chart.Data.Totals.Sum()); // the bars outside stay, to pick another range
        window.MouseMove(new Point(5, 5));
        Render(window, $"timeline-range-{theme}");

        Click(window, Part<HyperlinkButton>(view, "ClearButton"));
        await view.ViewModel.WhenSettledAsync();
        Assert.True(view.ViewModel.TimeWindow.IsOpen);
        Assert.Equal(61, view.ViewModel.Events.Count);
        Assert.True(chart.IsFocused);
    }

    [AvaloniaFact]
    public async Task A_click_shows_the_events_of_one_bar_and_its_tooltip_tells_them()
    {
        var (window, view, chart) = await OpenHour();
        var at = At(chart, window, 0.001);

        window.MouseMove(at);
        Assert.Contains("1 event", (string)ToolTip.GetTip(chart)!, StringComparison.Ordinal);
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        await view.ViewModel.WhenSettledAsync();

        Assert.Equal("Order 0 shipped", Assert.Single(view.ViewModel.Events).Message);
    }

    [AvaloniaFact]
    public async Task The_arrow_keys_and_Enter_pick_a_range_and_Escape_clears_it()
    {
        var (window, view, chart) = await OpenHour();
        chart.Focus(NavigationMethod.Tab);

        Press(window, Key.Home);
        Assert.Equal((0, 0), chart.ChosenBars);
        Press(window, Key.PageDown, RawInputModifiers.Shift);
        Press(window, Key.Right, RawInputModifiers.Shift);
        Assert.Equal((0, 11), chart.ChosenBars);
        Assert.EndsWith("Press Enter to show only this range.", AutomationProperties.GetItemStatus(chart), StringComparison.Ordinal);
        Render(window, "timeline-keyboard");

        Press(window, Key.Enter);
        await view.ViewModel.WhenSettledAsync();
        Assert.Equal(Start, view.ViewModel.TimeWindow.From);
        Assert.InRange(view.ViewModel.Events.Count, 2, 20);
        Assert.True(chart.IsFocused);

        Press(window, Key.Escape);
        await view.ViewModel.WhenSettledAsync();
        Assert.True(view.ViewModel.TimeWindow.IsOpen);
        Assert.Equal("Time range cleared", AutomationProperties.GetItemStatus(chart));
    }

    [AvaloniaFact]
    public async Task Escape_or_a_lost_pointer_gives_a_drag_up()
    {
        var (window, view, chart) = await OpenHour();
        IPointer? pointer = null;
        chart.AddHandler(InputElement.PointerMovedEvent, (_, e) => pointer = e.Pointer, handledEventsToo: true);

        window.MouseDown(At(chart, window, 0.25), MouseButton.Left);
        window.MouseMove(At(chart, window, 0.5));
        Press(window, Key.Escape);
        window.MouseUp(At(chart, window, 0.5), MouseButton.Left);
        Assert.True(view.ViewModel.TimeWindow.IsOpen);

        window.MouseDown(At(chart, window, 0.25), MouseButton.Left);
        window.MouseMove(At(chart, window, 0.5));
        pointer!.Capture(null);
        window.MouseUp(At(chart, window, 0.5), MouseButton.Left);
        Assert.True(view.ViewModel.TimeWindow.IsOpen);
    }

    [AvaloniaFact]
    public async Task New_events_keep_the_drag_the_range_and_the_chosen_bars()
    {
        var path = WriteHour();
        var (window, view) = await Open(path);
        await view.ViewModel.WhenSettledAsync();
        view.ViewModel.IsFollowing = true;
        var chart = Chart(view);
        chart.Focus(NavigationMethod.Tab);
        Press(window, Key.Home);
        Press(window, Key.PageDown);
        var (first, _) = chart.ChosenBars!.Value;
        var chosen = chart.Data.BucketStart(first);

        window.MouseDown(At(chart, window, 0.25), MouseButton.Left);
        window.MouseMove(At(chart, window, 0.5));
        await File.AppendAllLinesAsync(path, [Line(Start.AddMinutes(120), 1), Line(Start.AddMinutes(120), 2)], TestContext.Current.CancellationToken);
        await WaitFor(() => chart.Data.End > Start.AddMinutes(100));
        window.MouseUp(At(chart, window, 0.5), MouseButton.Left);
        await view.ViewModel.WhenSettledAsync();

        // What was under the pointer, not what the new bars have there.
        Assert.Equal(Start.AddMinutes(15), view.ViewModel.TimeWindow.From!.Value, TimeSpan.FromMinutes(1));
        Assert.Equal(Start.AddMinutes(30), view.ViewModel.TimeWindow.To!.Value, TimeSpan.FromMinutes(1));

        view.ViewModel.ClearTime();
        Press(window, Key.Home);
        Press(window, Key.PageDown);
        var before = chart.Data.BucketStart(chart.ChosenBars!.Value.First);
        Assert.NotEqual(chosen, before);
        await File.AppendAllLinesAsync(path, [Line(Start.AddMinutes(240), 1), Line(Start.AddMinutes(240), 2)], TestContext.Current.CancellationToken);
        await WaitFor(() => chart.Data.End > Start.AddMinutes(200));
        Dispatcher.UIThread.RunJobs();
        var bar = chart.ChosenBars!.Value.First;
        Assert.InRange(before, chart.Data.BucketStart(bar), chart.Data.BucketStart(bar + 1));
    }

    [AvaloniaFact]
    public async Task Without_a_time_there_is_a_text_and_nothing_to_pick()
    {
        var path = Path.Combine(Folder, "plain.log");
        await File.WriteAllLinesAsync(path, ["no time here", "nor here"], TestContext.Current.CancellationToken);
        var (window, view) = await Open(path);
        await view.ViewModel.WhenSettledAsync();
        Render(window, "timeline-empty");
        var chart = Chart(view);

        Assert.True(Part<TextBlock>(Part<TimelineStrip>(view, "Timeline"), "EmptyText").IsVisible);
        Click(window, chart);
        Press(window, Key.Right);
        Press(window, Key.Enter);
        Assert.True(view.ViewModel.TimeWindow.IsOpen);
        Assert.Null(chart.ChosenBars);
    }

    [AvaloniaFact]
    public async Task Events_of_one_instant_are_one_bar_that_can_be_picked()
    {
        var path = Path.Combine(Folder, "instant.log");
        await File.WriteAllLinesAsync(path, [Line(Start, 1), Line(Start, 2)], TestContext.Current.CancellationToken);
        var (window, view) = await Open(path);
        await view.ViewModel.WhenSettledAsync();
        var chart = Chart(view);
        Render(window, "timeline-instant");

        window.MouseDown(At(chart, window, 0.25), MouseButton.Left);
        window.MouseMove(At(chart, window, 0.5));
        window.MouseUp(At(chart, window, 0.5), MouseButton.Left);
        await view.ViewModel.WhenSettledAsync();

        Assert.False(view.ViewModel.TimeWindow.IsOpen);
        Assert.Equal(2, view.ViewModel.Events.Count);
    }

    [AvaloniaFact]
    public async Task The_colours_follow_the_theme()
    {
        var (window, view, chart) = await OpenHour();
        var bar = chart.TranslatePoint(new Point(chart.Layout.Left(0) + 1, chart.Layout.BarsBottom - 2), window)!.Value;
        Assert.Equal(Mark("Error", window), PixelAt(Render(window), (int)bar.X, (int)bar.Y));

        Settings.Update(s => s with { Theme = ThemePreference.Dark });
        Assert.Equal(Mark("Error", window), PixelAt(Render(window), (int)bar.X, (int)bar.Y));
        Assert.Equal(LogLevel.Error, chart.Data.WorstLevel(0));

        static Color Mark(string level, Window window)
            => Assert.IsAssignableFrom<ISolidColorBrush>(window.TryFindResource($"LevelMark{level}Brush", window.ActualThemeVariant, out var brush) ? brush : null).Color;
    }

    [AvaloniaFact]
    public async Task The_menu_hides_it_and_a_low_window_leaves_the_room_to_the_list()
    {
        var (window, view, _) = await OpenHour();
        var strip = Part<TimelineStrip>(view, "Timeline");
        var item = window.FindControl<MenuItem>("TimelineItem")!;
        Assert.True(strip.IsVisible);
        Assert.True(item.IsChecked);

        window.Height = window.MinHeight;
        Press(window, Key.F, RawInputModifiers.Control);
        Dispatcher.UIThread.RunJobs();
        Assert.False(strip.IsVisible);
        window.Height = 800;
        Dispatcher.UIThread.RunJobs();
        Assert.True(strip.IsVisible);

        item.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        Assert.False(strip.IsVisible);
        Assert.False(Settings.Current.ShowTimeline);
        Assert.False(item.IsChecked);
    }
}
