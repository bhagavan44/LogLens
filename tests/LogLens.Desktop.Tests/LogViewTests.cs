using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LogLens.Core.Collections;
using LogLens.Core.Models;
using LogLens.Core.Settings;
using LogLens.Desktop.Services;
using LogLens.Desktop.Views;

namespace LogLens.Desktop.Tests;

/// <summary>A log opened in the main window: the grid with its column headers (FR-G1, FR-G3, FR-G5, FR-G6).</summary>
public sealed class LogViewTests : UiTest
{
    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public async Task A_structured_log_is_shown_with_every_level(ThemePreference theme)
    {
        var (window, view) = await Open(WriteStructuredLog(), theme);

        Render(window, $"log-structured-{theme}");

        var rows = Grid(view).VisibleRows().ToList();
        Assert.Equal(["Orders.Api", "Orders.Payment"], rows.Take(2).Select(r => r.ContextText));
        Assert.Equal("Order 1 -> shipped", rows[0].MessageText);
        Assert.Equal("10:15:01.000", rows[0].TimeText);
        Assert.Equal("13 Nov 2026", Header(view, "TimeHeaderText").Text);
        Assert.Equal("Time, 13 Nov 2026", AutomationProperties.GetName(Header(view, "TimeHeaderText")));
        Assert.Same(rows[0].Event, view.ViewModel.SelectedEvent);
        Assert.True(Grid(view).IsFocused);
    }

    [AvaloniaFact]
    public async Task The_labels_stand_over_their_cells_with_and_without_a_scroll_bar()
    {
        var (window, view) = await Open(WriteStructuredLog());
        Check();

        window.Height = 300;
        Settings.Update(s => s with { FontSize = 18 });
        Dispatcher.UIThread.RunJobs();
        Assert.True(Grid(view).ScrollBarWidth > 0);
        Check();

        void Check()
        {
            var grid = Grid(view);
            var cells = GridColumns.For(grid.Metrics, grid.RowsWidth);
            Assert.Equal(cells.Time.X, X("TimeHeaderText"), 1.0);
            Assert.Equal(cells.Level.X, X("LevelHeaderText"), 1.0);
            Assert.Equal(cells.Context.X, X("ContextHeaderText"), 1.0);
            Assert.Equal(cells.Message.X, X("MessageHeaderText"), 1.0);
        }

        double X(string name) => Header(view, name).TranslatePoint(default, view)!.Value.X;
    }

    [AvaloniaFact]
    public async Task Dragging_a_header_edge_resizes_the_column_and_saves_it_at_the_end()
    {
        var (window, view) = await Open(WriteStructuredLog());
        var grip = Grip(view, "TimeGrip");
        var width = Grid(view).Metrics.TimeColumnWidth;
        var from = Centre(grip, window);

        window.MouseDown(from, MouseButton.Left);
        window.MouseMove(from + new Point(25, 0));
        window.MouseMove(from + new Point(50, 200)); // off the header: the grip has the pointer
        Assert.Equal(width + 50, Grid(view).Metrics.TimeColumnWidth);
        Assert.Null(Settings.Current.Columns.TimeWidth);

        window.MouseUp(from + new Point(50, 200), MouseButton.Left);
        Assert.Equal(width + 50, Settings.Current.Columns.TimeWidth);

        window.MouseMove(from);
        Assert.Equal(width + 50, Grid(view).Metrics.TimeColumnWidth);
    }

    [AvaloniaFact]
    public async Task Double_clicking_a_header_edge_resets_the_column()
    {
        Settings.Update(s => s with { Columns = s.Columns with { TimeWidth = 250, ContextWidth = 300 } });
        var (window, view) = await Open(WriteStructuredLog());
        var at = Centre(Grip(view, "TimeGrip"), window);

        for (var i = 0; i < 2; i++)
        {
            window.MouseDown(at, MouseButton.Left);
            window.MouseUp(at, MouseButton.Left);
        }

        Assert.Null(Settings.Current.Columns.TimeWidth);
        Assert.Equal(300, Settings.Current.Columns.ContextWidth);
    }

    [AvaloniaFact]
    public async Task The_arrow_keys_resize_a_column_and_Home_resets_it()
    {
        var (window, view) = await Open(WriteStructuredLog());
        var width = Grid(view).Metrics.ContextColumnWidth;
        Grip(view, "ContextGrip").Focus();

        Press(window, Key.Right);
        Press(window, Key.Right);
        Press(window, Key.Left);
        Assert.Equal(width + 8, Settings.Current.Columns.ContextWidth);
        Assert.Equal(width + 8, Grid(view).Metrics.ContextColumnWidth);

        Press(window, Key.Home);
        Assert.Null(Settings.Current.Columns.ContextWidth);
        Assert.Equal(width, Grid(view).Metrics.ContextColumnWidth);
    }

