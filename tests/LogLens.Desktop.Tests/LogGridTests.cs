using System.Collections;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LogLens.Core.Collections;
using LogLens.Core.Models;
using LogLens.Core.Settings;
using LogLens.Desktop.Services;
using LogLens.Desktop.Views;

namespace LogLens.Desktop.Tests;

/// <summary>The grid by itself (FR-G1 … FR-G6): 800 by 480, so 20 rows of 24 pixels.</summary>
public sealed class LogGridTests : IDisposable
{
    private const double RowHeight = 24;
    private readonly LogGrid _grid = new();
    private readonly Window _window;

    public LogGridTests()
    {
        _window = new Window { Width = 800, Height = 480, Content = _grid };
        _window.Show();
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void A_million_rows_scroll_to_the_last_with_a_screenful_of_visuals()
    {
        _grid.Source = new FakeLog(1_000_000);
        Dispatcher.UIThread.RunJobs();
        var visuals = Visuals();
        Assert.InRange(visuals.Count, 20, 21);

        _grid.ScrollToEnd();
        UiTest.Render(_window, "grid-million");

        Assert.Equal(999_980, _grid.FirstRow);
        Assert.Equal("event 999999", _grid.VisibleRows().Last().MessageText);
        Assert.True(_grid.IsAtEnd);
        Assert.Equal(visuals, Visuals()); // the same visuals, bound again
    }

    [AvaloniaFact]
    public void The_wheel_scrolls_three_rows_a_notch_and_small_touchpad_steps_add_up()
    {
        _grid.Source = new FakeLog(1000);

        _window.MouseWheel(RowCentre(3), new Vector(0, -1));
        Assert.Equal(3, _grid.FirstRow);

        for (var i = 0; i < 50; i++)
        {
            _window.MouseWheel(RowCentre(3), new Vector(0, -0.02));
        }

        Assert.InRange(_grid.FirstRow, 5, 6);
        _window.MouseWheel(RowCentre(3), new Vector(0, 10));
        Assert.Equal(0, _grid.FirstRow);
    }

    [AvaloniaFact]
    public void A_sideways_wheel_is_left_to_others()
    {
        _grid.Source = new FakeLog(1000);
        var handled = new List<bool>();
        _window.AddHandler(InputElement.PointerWheelChangedEvent, (_, e) => handled.Add(e.Handled), handledEventsToo: true);

        _window.MouseWheel(RowCentre(3), new Vector(-1, 0));
        _window.MouseWheel(RowCentre(3), new Vector(0, -1));

        Assert.Equal([false, true], handled);
        Assert.Equal(3, _grid.FirstRow);
    }

    [AvaloniaFact]
    public void The_scroll_bar_moves_the_list_and_follows_it()
    {
        _grid.Source = new FakeLog(1_000_000);
        Dispatcher.UIThread.RunJobs();
        var bar = _grid.GetVisualDescendants().OfType<ScrollBar>().Single();
        Assert.Equal((999_980.0, 20.0, true), (bar.Maximum, bar.ViewportSize, bar.IsVisible));

        bar.Value = 500_000.4;
        Assert.Equal(500_000, _grid.FirstRow);
        Assert.Equal(500_000.4, bar.Value); // left between two rows, where the thumb was dragged to

        _grid.ScrollToEnd();
        Assert.Equal(999_980, bar.Value);

        _grid.Source = new FakeLog(5);
        Assert.False(bar.IsVisible);
        Assert.Equal(0, _grid.FirstRow);
    }

    [AvaloniaFact]
    public void Dragging_the_thumb_of_a_short_list_gets_somewhere()
    {
        _grid.Source = new FakeLog(26);
        Dispatcher.UIThread.RunJobs();
        var thumb = _grid.GetVisualDescendants().OfType<Thumb>().Single();
        var from = thumb.TranslatePoint(new Point(thumb.Bounds.Width / 2, 20), _window)!.Value;

        _window.MouseDown(from, MouseButton.Left);
        for (var y = 1; y <= 120; y++) // far less than a row each
        {
            _window.MouseMove(from + new Point(0, y));
            Dispatcher.UIThread.RunJobs();
        }

        _window.MouseUp(from + new Point(0, 120), MouseButton.Left);
        Assert.Equal(6, _grid.FirstRow);
    }

    [AvaloniaFact]
    public void The_mouse_selects_rows()
    {
        _grid.Source = new FakeLog(1000);
        var picked = 0;
        _grid.RowPicked += (_, _) => picked++;

        Click(2);
        Assert.Equal([2], Selected());
        Assert.True(_grid.IsFocused);

        Click(5, RawInputModifiers.Shift);
        Assert.Equal([2, 3, 4, 5], Selected());

        Click(3, Command);
        Click(8, Command);
        Assert.Equal([2, 4, 5, 8], Selected());
        Assert.Equal(8, _grid.ActiveIndex);
        Assert.Equal(4, picked);
    }

    [AvaloniaFact]
    public void A_right_click_keeps_a_selection_it_is_in_and_asks_for_the_menu()
    {
        _grid.Source = new FakeLog(1000);
        var requests = 0;
        var picked = 0;
        _grid.ContextRequested += (_, _) => requests++;
        Click(2);
        Click(5, RawInputModifiers.Shift);
        _grid.RowPicked += (_, _) => picked++;

        Click(3, button: MouseButton.Right);
        Assert.Equal([2, 3, 4, 5], Selected());

        Click(9, button: MouseButton.Right);
        Assert.Equal([9], Selected());
        Assert.Equal((2, 0), (requests, picked));
    }

    [AvaloniaFact]
    public void The_keyboard_moves_and_extends_the_selection()
    {
        _grid.Source = new FakeLog(1000);
        _grid.Focus();

        Press(Key.Down);
        Assert.Equal([0], Selected()); // nothing was selected: the top row, not the one after it
        Press(Key.Down);
        Press(Key.PageDown);
        Assert.Equal([20], Selected());
        Assert.Equal(1, _grid.FirstRow);

        Press(Key.Up, RawInputModifiers.Shift);
        Press(Key.Up, RawInputModifiers.Shift);
        Assert.Equal([18, 19, 20], Selected());

        Press(Key.End);
        Assert.Equal([999], Selected());
        Assert.Equal(980, _grid.FirstRow);
        Press(Key.PageUp);
        Assert.Equal([980], Selected());
        Press(Key.Home, RawInputModifiers.Shift);
        Assert.Equal(981, _grid.SelectedCount);
        Assert.Equal(0, _grid.FirstRow);

        Press(Key.A, Command);
        Assert.Equal(1000, _grid.SelectedCount);
    }

    [AvaloniaFact]
    public void Copy_is_asked_for_as_text_or_as_raw_lines()
    {
        _grid.Source = new FakeLog(10);
        var copies = new List<bool>();
        _grid.CopyRequested += (_, raw) => copies.Add(raw);
        _grid.Focus();

        Press(Key.C, Command); // nothing selected
        Press(Key.Down);
        Press(Key.C, Command);
        Press(Key.C, Command | RawInputModifiers.Shift);

        Assert.Equal([false, true], copies);
    }

    [AvaloniaFact]
    public void A_finger_scrolls_without_selecting_and_a_tap_selects()
    {
        _grid.Source = new FakeLog(1000);
        Dispatcher.UIThread.RunJobs();

        var finger = _window.TouchBegin(RowCentre(10));
        for (var y = 0; y <= 120; y += 10)
        {
            _window.TouchMove(finger, RowCentre(10) - new Point(0, y));
        }

        Assert.InRange(_grid.FirstRow, 4, 5);
        Assert.Empty(Selected());
        _window.TouchEnd(finger, RowCentre(10) - new Point(0, 120));
        Assert.Empty(Selected());

        var first = _grid.FirstRow;
        finger = _window.TouchBegin(RowCentre(3));
        Assert.Empty(Selected());
        _window.TouchEnd(finger, RowCentre(3));
        Assert.Equal([_grid.FirstRow + 3], Selected());
        Assert.InRange(_grid.FirstRow, first, 999);
    }

    [AvaloniaFact]
    public void Hover_follows_the_mouse_also_when_the_list_scrolls_under_it()
    {
        _grid.Source = new FakeLog(1000);
        Dispatcher.UIThread.RunJobs();

        _window.MouseMove(RowCentre(4));
        Assert.Equal([4], Hovered());
        _window.MouseWheel(RowCentre(4), new Vector(0, -1));
        Assert.Equal([7], Hovered());
        _window.MouseMove(new Point(-5, -5));
        Assert.Empty(Hovered());

        IEnumerable<int> Hovered() => _grid.VisibleRows().Where(r => r.IsHovered).Select(r => r.Index);
    }

    [AvaloniaFact]
    public void Appended_rows_keep_the_scroll_position_and_the_selection()
    {
        var log = new FakeLog(100);
        _grid.Source = log;
        var atEnd = new List<bool>();
        _grid.AtEndChanged += (_, value) => atEnd.Add(value);
        _grid.RevealIndex(50);

        log.Count = 200;
        _grid.RowsChanged(100);
        Assert.Equal((40, 50), (_grid.FirstRow, _grid.ActiveIndex));

        _grid.ScrollToEnd();
        log.Count = 300;
        _grid.RowsChanged(200);
        Assert.Equal(180, _grid.FirstRow);
        Assert.Equal([true, false], atEnd);
    }

    [AvaloniaFact]
    public void Newest_first_new_rows_push_the_others_down()
    {
        var log = new FakeLog(100) { NewestFirst = true };
        _grid.NewestFirst = true;
        _grid.Source = log;
        Assert.Equal("event 99", _grid.VisibleRows().First().MessageText);
        _grid.RevealIndex(2);
        var active = _grid.ActiveEvent;

        log.Count = 105; // the newest event was in view: the new ones come into view
        _grid.RowsChanged(0);
        Assert.Equal(0, _grid.FirstRow);
        Assert.True(_grid.IsAtEnd);
        Assert.Equal("event 104", _grid.VisibleRows().First().MessageText);
        Assert.Same(active, _grid.ActiveEvent);
        Assert.Equal((7, 1), (_grid.ActiveIndex, _grid.SelectedCount));

        _grid.ScrollRows(10); // scrolled away: what is on screen stays
        var top = _grid.VisibleRows().First().Event;
        log.Count = 110;
        _grid.RowsChanged(0);
        Assert.Equal(15, _grid.FirstRow);
        Assert.Same(top, _grid.VisibleRows().First().Event);
    }

    [AvaloniaFact]
    public void The_time_column_can_count_from_the_event_before_or_the_selected_one()
    {
        _grid.Source = new FakeLog(100);
        _grid.TimeMode = TimeColumnMode.SincePrevious;
        Assert.Equal(["2026-11-13 08:00:00.000", "+1.000 s", "+1.000 s"], _grid.VisibleRows().Take(3).Select(r => r.TimeText));

        _grid.TimeMode = TimeColumnMode.SinceSelected;
        _grid.RevealIndex(1);
        Assert.Equal(["-1.000 s", "2026-11-13 08:00:01.000", "+1.000 s"], _grid.VisibleRows().Take(3).Select(r => r.TimeText));
    }

    [AvaloniaFact]
    public void Screen_readers_get_the_rows_with_their_place_in_the_whole_log()
    {
        _grid.Source = new FakeLog(250_000);
        _grid.IsBookmarked = e => e.Id == 249_980;
        _grid.ScrollToEnd();
        Dispatcher.UIThread.RunJobs();
        var list = ControlAutomationPeer.CreatePeerForElement(_grid);
        var rows = list.GetChildren();

        Assert.Equal((AutomationControlType.List, "Log events", 20), (list.GetAutomationControlType(), list.GetName(), rows.Count));
        Assert.Equal(AutomationControlType.ListItem, rows[0].GetAutomationControlType());
        Assert.Equal((249_981, 250_000), (rows[0].GetPositionInSet(), rows[0].GetSizeOfSet()));
        Assert.Equal("Bookmarked, Information, 2026-11-16 05:26:20.000, event 249980", rows[0].GetName());
        Assert.Same(list, rows[0].GetParent());

        var changes = 0;
        list.PropertyChanged += (_, e) => changes += e.Property == SelectionPatternIdentifiers.SelectionProperty ? 1 : 0;
        rows[4].GetProvider<ISelectionItemProvider>()!.Select();
        Assert.Equal(249_984, _grid.ActiveIndex);
        Assert.Same(rows[4], Assert.Single(list.GetProvider<ISelectionProvider>()!.GetSelection()));
        Assert.Equal(1, changes);

        list.GetProvider<IScrollProvider>()!.SetScrollPercent(-1, 0);
        Assert.Equal("Information, 2026-11-13 08:00:00.000, event 0", rows[0].GetName());

        _grid.Source = new FakeLog(3);
        Assert.Equal(3, list.GetChildren().Count);
    }

    [AvaloniaFact]
    public void Text_that_would_break_a_row_is_shown_on_one_line()
    {
        var log = new FakeLog(5);
        log[0] = log[0] with { Message = "a\tb\rc\u001b[31m\u2028d\0e\nsecond line" };
        log[1] = log[1] with { Message = new string('x', 5_000_000) };
        log[2] = log[2] with { Message = string.Concat(Enumerable.Repeat("🚀", 100_000)) };
        log[3] = log[3] with { Message = "size 1920x1080 -> 640x480 שלום عالم 日本語のログ" };
        log[4] = log[4] with { Message = string.Empty };
        _grid.Source = log;

        UiTest.Render(_window, "grid-text");

        var rows = _grid.VisibleRows().ToList();
        Assert.Equal("a b c [31m d e", rows[0].MessageText);
        Assert.InRange(rows[1].MessageText.Length, 200, 2000); // no more is laid out than could be seen
        Assert.False(char.IsHighSurrogate(rows[2].MessageText[^1]));
    }

    [AvaloniaTheory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void Every_state_of_a_row_has_its_look(string theme)
    {
        var variant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
        _window.RequestedThemeVariant = variant;
        _window.Background = Brushes.Transparent;
        var surface = theme == "Dark" ? Color.Parse("#202020") : Color.Parse("#F3F3F3");
        _window.Background = new SolidColorBrush(surface);
        var levels = Enum.GetValues<LogLevel>();
        var log = new FakeLog(16);
        for (var i = 0; i < levels.Length; i++)
        {
            log[i] = log[i] with { Level = levels[i], Message = $"{levels[i]}: cart 42 took 1920x1080 -> done", Exception = levels[i] >= LogLevel.Error ? "System.Exception" : null };
        }

        log[13] = log[13] with { Level = LogLevel.Error, Message = "a selected error keeps no tint" };
        _grid.Metrics = GridMetrics.For(null, wrapMessages: false, hasSource: true, hasContext: true);
        _grid.IsBookmarked = e => e.Id == 9;
        _grid.Highlighter = text => text.IndexOf("cart", StringComparison.Ordinal) is >= 0 and var at ? [(at, 4)] : [];
        _grid.Source = log;
        _grid.Focus();
        _grid.RevealIndex(12);
        Press(Key.Down, RawInputModifiers.Shift);
        _window.MouseMove(RowCentre(10));

        var frame = UiTest.Render(_window, $"grid-{theme}");

        const int empty = 700; // right of every message
        var text = theme == "Dark" ? Colors.White : Color.FromArgb(0xE4, 0, 0, 0);
        var accent = Over(Brush("AccentFillColorDefaultBrush"), surface);
        Same(surface, 11);
        Same(Over(Brush("LogRowWarningTintBrush"), surface), Array.IndexOf(levels, LogLevel.Warning));
        Same(Over(Brush("LogRowErrorTintBrush"), surface), Array.IndexOf(levels, LogLevel.Error));
        Same(Over(Brush("LogRowFatalTintBrush"), surface), Array.IndexOf(levels, LogLevel.Fatal));
        Same(Over(Color.FromArgb((byte)Math.Round(text.A * 0.06), text.R, text.G, text.B), surface), 10);
        Same(Over(Color.FromArgb(77, accent.R, accent.G, accent.B), surface), 13);
        Same(accent, 9, x: 2);

        void Same(Color expected, int row, int x = empty)
        {
            var actual = UiTest.PixelAt(frame, x, (int)((row * RowHeight) + 4));
            var off = Math.Max(Math.Abs(expected.R - actual.R), Math.Max(Math.Abs(expected.G - actual.G), Math.Abs(expected.B - actual.B)));
            Assert.True(off <= 2, $"Row {row}: {actual} instead of {expected}");
        }

        Color Brush(string key) => Application.Current!.TryGetResource(key, variant, out var value) ? ((ISolidColorBrush)value!).Color : throw new KeyNotFoundException(key);
    }

    [AvaloniaFact]
    public void A_new_accent_colour_is_taken_over()
    {
        _grid.Source = new FakeLog(5);
        _grid.RevealIndex(1);
        var before = UiTest.PixelAt(UiTest.Render(_window, "grid-accent-before"), 700, 30);
        var resources = Application.Current!.Resources;
        try
        {
            resources["SystemAccentColorDark1"] = Colors.Red;
            resources["SystemAccentColorLight2"] = Colors.Red;
            var after = UiTest.PixelAt(UiTest.Render(_window, "grid-accent-after"), 700, 30);
            Assert.NotEqual(before, after);
            Assert.True(after.R > after.B, after.ToString());
        }
        finally
        {
            resources.Remove("SystemAccentColorDark1");
            resources.Remove("SystemAccentColorLight2");
        }
    }

    [AvaloniaTheory]
    [InlineData(9, RowDensity.Compact, false)]
    [InlineData(12, RowDensity.Comfortable, true)]
    [InlineData(20, RowDensity.Comfortable, true)]
    public void Wrapped_messages_and_other_sizes_keep_one_row_height(double size, RowDensity density, bool wrap)
    {
        var log = new FakeLog(1000);
        log[1] = log[1] with { Message = string.Join(' ', Enumerable.Repeat("a long message that needs more than one line", 20)) };
        _grid.Metrics = GridMetrics.For(null, wrap, hasSource: false, size, density);
        _grid.Source = log;

        UiTest.Render(_window, $"grid-{size}-{density}");

        var rows = _grid.VisibleRows().ToList();
        Assert.All(rows, r => Assert.Equal(_grid.Metrics.RowHeight, r.Bounds.Height));
        Assert.Equal((int)(480 / _grid.Metrics.RowHeight), _grid.VisibleRowCount);
        Assert.InRange(rows.Count, _grid.VisibleRowCount, _grid.VisibleRowCount + 1);
    }

    [AvaloniaTheory]
    [InlineData("Inter", "Inter")]
    [InlineData(" inter ", "Inter")]
    [InlineData("No Such Font", "Inter")]
    [InlineData("http://example.com/a.ttf#Evil", "Inter")]
    [InlineData(null, "Inter")]
    public void The_log_font_falls_back_to_Inter(string? setting, string family)
    {
        Assert.True(FontManager.Current.TryGetGlyphTypeface(new Typeface(AppFonts.TextFont(setting)), out var font));
        Assert.Equal((family, FontWeight.Normal), (font.FamilyName, font.Weight));
    }

    public void Dispose()
    {
        _window.Close();
        GC.SuppressFinalize(this);
    }

    private static RawInputModifiers Command => (RawInputModifiers)Shortcuts.Current.Command;

    private static Point RowCentre(int row) => new(300, (row + 0.5) * RowHeight);

    private void Click(int row, RawInputModifiers modifiers = RawInputModifiers.None, MouseButton button = MouseButton.Left)
    {
        _window.MouseDown(RowCentre(row), button, modifiers);
        _window.MouseUp(RowCentre(row), button, modifiers);
    }

    private void Press(Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        _window.KeyPress(key, modifiers, PhysicalKey.None, null);
        _window.KeyRelease(key, modifiers, PhysicalKey.None, null);
    }

    private List<int> Selected() => [.. _grid.SelectedEvents().Select(e => e.Id)];

    private List<LogRow> Visuals() => [.. _grid.GetVisualDescendants().OfType<LogRow>()];

    private static Color Over(Color top, Color below)
    {
        var a = top.A / 255.0;
        return Color.FromRgb(Mix(top.R, below.R), Mix(top.G, below.G), Mix(top.B, below.B));

        byte Mix(byte t, byte b) => (byte)Math.Round((t * a) + (b * (1 - a)));
    }

    /// <summary>A log of any length whose events are made when they are asked for, one second apart.</summary>
    private sealed class FakeLog(int count) : IReadOnlyList<LogEvent>
    {
        private readonly Dictionary<int, LogEvent> _events = [];

        public int Count { get; set; } = count;

        public bool NewestFirst { get; init; }

        public LogEvent this[int row]
        {
            get
            {
                var id = NewestFirst ? Count - 1 - row : row;
                Assert.InRange(id, 0, Count - 1);
                return _events.TryGetValue(id, out var e)
                    ? e
                    : _events[id] = new LogEvent(id, null, 0, 0, new DateTimeOffset(2026, 11, 13, 8, 0, 0, TimeSpan.Zero).AddSeconds(id), LogLevel.Information, $"event {id}", null);
            }
            set => _events[row] = value;
        }

        public IEnumerator<LogEvent> GetEnumerator() => Enumerable.Range(0, Count).Select(i => this[i]).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
