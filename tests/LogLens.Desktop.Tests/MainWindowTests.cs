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
        Assert.Equal(["Drop log files here"], Texts(window).Where(t => t.StartsWith("Drop", StringComparison.Ordinal)));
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
        Assert.Contains(Texts(window), t => t.StartsWith("1,200 events", StringComparison.Ordinal));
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
    public async Task Dropped_files_open_and_a_folder_is_not_accepted()
    {
        var window = ShowMainWindow();
        var file = await window.StorageProvider.TryGetFileFromPathAsync(WriteLog("dropped.log"));
        var folder = await window.StorageProvider.TryGetFolderFromPathAsync(Folder);

        Assert.Equal(DragDropEffects.None, Drag(folder!));
        Assert.Equal(DragDropEffects.Copy, Drag(file!));
        window.DragDrop(new Point(300, 300), RawDragEventType.DragEnter, Data(file!), DragDropEffects.Copy);
        window.DragDrop(new Point(300, 300), RawDragEventType.DragOver, Data(file!), DragDropEffects.Copy);
        window.DragDrop(new Point(300, 300), RawDragEventType.Drop, Data(file!), DragDropEffects.Copy);
        await WaitFor(() => ViewModel.CurrentLog is not null);

        Assert.Equal("dropped.log — LogLens", window.Title);

        DragDropEffects Drag(IStorageItem item)
        {
            var seen = DragDropEffects.Link;
            void OnOver(object? sender, DragEventArgs e) => seen = e.DragEffects;
            window.AddHandler(DragDrop.DragOverEvent, OnOver);
            window.DragDrop(new Point(300, 300), RawDragEventType.DragEnter, Data(item), DragDropEffects.Copy);
            window.DragDrop(new Point(300, 300), RawDragEventType.DragOver, Data(item), DragDropEffects.Copy);
            window.DragDrop(new Point(300, 300), RawDragEventType.DragLeave, Data(item), DragDropEffects.Copy);
            window.RemoveHandler(DragDrop.DragOverEvent, OnOver);
            return seen;
        }

        static DataTransfer Data(IStorageItem item)
        {
            var data = new DataTransfer();
            data.Add(DataTransferItem.CreateFile(item));
            return data;
        }
    }

    [AvaloniaFact]
    public async Task The_shortcuts_of_the_menus_work_while_they_are_closed()
    {
        var window = ShowMainWindow();
        await ViewModel.OpenAsync([WriteLog("a.log"), WriteLog("b.log")]);
        Assert.Equal("b.log", ViewModel.CurrentLog?.Document.FileName);

        Press(window, Shortcuts.NextTab);
        Assert.Equal("a.log", ViewModel.CurrentLog?.Document.FileName);

        Press(window, Shortcuts.PreviousTab);
        Assert.Equal("b.log", ViewModel.CurrentLog?.Document.FileName);

        Press(window, Shortcuts.CloseTab);
        Assert.Equal("a.log", Assert.Single(ViewModel.Tabs).Document.FileName);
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

    private static Color PixelAt(WriteableBitmap frame, int x, int y)
    {
        using var buffer = frame.Lock();
        var bytes = new byte[4];
        System.Runtime.InteropServices.Marshal.Copy(buffer.Address + (y * buffer.RowBytes) + (x * 4), bytes, 0, 4);
        return buffer.Format == Avalonia.Platform.PixelFormats.Bgra8888
            ? Color.FromRgb(bytes[2], bytes[1], bytes[0])
            : Color.FromRgb(bytes[0], bytes[1], bytes[2]);
    }
}
