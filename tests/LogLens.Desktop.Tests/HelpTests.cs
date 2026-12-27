using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LogLens.Core.Settings;
using LogLens.Desktop.Services;
using LogLens.Desktop.Views;

namespace LogLens.Desktop.Tests;

/// <summary>The first-run hints (UX-7), the shortcut list (UX-1) and About.</summary>
public sealed class HelpTests : LogViewTest
{
    [AvaloniaTheory]
    [InlineData(ThemePreference.Light, 1100, 700)]
    [InlineData(ThemePreference.Dark, 640, 420)]
    public async Task The_hints_show_once_with_the_first_log(ThemePreference theme, int width, int height)
    {
        var window = ShowMainWindow(theme, hintsSeen: false);
        (window.Width, window.Height) = (width, height);
        Assert.False(Tip(window).IsVisible);

        await ViewModel.OpenAsync([WriteLog("a.log")]);
        await WaitFor(() => Tip(window).IsVisible);
        Render(window, $"hint-filter-{theme}");
        Assert.True(Settings.Current.HintsSeen);
        Assert.Equal("Find what matters", Part<TextBlock>(window, "TitleText", Tip(window)).Text);
        Assert.False(Tip(window).IsKeyboardFocusWithin); // the list has it
        AssertInside(window);

        Click(window, Part<Button>(window, "NextButton"));
        Render(window, $"hint-tabs-{theme}");
        Assert.Equal("Several logs at once", Part<TextBlock>(window, "TitleText", Tip(window)).Text);
        AssertInside(window);
        Press(window, Key.Enter);
        Assert.False(Tip(window).IsVisible);
        Assert.True(Grid(View(window)).IsFocused);

        await ViewModel.OpenAsync([WriteLog("b.log")]);
        Dispatcher.UIThread.RunJobs();
        Assert.False(Tip(window).IsVisible);
    }

    [AvaloniaFact]
    public async Task The_hints_come_back_from_the_menu_and_go_with_the_last_log()
    {
        var window = ShowMainWindow();
        Raise(window, "HintsItem");
        Assert.Equal("Open a log first", ViewModel.Notice!.Title);

        await ViewModel.OpenAsync([WriteLog("a.log")]);
        await WaitFor(() => ViewModel.CurrentLog is { IsLoading: false });
        Raise(window, "HintsItem");
        Assert.True(Part<Button>(window, "NextButton").IsFocused);

        Press(window, Key.Escape);
        Assert.False(Tip(window).IsVisible);

        Raise(window, "HintsItem");
        ViewModel.Close();
        Dispatcher.UIThread.RunJobs();
        Assert.False(Tip(window).IsVisible);
    }

    [AvaloniaFact]
    public async Task A_second_window_shows_no_hints()
    {
        var window = ShowMainWindow(hintsSeen: false);
        ViewModel.RemembersSession = false;
        await ViewModel.OpenAsync([WriteLog("a.log")]);
        await WaitFor(() => ViewModel.CurrentLog is { IsLoading: false });
        Dispatcher.UIThread.RunJobs();
        Assert.False(Tip(window).IsVisible);
        Assert.False(Settings.Current.HintsSeen);
    }

    [AvaloniaFact]
    public void The_shortcut_list_holds_every_shortcut()
    {
        var listed = Shortcuts.List.SelectMany(s => s.Gestures).ToList();
        var defined = typeof(Shortcuts).GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(p => p.PropertyType == typeof(KeyGesture)).Select(p => (KeyGesture)p.GetValue(null)!).ToList();
        Assert.Equal(defined.Select(Shortcuts.Text).Order(), listed.Select(Shortcuts.Text).Order());

        var window = ShowMainWindow();
        Assert.All(window.KeyBindings, b => Assert.Contains(b.Gesture, defined));
        if (!OperatingSystem.IsMacOS())
        {
            Assert.Equal("Ctrl+,", Shortcuts.Text(Shortcuts.Settings));
        }
    }

    [AvaloniaTheory]
    [InlineData(ThemePreference.Light, 1100, 700)]
    [InlineData(ThemePreference.Dark, 640, 420)]
    public void F1_lists_the_shortcuts_and_the_keyboard_scrolls_them(ThemePreference theme, int width, int height)
    {
        var window = ShowMainWindow(theme);
        (window.Width, window.Height) = (width, height);
        Press(window, Key.F1);
        Render(window, $"shortcuts-{theme}");
        Assert.IsType<ShortcutsDialog>(window.Dialogs.Current);

        Press(window, Key.End);
        Render(window, $"shortcuts-end-{theme}");
        Assert.Equal(Shortcuts.List.Count - 1, Part<ListBox>(window, "Rows").SelectedIndex);
        Assert.True(Part<ScrollViewer>(window, "PART_Scroller").Extent.Height <= Part<ScrollViewer>(window, "PART_Scroller").Viewport.Height);

        Press(window, Key.Enter);
        Assert.Null(window.Dialogs.Current);
    }

    [AvaloniaFact]
    public void About_names_the_version()
    {
        var window = ShowMainWindow();
        Raise(window, "AboutItem");
        Render(window, "about");
        Assert.StartsWith("LogLens ", window.Dialogs.Current!.Title, StringComparison.Ordinal);
        Press(window, Key.Escape);
        Assert.Null(window.Dialogs.Current);
    }

    private static HintTip Tip(MainWindow window) => Part<HintTip>(window, "HintTip");

    private static T Part<T>(MainWindow window, string name, Control within)
        where T : Control
        => within.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);

    private static void AssertInside(MainWindow window)
    {
        var tip = Tip(window);
        var corner = Avalonia.VisualExtensions.TranslatePoint(tip, default, window)!.Value;
        Assert.InRange(corner.X, 0, window.Width - tip.Bounds.Width);
        Assert.InRange(corner.Y, 1, window.Height - tip.Bounds.Height);
    }

    private static void Raise(MainWindow window, string item)
    {
        window.FindControl<MenuItem>(item)!.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }
}