    [AvaloniaFact]
    public async Task The_source_column_of_a_merged_view_grows_to_the_left()
    {
        var window = ShowMainWindow();
        await ViewModel.OpenMergedAsync([WriteLog("a.log"), WriteLog("b.log")]);
        await WaitFor(() => ViewModel.CurrentLog?.IsMerged == true);
        Dispatcher.UIThread.RunJobs();
        var view = View(window);
        var width = Grid(view).Metrics.SourceColumnWidth;
        Assert.True(width > 0);
        Assert.Equal("a.log", Grid(view).VisibleRows().First().SourceText);
        Render(window, "log-merged");
        var source = Header(view, "SourceHeaderText").TranslatePoint(default, view)!.Value.X;
        Assert.Equal(GridColumns.For(Grid(view).Metrics, Grid(view).RowsWidth).Source.X, source, 1.0);

        Grip(view, "SourceGrip").Focus();
        Press(window, Key.Left);
        Assert.Equal(width + 8, Settings.Current.Columns.SourceWidth);
    }

    [AvaloniaFact]
    public async Task The_header_menu_hides_and_shows_columns()
    {
        var (window, view) = await Open(WriteStructuredLog());
        var menu = (MenuFlyout)view.FindControl<Border>("Header")!.ContextFlyout!;
        window.MouseDown(Centre(Header(view, "MessageHeaderText"), window), MouseButton.Right);
        window.MouseUp(Centre(Header(view, "MessageHeaderText"), window), MouseButton.Right);
        Assert.True(menu.IsOpen);
        var items = menu.Items.OfType<MenuItem>().ToList();
        Assert.Equal([true, true, true, true], items.Take(4).Select(i => i.IsChecked));
        Assert.Equal([true, true, true, false], items.Take(4).Select(i => i.IsEnabled)); // no Source column outside a merged view

        items[1].IsChecked = false;
        items[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

        Assert.False(Settings.Current.Columns.ShowLevel);
        Assert.True(Settings.Current.Columns.ShowTime);
        Assert.Equal(0, Grid(view).Metrics.LevelColumnWidth);
        Assert.False(Header(view, "LevelHeaderText").IsVisible);

        Settings.Update(s => s with { Columns = s.Columns with { TimeWidth = 300 } });
        items[4].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Assert.Null(Settings.Current.Columns.TimeWidth);
        Assert.False(Settings.Current.Columns.ShowLevel);
    }

    [AvaloniaFact]
    public async Task Newest_first_turns_the_list_round_and_keeps_the_selected_event()
    {
        var (window, view) = await Open(WriteLog("a.log", 500));
        Grid(view).RevealIndex(10);
        var selected = view.ViewModel.SelectedEvent;

        Settings.Update(s => s with { NewestFirst = true });
        await WaitFor(() => Grid(view).NewestFirst);
        Render(window, "log-newest-first");

        Assert.Same(selected, view.ViewModel.SelectedEvent);
        Assert.Equal(489, Grid(view).ActiveIndex);
        Assert.EndsWith("↓", Header(view, "TimeHeaderText").Text, StringComparison.Ordinal);
        Grid(view).ScrollToEnd();
        Assert.Equal("Order 500 shipped", Grid(view).VisibleRows().First().MessageText);
    }

    [AvaloniaFact]
    public async Task The_relative_time_modes_are_named_in_the_header()
    {
        var (_, view) = await Open(WriteLog("a.log"));

        view.TimeMode = TimeColumnMode.SincePrevious;

        Assert.Equal("Since previous", Header(view, "TimeHeaderText").Text);
        Assert.Null(ToolTip.GetTip(Header(view, "TimeHeaderText")));
        Assert.Equal(["2026-11-13 10:15:01.000", "+1.000 s"], Grid(view).VisibleRows().Take(2).Select(r => r.TimeText));
    }

    [AvaloniaFact]
    public async Task Each_tab_keeps_its_place_and_catches_up_with_the_settings()
    {
        var (window, first) = await Open(WriteLog("a.log", 500));
        Grid(first).RevealIndex(300);
        var top = Grid(first).FirstRow;
        await ViewModel.OpenAsync([WriteLog("b.log")]);
        Dispatcher.UIThread.RunJobs();
        Assert.NotSame(first, View(window));

        Settings.Update(s => s with { Theme = ThemePreference.Dark });
        ViewModel.CurrentLog = first.ViewModel;
        Render(window, "log-back");

        Assert.Same(first, View(window));
        Assert.Equal((300, top), (Grid(first).ActiveIndex, Grid(first).FirstRow));

        ViewModel.CloseTab(first.ViewModel);
        ViewModel.CloseTab(ViewModel.CurrentLog!);
        Assert.Null(window.FindControl<ContentControl>("LogHost")!.Content);
    }

    [AvaloniaFact]
    public async Task Find_highlights_and_bookmarks_show_in_the_rows()
    {
        var (window, view) = await Open(WriteLog("a.log"));

        view.ViewModel.ToggleBookmark(view.ViewModel.Events[1]);
        view.ViewModel.FindBarVisible = true;
        view.ViewModel.SearchText = "shipped";
        await WaitFor(() => Grid(view).Highlighter?.Invoke("Order 1 shipped") is { Count: 1 });
        Render(window, "log-find");

        Assert.Equal([false, true, false], Grid(view).VisibleRows().Select(r => r.IsBookmarked));
    }

    [AvaloniaFact]
    public async Task A_growing_file_is_followed_at_the_end_only()
    {
        var path = WriteLog("a.log", 100);
        Settings.Update(s => s with { TailByDefault = true });
        var (_, view) = await Open(path);
        Assert.False(view.ViewModel.FollowLatest);

        Append(101);
        await WaitFor(() => Grid(view).RowCount == 101);
        Assert.Equal(0, Grid(view).FirstRow);

        Grid(view).ScrollToEnd();
        Assert.True(view.ViewModel.FollowLatest);
        Append(102);
        await WaitFor(() => Grid(view).RowCount == 102);
        await WaitFor(() => Grid(view).IsAtEnd);

        void Append(int i) => File.AppendAllText(path, $"2026-11-13 10:17:00.000 +00:00 [INF] Order {i} shipped{Environment.NewLine}");
    }

    [AvaloniaFact]
    public async Task Text_is_shaped_with_the_regular_face_and_without_replaced_characters()
    {
        var (window, _) = await Open(WriteLog("a.log"));
        foreach (var text in window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.FontWeight == FontWeight.Normal && !string.IsNullOrEmpty(t.Text)))
        {
            Assert.All(Runs(text.TextLayout), r => Assert.Equal(FontWeight.Normal, r.GlyphRun.GlyphTypeface.Weight));
        }

        // Inter's contextual alternates draw these as an arrow and a multiplication sign.
        Assert.Equal(Glyphs("-", ">"), Glyphs("->"));
        Assert.Equal(Glyphs("2", "x", "3"), Glyphs("2x3"));

        static List<ushort> Glyphs(params string[] parts)
            => [.. parts.SelectMany(p =>
            {
                using var layout = new TextLayout(p, new Typeface(AppFonts.TextFont(null)), 12, Brushes.Black, fontFeatures: AppFonts.Verbatim);
                return Runs(layout).SelectMany(r => r.GlyphRun.GlyphInfos.Select(g => g.GlyphIndex)).ToList();
            })];

        static IEnumerable<ShapedTextRun> Runs(TextLayout layout) => layout.TextLines.SelectMany(l => l.TextRuns).OfType<ShapedTextRun>();
    }

