using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LogLens.Core.Settings;
using LogLens.Desktop.Services;
using LogLens.Desktop.Views;
using LogLens.Infrastructure.Instances;

namespace LogLens.Desktop.Tests;

/// <summary>The shared dialog helper (<see cref="DialogHost"/>) and the dialogs of a log: Go to and Find all.</summary>
public sealed class DialogTests : LogViewTest
{
    [AvaloniaTheory]
    [InlineData(Key.Enter, DialogResult.Primary)]
    [InlineData(Key.Escape, DialogResult.None)]
    public async Task Enter_accepts_Esc_cancels_and_the_focus_goes_back(Key key, DialogResult expected)
    {
        var window = ShowMainWindow();
        var before = Part<Button>(window, "OpenFolderButton");
        before.Focus();

        var result = Dialogs(window).ShowAsync(TwoFields());
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("First", Focused(window).Name);
        Assert.False(result.IsCompleted);

        Press(window, key);

        Assert.Equal(expected, await result);
        Assert.Same(before, Focused(window));
        Assert.False(Dialogs(window).IsVisible);
        Assert.True(before.IsEffectivelyEnabled);
    }

    [AvaloniaFact]
    public async Task The_keyboard_stays_in_the_dialog()
    {
        var (window, view) = await Open(WriteLog("a.log"));
        var result = Dialogs(window).ShowAsync(TwoFields());

        var seen = new List<string?>();
        for (var i = 0; i < 5; i++)
        {
            seen.Add(Focused(window).Name);
            Press(window, Key.Tab);
        }

        Assert.Equal(["First", "Second", "PART_Primary", "PART_Close", "First"], seen);

        // Neither code nor shortcuts nor a click get behind it.
        view.FocusList();
        Press(window, Shortcuts.Current.CloseTab.Key, RawInputModifiers.Control);
        Press(window, Shortcuts.Current.Find.Key, RawInputModifiers.Control);
        window.MouseDown(new Point(5, 400), MouseButton.Left);
        window.MouseUp(new Point(5, 400), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.Single(ViewModel.Tabs);
        Assert.False(view.ViewModel.FindBarVisible);
        Assert.False(view.IsKeyboardFocusWithin);

        Press(window, Key.Escape); // also after the click beside it
        Assert.Equal(DialogResult.None, await result);
        Assert.True(Grid(view).IsFocused);
    }

    [AvaloniaFact]
    public async Task A_dialog_opened_from_another_one_goes_on_top()
    {
        var window = ShowMainWindow();
        var below = TwoFields();
        var first = Dialogs(window).ShowAsync(below);
        Part<TextBox>(window, "Second").Focus();

        var second = Dialogs(window).ShowAsync(new AppDialog { Title = "Password", Content = new TextBox { Name = "Password" }, PrimaryText = "Connect" });
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("Password", Focused(window).Name);
        Assert.False(below.IsEffectivelyEnabled);

        Press(window, Key.Enter);
        Assert.Equal(DialogResult.Primary, await second);
        Assert.False(first.IsCompleted);
        Assert.Equal("Second", Focused(window).Name);

        Press(window, Key.Escape);
        Assert.Equal(DialogResult.None, await first);
    }

    [AvaloniaFact]
    public async Task Closing_the_window_cancels_the_open_dialogs()
    {
        var window = ShowMainWindow();
        var first = Dialogs(window).ShowAsync(TwoFields());
        var second = Dialogs(window).ShowAsync(TwoFields());

        window.Close();

        Assert.Equal([DialogResult.None, DialogResult.None], await Task.WhenAll(first, second));
    }

    [AvaloniaFact]
    public async Task An_error_inside_is_shown_there_and_the_dialog_can_be_used_again()
    {
        var window = ShowMainWindow();
        var dialog = new FailingDialog { Title = "Export", PrimaryText = "Export" };
        var failures = new List<Exception>();
        Dialogs(window).DialogFailed += (_, ex) => failures.Add(ex);
        var result = Dialogs(window).ShowAsync(dialog);

        Press(window, Key.Enter);
        Render(window, "dialog-error");
        Assert.Equal("Something went wrong: The disk is full", Part<TextBlock>(window, "PART_Error").Text);
        Assert.True(Part<TextBlock>(window, "PART_Error").IsEffectivelyVisible);
        Assert.Equal("The disk is full", Assert.Single(failures).Message);

        dialog.Fails = false;
        Press(window, Key.Enter);
        Assert.Equal(DialogResult.Primary, await result);

        // One that nothing caught is said in the open dialog too, not behind it.
        _ = Dialogs(window).ShowAsync(dialog);
        window.ReportUnexpectedError(new InvalidOperationException("Oops"));
        Assert.Equal("Something went wrong: Oops", dialog.Error);
        Assert.Null(ViewModel.Notice);
    }

    [AvaloniaFact]
    public async Task The_dialog_can_be_cancelled_while_it_works()
    {
        var window = ShowMainWindow();
        var work = new TaskCompletionSource<bool>();
        var dialog = new WorkingDialog(work.Task) { Title = "Connect", PrimaryText = "Connect" };
        var result = Dialogs(window).ShowAsync(dialog);

        Press(window, Key.Enter);
        Assert.False(Part<Button>(window, "PART_Primary").IsEnabled);
        Press(window, Key.Escape);
        Assert.Equal(DialogResult.None, await result);

        work.SetResult(true); // too late to matter
        Dispatcher.UIThread.RunJobs();
        Assert.Null(Dialogs(window).Current);
    }

    [AvaloniaFact]
    public async Task A_screen_reader_gets_the_role_and_the_title()
    {
        var window = ShowMainWindow();
        var dialog = new AppDialog { Title = "About", Content = "An offline, read-only log viewer.", CloseText = "Close" };
        var result = Dialogs(window).ShowAsync(dialog);
        Dispatcher.UIThread.RunJobs();

        var peer = ControlAutomationPeer.CreatePeerForElement(dialog);
        Assert.Equal((AutomationControlType.Window, "About"), (peer.GetAutomationControlType(), peer.GetName()));
        Assert.Equal("PART_Close", Focused(window).Name);
        Render(window, "dialog-message");

        Press(window, Key.Enter);
        Assert.Equal(DialogResult.None, await result);
    }

    [AvaloniaFact]
    public async Task Files_from_a_second_start_open_behind_a_dialog()
    {
        var (window, _) = await Open(WriteLog("a.log"));
        WriteLog("b.log");
        var result = Dialogs(window).ShowAsync(TwoFields());

        window.HandleLaunch(new LaunchRequest(Folder, ["b.log"]));
        await WaitFor(() => ViewModel.Tabs.Count == 2);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("First", Focused(window).Name);

        Press(window, Key.Escape);
        await result;
        Assert.Equal("b.log", View(window).ViewModel.Document.FileName);
        Assert.True(Grid(View(window)).IsFocused);
    }

    // ------------------------------------------------------------------ Go to and Find all

    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public async Task Go_to_reveals_an_event_and_explains_what_it_cannot_find(ThemePreference theme)
    {
        var (window, view) = await Open(WriteLog("a.log", events: 500), theme);

        Press(window, Key.G, RawInputModifiers.Control);
        window.KeyTextInput("9999");
        Press(window, Key.Enter);
        Render(window, $"goto-{theme}");
        Assert.Equal("The file only has 500 events.", Part<TextBlock>(window, "PART_Error").Text);

        Part<TextBox>(window, "InputBox").SelectAll();
        window.KeyTextInput("321");
        Press(window, Key.Enter);

        Assert.Null(Dialogs(window).Current);
        Assert.Equal(320, Grid(view).ActiveIndex);
        Assert.True(Grid(view).IsFocused);
    }

    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public async Task Find_all_starts_with_the_active_message_and_lists_what_contains_the_text(ThemePreference theme)
    {
        var (window, view) = await Open(WriteStructuredLog(), theme);
        view.ViewModel.QueryText = "@l = 'Error'";
        await WaitFor(() => Grid(view).RowCount == 3);

        Press(window, Key.F, RawInputModifiers.Control | RawInputModifiers.Shift);
        Render(window, $"findall-{theme}");
        Assert.Equal("Order 3 -> shipped", Part<TextBox>(window, "InputBox").SelectedText);
        window.KeyTextInput("order 1");
        Press(window, Key.Enter);
        await WaitFor(() => Grid(view).RowCount == 11);

        Assert.True(view.ViewModel.OnlyMatches);
        Assert.True(Grid(view).IsFocused);
    }

    [AvaloniaFact]
    public async Task Find_all_offers_the_text_selected_last_in_the_details()
    {
        var (window, view) = await Open(WriteStructuredLog());
        Grid(view).RevealIndex(2);
        Dispatcher.UIThread.RunJobs();
        var message = Part<TextBox>(Part<DetailText>(view, "MessageText"), "Box");
        var exception = Part<TextBox>(Part<DetailText>(view, "ExceptionText"), "Box");
        message.Focus();
        message.SelectAll();
        exception.Focus();
        (exception.SelectionStart, exception.SelectionEnd) = (0, 6);

        Press(window, Key.F, RawInputModifiers.Control | RawInputModifiers.Shift);
        Assert.Equal("System", Part<TextBox>(window, "InputBox").Text);
        Assert.Equal(string.Empty, message.SelectedText);
        Press(window, Key.Escape);

        Grid(view).RevealIndex(3); // the selection was in the event before
        Dispatcher.UIThread.RunJobs();
        Press(window, Key.F, RawInputModifiers.Control | RawInputModifiers.Shift);
        Assert.Equal("Order 4 -> shipped", Part<TextBox>(window, "InputBox").Text);
        Part<TextBox>(window, "InputBox").Clear();
        Dispatcher.UIThread.RunJobs();
        Assert.False(Part<Button>(window, "PART_Primary").IsEnabled);
    }

    private static DialogHost Dialogs(MainWindow window) => Part<DialogHost>(window, "Dialogs");

    private static Control Focused(Window window) => Assert.IsAssignableFrom<Control>(window.FocusManager!.GetFocusedElement());

    private static AppDialog TwoFields() => new()
    {
        Title = "Two fields",
        PrimaryText = "OK",
        Content = new StackPanel { Children = { new TextBox { Name = "First" }, new TextBox { Name = "Second" } } },
    };

    private sealed class FailingDialog : AppDialog
    {
        public bool Fails { get; set; } = true;

        protected override Task<bool> OnAcceptAsync(DialogResult result) => Fails ? throw new IOException("The disk is full") : Task.FromResult(true);
    }

    private sealed class WorkingDialog(Task<bool> work) : AppDialog
    {
        protected override Task<bool> OnAcceptAsync(DialogResult result) => work;
    }
}
