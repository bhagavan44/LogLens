using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.VisualTree;
using LogLens.Core.Formats;
using LogLens.Core.Layout;
using LogLens.Core.Settings;
using LogLens.Core.State;
using LogLens.Desktop.Services;
using LogLens.Desktop.Views;
using LogLens.Infrastructure.Instances;
using LogLens.ViewModels;

namespace LogLens.Desktop.Tests;

public sealed class MainWindowTests : UiTest
{
    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public void The_empty_state_offers_opening_files(ThemePreference theme)
    {
        var window = ShowMainWindow(theme);

        var frame = Render(window, $"empty-{theme}");

        Assert.Equal("LogLens", window.Title);
        Assert.Equal(["Drop log files or a folder here"], Texts(window).Where(t => t.StartsWith("Drop", StringComparison.Ordinal)));
        Assert.True(Find<Button>(window, "OpenButton").IsEffectivelyVisible);
        Assert.False(Find<StackPanel>(window, "RecentPanel").IsVisible);
        Assert.False(Find<NoticeBar>(window, "NoticeBar").IsVisible);
        Assert.Equal(theme == ThemePreference.Dark ? Color.Parse("#202020") : Color.Parse("#F3F3F3"), PixelAt(frame, 5, frame.PixelSize.Height - 5));
    }

    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public void The_empty_state_lists_the_recent_files_newest_first(ThemePreference theme)
    {
        Service<RecentFilesService>().Add(WriteLog("api_server.log"));
        Service<RecentFilesService>().Add(WriteLog("orders.log"));

        var window = ShowMainWindow(theme);
        Render(window, $"recent-{theme}");

        var links = window.GetVisualDescendants().OfType<HyperlinkButton>().ToList();
        Assert.Equal(["Open orders.log", "Open api_server.log"], links.Select(AutomationProperties.GetName));
        Assert.Equal(Path.Combine(Folder, "orders.log"), ToolTip.GetTip(links[0]));
    }

    [AvaloniaFact]
    public async Task A_recent_file_opens_with_a_click()
    {
        Service<RecentFilesService>().Add(WriteLog("orders.log", events: 1200));
        var window = ShowMainWindow();

        Click(window.GetVisualDescendants().OfType<HyperlinkButton>().Single());
        await WaitFor(() => ViewModel.CurrentLog?.Document.Events.Count == 1200);

        Render(window, "log");
        Assert.Equal("orders.log — LogLens", window.Title);
        Assert.False(Find<EmptyStateView>(window, "EmptyState").IsVisible);
        Assert.Equal(1200, Find<LogGrid>(window, "EventGrid").RowCount);
    }

    [AvaloniaFact]
    public async Task A_missing_file_is_reported_in_the_notice_bar_until_it_is_closed()
    {
        var window = ShowMainWindow(ThemePreference.Dark);
        window.Open([Path.Combine(Folder, "gone.log")]);
        await WaitFor(() => ViewModel.Notice is not null);
        Render(window, "notice-error-Dark");

        var bar = Find<NoticeBar>(window, "NoticeBar");
        Assert.True(bar.IsVisible);
        Assert.Contains("File not found", Texts(bar));
        Assert.StartsWith("Error: File not found. ", AutomationProperties.GetName(Find<StackPanel>(window, "Message")), StringComparison.Ordinal);

        Find<Button>(window, "CloseButton").Focus();
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);