    private async Task<(MainWindow Window, LogView View)> Open(string path, ThemePreference theme = ThemePreference.Light)
    {
        var window = ShowMainWindow(theme);
        await ViewModel.OpenAsync([path]);
        await WaitFor(() => ViewModel.CurrentLog is { IsLoading: false } or { IsFollowing: true });
        Dispatcher.UIThread.RunJobs();
        return (window, View(window));
    }

    /// <summary>An event of every level, with a context and a few exceptions.</summary>
    private string WriteStructuredLog()
    {
        string[] levels = ["Information", "Warning", "Error", "Fatal", "Debug", "Verbose"];
        var path = Path.Combine(Folder, "orders.clef");
        File.WriteAllLines(path, Enumerable.Range(1, 20).Select(i =>
        {
            var level = levels[(i - 1) % levels.Length];
            var context = i % 2 == 1 ? "Orders.Api" : "Orders.Payment";
            var exception = level is "Error" or "Fatal" ? ",\"@x\":\"System.InvalidOperationException: Declined\"" : string.Empty;
            return $"{{\"@t\":\"2026-11-13T10:15:{i:00}.000Z\",\"@l\":\"{level}\",\"@m\":\"Order {i} -> shipped\",\"SourceContext\":\"{context}\"{exception}}}";
        }));
        return path;
    }

    private static LogView View(MainWindow window) => Assert.IsType<LogView>(window.FindControl<ContentControl>("LogHost")!.Content);

    private static LogGrid Grid(LogView view) => view.FindControl<LogGrid>("EventGrid")!;

    private static ColumnGrip Grip(LogView view, string name) => view.FindControl<ColumnGrip>(name)!;

    private static TextBlock Header(LogView view, string name) => view.FindControl<TextBlock>(name)!;

    private static Point Centre(Control control, Window window)
        => control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;

    private static void Press(Window window, Key key)
    {
        window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
    }
}