        Assert.Null(ViewModel.Notice);
        Assert.False(bar.IsVisible);
        Assert.Same(Find<Button>(window, "OpenButton"), window.FocusManager!.GetFocusedElement());
    }

    [AvaloniaTheory]
    [InlineData(NoticeSeverity.Informational)]
    [InlineData(NoticeSeverity.Warning)]
    [InlineData(NoticeSeverity.Error)]
    public void Each_severity_has_its_own_look(NoticeSeverity severity)
    {
        var window = ShowMainWindow();
        ViewModel.Notice = new Notice(severity, "0 events parsed — check the format", "No line of app.log matched Serilog text.");
        Render(window, $"notice-{severity}");

        var icon = Find<PathIcon>(window, "SeverityIcon");
        var (data, brush) = severity switch
        {
            NoticeSeverity.Error => ("ErrorIcon", "SystemFillColorCriticalBrush"),
            NoticeSeverity.Warning => ("WarningIcon", "SystemFillColorCautionBrush"),
            _ => ("InformationIcon", "SystemFillColorAttentionBrush"),
        };
        Assert.Same(Resource<Geometry>(data, ThemeVariant.Light), icon.Data);
        Assert.Same(Resource<IBrush>(brush, ThemeVariant.Light), icon.Foreground);
    }

    [AvaloniaFact]
    public void A_change_of_theme_applies_at_once_and_is_remembered()
    {
        var window = ShowMainWindow(ThemePreference.Light);

        Settings.Update(s => s with { Theme = ThemePreference.Dark });

        Assert.Equal(ThemeVariant.Dark, window.ActualThemeVariant);
        Assert.Equal(ThemePreference.Dark, Service<ISettingsStore>().Load().Theme);
    }

    [AvaloniaFact]
    public void The_window_opens_at_its_preferred_size_and_cannot_get_too_small()
    {
        var window = ShowMainWindow();

        Assert.Equal(new Size(WindowSizing.PreferredWidth, WindowSizing.PreferredHeight), window.ClientSize);
        Assert.Equal((WindowSizing.MinimumWidth, WindowSizing.MinimumHeight), (window.MinWidth, window.MinHeight));

        window.Width = window.MinWidth;
        window.Height = window.MinHeight;
        Render(window, "empty-minimum");
        var button = Find<Button>(window, "OpenButton");
        Assert.InRange(button.TranslatePoint(new Point(button.Bounds.Width, 0), window)!.Value.X, 0, window.MinWidth);
    }

    [AvaloniaFact]
    public async Task The_command_line_of_a_second_start_opens_here()
    {
        WriteLog("a.log");
        WriteLog("b.log");
        var window = ShowMainWindow();
        window.WindowState = WindowState.Minimized;

        window.HandleLaunch(new LaunchRequest(Folder, ["a.log", "b.log"]));
        await WaitFor(() => ViewModel.Tabs.Count == 2);

        Assert.Equal(WindowState.Normal, window.WindowState);
        Assert.Equal("b.log — LogLens", window.Title);
    }

    [AvaloniaFact]
    public async Task The_shortcuts_of_the_menus_work_while_they_are_closed()
    {
        var window = ShowMainWindow();
        await ViewModel.OpenAsync([WriteLog("a.log"), WriteLog("b.log")]);
        Assert.Equal("b.log", ViewModel.CurrentLog?.Document.FileName);

        Press(window, Shortcuts.Current.NextTab);
        Assert.Equal("a.log", ViewModel.CurrentLog?.Document.FileName);

        Press(window, Shortcuts.Current.PreviousTab);
        Assert.Equal("b.log", ViewModel.CurrentLog?.Document.FileName);

        Press(window, Shortcuts.Current.CloseTab);
        Assert.Equal("a.log", Assert.Single(ViewModel.Tabs).Document.FileName);
    }

    [AvaloniaFact]
    public async Task Every_command_of_the_log_has_its_shortcut_in_the_menu()
    {
        var window = ShowMainWindow();
        var menu = Find<Menu>(window, "MainMenu");
        var items = menu.Items.OfType<MenuItem>().SelectMany(top => top.Items.OfType<MenuItem>()).Where(i => i.InputGesture is not null).ToList();
        Assert.Equal(window.KeyBindings.Select(b => b.Gesture.ToString()).Order(), items.Select(i => i.InputGesture!.ToString()).Order());
        Assert.Equal(items.Count, items.Select(i => i.InputGesture).Distinct().Count());
        Assert.Equal(["OpenItem", "OpenFolderItem", "OpenRemoteItem", "SettingsItem", "DetailPaneItem", "ShortcutsItem"], items.Where(i => i.IsEnabled).Select(i => i.Name));

        await ViewModel.OpenAsync([WriteLog("a.log", events: 50)]);
        await WaitFor(() => ViewModel.CurrentLog is { IsLoading: false });
        var log = ViewModel.CurrentLog!;

        Press(window, Shortcuts.Current.Tail);
        Assert.True(log.IsFollowing);
        Assert.True(Find<MenuItem>(window, "TailItem").IsChecked);
        Press(window, Shortcuts.Current.PauseTail);
        Assert.True(Find<MenuItem>(window, "PauseItem").IsChecked);
        Assert.True(log.IsPaused);
        Press(window, Shortcuts.Current.Find);
        Assert.True(log.FindBarVisible);
        Press(window, Shortcuts.Current.DetailPane);
        Assert.True(Settings.Current.DetailPaneHidden);
        Assert.False(Find<MenuItem>(window, "DetailPaneItem").IsChecked);
        Press(window, Shortcuts.Current.FocusQuery);
        Assert.True(Find<QueryBox>(window, "Query").IsKeyboardFocusWithin);
    }

    [AvaloniaFact]
    public async Task The_view_menu_shows_and_changes_the_options()
    {
        var window = ShowMainWindow();
        await ViewModel.OpenAsync([WriteLog("a.log")]);
        await WaitFor(() => ViewModel.CurrentLog is { IsLoading: false });
        var wrap = Find<MenuItem>(window, "WrapItem");
        ((MenuItem)wrap.Parent!).Open();
        Render(window, "menu-view");

        Click(wrap, MenuItem.ClickEvent);
        Assert.True(Settings.Current.WrapMessages);
        Assert.True(wrap.IsChecked);

        Click(Find<MenuItem>(window, "TimeSincePreviousItem"), MenuItem.ClickEvent);
        Assert.True(Find<MenuItem>(window, "TimeSincePreviousItem").IsChecked);
        Assert.False(Find<MenuItem>(window, "TimeTimestampItem").IsChecked);

        await ViewModel.OpenAsync([WriteLog("b.log")]); // another tab has the same mode
        Assert.Equal(Core.Models.TimeColumnMode.SincePrevious, Assert.IsType<LogView>(Find<ContentControl>(window, "LogHost").Content).TimeMode);
    }

    [AvaloniaFact]
    public async Task The_format_menu_reads_the_log_again()
    {
        var window = ShowMainWindow();
        var menu = Find<MenuItem>(window, "FormatMenu");
        Assert.False(menu.IsEnabled);
        await ViewModel.OpenAsync([WriteLog("a.log")]);
        await WaitFor(() => ViewModel.CurrentLog is { IsLoading: false });
        ((MenuItem)menu.Parent!).Open();
        menu.Open();
        Render(window, "menu-format");

        var items = menu.Items.OfType<MenuItem>().ToList();
        Assert.StartsWith("Detect automatically (", Text(items[0]), StringComparison.Ordinal);
        Assert.True(items[0].IsChecked);
        var clef = items.Single(i => Text(i) == ViewModel.AvailableFormats.First(f => f.Id == "clef").DisplayName);

        Click(clef, MenuItem.ClickEvent);
        await WaitFor(() => ViewModel.CurrentLog is { ChosenFormat.Id: "clef" });
        await WaitFor(() => ViewModel is { Notice: not null, Tabs.Count: 1 });

        items = [.. menu.Items.OfType<MenuItem>()];
        Assert.Equal("Detect automatically", Text(items[0]));
        Assert.Equal([Text(clef)], items.Where(i => i.IsChecked).Select(Text));

        static string Text(MenuItem item) => item.Header as string ?? ((TextBlock)item.Header!).Text!;
    }

    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public async Task A_log_that_is_not_utf8_can_be_read_with_another_encoding(ThemePreference theme)
    {
        var western = LogEncodings.Find("windows-1252")!;
        var path = Path.Combine(Folder, "western.log");
        File.WriteAllText(path, "2026-11-13 10:15:01.000 +00:00 [INF] Müller paid\n", western.Encoding);
        var window = ShowMainWindow(theme);
        var menu = Find<MenuItem>(window, "EncodingMenu");
        Assert.False(menu.IsEnabled);

        await ViewModel.OpenAsync([path]);
        await WaitFor(() => ViewModel.Notice is not null);
        Assert.Contains("View ▸ Encoding", ViewModel.Notice!.Message, StringComparison.Ordinal);
        ((MenuItem)menu.Parent!).Open();
        menu.Open();
        Render(window, $"menu-encoding-{theme}");
        var items = menu.Items.OfType<MenuItem>().ToList();
        Assert.Equal("Detect automatically (UTF-8)", Text(items[0]));
        Assert.True(items[0].IsChecked);

        Click(items.Single(i => Text(i).StartsWith("Windows-1252", StringComparison.Ordinal)), MenuItem.ClickEvent);
        await WaitFor(() => ViewModel is { CurrentLog: { ChosenEncoding: not null, IsLoading: false }, Tabs.Count: 1 });

        Assert.Equal("Müller paid", ViewModel.CurrentLog!.Document.Events[0].Message);
        Assert.Contains("Windows-1252", ViewModel.CurrentLog.StatusText, StringComparison.Ordinal);
        Assert.Null(ViewModel.Notice);
        items = [.. menu.Items.OfType<MenuItem>()];
        Assert.Equal("Detect automatically", Text(items[0]));
        Assert.StartsWith("Windows-1252", Text(items.Single(i => i.IsChecked)), StringComparison.Ordinal);

        static string Text(MenuItem item) => ((TextBlock)item.Header!).Text!;
    }

    [AvaloniaFact]
    public void The_file_menu_lists_the_recent_files()
    {
        Service<RecentFilesService>().Add(WriteLog("api_server.log"));
        var window = ShowMainWindow();
        var menu = Find<MenuItem>(window, "RecentMenu");

        var file = (MenuItem)menu.Parent!;
        file.Open();
        menu.Open();
        Render(window, "menu");

        Assert.Equal("1  api_server.log", ((TextBlock)((MenuItem)menu.Items[0]!).Header!).Text);
        Assert.False(Find<MenuItem>(window, "CloseItem").IsEnabled);

        Click((MenuItem)menu.Items[^1]!, MenuItem.ClickEvent);
        Assert.Empty(ViewModel.RecentFiles);
        Assert.Equal("No recent files", ((MenuItem)Assert.Single(menu.Items)!).Header);
    }

    private static void Press(Window window, KeyGesture gesture)
    {
        var modifiers = (RawInputModifiers)gesture.KeyModifiers;
        window.KeyPress(gesture.Key, modifiers, PhysicalKey.None, null);
        window.KeyRelease(gesture.Key, modifiers, PhysicalKey.None, null);
    }

    private static void Click(Control control, RoutedEvent? click = null) => control.RaiseEvent(new RoutedEventArgs(click ?? Button.ClickEvent));

    private static T Find<T>(Window window, string name)
        where T : Control
        => window.GetVisualDescendants().OfType<T>().FirstOrDefault(c => c.Name == name) ?? window.FindControl<T>(name)
           ?? throw new InvalidOperationException($"There is no {name}.");

    private static List<string> Texts(Visual root)
        => [.. root.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text)).Select(t => t.Text!)];

    private static T Resource<T>(string key, ThemeVariant theme)
        => Application.Current!.TryGetResource(key, theme, out var value) ? Assert.IsAssignableFrom<T>(value) : throw new KeyNotFoundException(key);
}
