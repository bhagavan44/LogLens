using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using LogLens.Core.Models;
using LogLens.Core.Settings;
using LogLens.Desktop.Services;
using LogLens.Desktop.Views;

namespace LogLens.Desktop.Tests;

/// <summary>What differs between the desktops: the shortcuts, the menu bar of macOS, files the desktop hands over, and high contrast (UX-6).</summary>
public sealed class PlatformTests : LogViewTest
{
    // Taken by the system, or by what every app there does with the keys.
    private static readonly string[] TakenOnMac =
        ["Cmd+Q", "Cmd+H", "Cmd+Alt+H", "Cmd+M", "Cmd+Tab", "Shift+Cmd+Tab", "Cmd+OemTilde", "Cmd+Space", "Shift+Cmd+D3", "Shift+Cmd+D4", "Shift+Cmd+D5", "Shift+Cmd+OemQuestion", "Shift+Cmd+Q", "Cmd+N"];

    [AvaloniaTheory]
    [InlineData("Windows")]
    [InlineData("Linux")]
    [InlineData("MacOS")]
    public void Each_desktop_has_a_full_set_of_shortcuts_without_clashes(string name)
    {
        var desktop = Enum.Parse<DesktopKind>(name);
        var keys = new Shortcuts(desktop);
        var defined = Defined(keys);
        Assert.Equal(defined.Count, defined.Distinct().Count());
        Assert.Equal(defined.Select(keys.Text).Order(), keys.List.SelectMany(s => s.Gestures).Select(keys.Text).Order());

        switch (desktop)
        {
            case DesktopKind.MacOS:
                Assert.DoesNotContain(defined, g => g.Key is >= Key.F1 and <= Key.F24); // they change the volume there
                Assert.All(defined.Except([keys.NextTab, keys.PreviousTab]), g => Assert.True(g.KeyModifiers.HasFlag(KeyModifiers.Meta)));
                Assert.Empty(defined.Select(g => g.ToString()).Intersect(TakenOnMac));
                break;
            case DesktopKind.Linux:
                Assert.DoesNotContain(defined, g => g.Key is >= Key.F1 and <= Key.F12 && g.KeyModifiers.HasFlag(KeyModifiers.Control)); // KDE, Xfce: workspaces
                Assert.DoesNotContain(defined, g => g.KeyModifiers.HasFlag(KeyModifiers.Alt) || g.KeyModifiers.HasFlag(KeyModifiers.Meta)); // window managers
                break;
        }
    }

    [AvaloniaFact]
    public void The_shortcuts_are_written_as_the_desktop_does()
    {
        var mac = new Shortcuts(DesktopKind.MacOS);
        Assert.Equal(["⌘,", "⌘/", "⇧⌘O", "⌃⇧Tab"], new[] { mac.Settings, mac.Help, mac.OpenFolder, mac.PreviousTab }.Select(mac.Text));
        Assert.Contains(mac.List, s => s is { Action: "Next / previous match", Keys: "⌘G / ⇧⌘G" });
        Assert.Equal("Ctrl+,", Shortcuts.Current.Text(Shortcuts.Current.Settings));

        var window = ShowMainWindow();
        Assert.All(window.KeyBindings, b => Assert.Contains(b.Gesture, Defined(Shortcuts.Current)));
    }

    [AvaloniaFact]
    public async Task On_macOS_the_menu_is_in_the_menu_bar_of_the_system()
    {
        var window = ShowMainWindow();
        window.SetUpMenu(new Shortcuts(DesktopKind.MacOS));
        var menus = window.NativeMenus!;
        Assert.False(window.FindControl<Menu>("MainMenu")!.IsVisible);
        Assert.Equal(["File", "Edit", "View", "Navigate", "Window", "Help"], menus.Window.Items.Cast<NativeMenuItem>().Select(i => i.Header));
        Assert.Equal(["About LogLens", "-", "Settings…"], Headers(menus.Application));

        // Neither Settings nor Exit, nor the lines that were around them.
        Assert.Equal(
            ["Open…", "Open folder…", "Open from remote host…", "Merge files into one view…", "Recent files", "-", "Export…", "-", "Close tab", "Close other tabs"],
            Headers(Menu("File")));
        Assert.Equal(["Keyboard shortcuts", "Show the first-run hints again"], Headers(Menu("Help")));

        // The system listens for the keys with Cmd, the window for the others: none twice.
        Assert.Equal(new KeyGesture(Key.O, KeyModifiers.Meta), Item("File", "Open…").Gesture);
        Assert.Null(Item("Navigate", "Next tab").Gesture);
        Assert.Equal(["Ctrl+Tab", "Ctrl+Shift+Tab"], window.KeyBindings.Select(b => b.Gesture.ToString()));

        Assert.False(Item("Edit", "Find…").IsEnabled);
        Assert.Null(Item("View", "Format").Menu);
        await ViewModel.OpenAsync([WriteLog("api_server.log")]);
        await WaitFor(() => ViewModel.CurrentLog is { IsLoading: false });
        Dispatcher.UIThread.RunJobs();
        Assert.True(Item("Edit", "Find…").IsEnabled);
        Assert.Equal("1  api_server.log", Headers(Item("File", "Recent files").Menu!)[0]);
        Assert.True(((NativeMenuItem)Item("View", "Format").Menu!.Items[0]).IsChecked);

        Choose(Item("Edit", "Find…"));
        Assert.True(ViewModel.CurrentLog!.FindBarVisible);

        var wrap = Item("View", "Wrap long messages");
        Choose(wrap);
        Assert.True(Settings.Current.WrapMessages);
        Assert.True(wrap.IsChecked);

        // A dialog has the keyboard to itself, as with the menu in the window.
        Choose((NativeMenuItem)menus.Application.Items[0]);
        Assert.NotNull(window.Dialogs.Current);
        Assert.False(Item("File", "Open…").IsEnabled);
        Assert.False(((NativeMenuItem)menus.Application.Items[^1]).IsEnabled);
        Press(window, Key.Escape);
        Assert.True(Item("File", "Open…").IsEnabled);

        NativeMenu Menu(string menu) => menus.Window.Items.Cast<NativeMenuItem>().Single(i => i.Header == menu).Menu!;

        NativeMenuItem Item(string menu, string header) => Menu(menu).Items.Where(i => i is not NativeMenuItemSeparator).Cast<NativeMenuItem>().Single(i => i.Header == header);

        static List<string> Headers(NativeMenu menu) => [.. menu.Items.Select(i => i is NativeMenuItemSeparator ? "-" : ((NativeMenuItem)i).Header!)];
    }

    [AvaloniaFact]
    public async Task A_file_the_desktop_hands_over_is_opened_here()
    {
        var window = ShowMainWindow();
        window.WindowState = WindowState.Minimized;
        var file = await window.StorageProvider.TryGetFileFromPathAsync(WriteLog("a.log"));
        window.HandleActivation(new FileActivatedEventArgs([file!]));
        await WaitFor(() => ViewModel.Tabs.Count == 1);
        Assert.Equal(WindowState.Normal, window.WindowState);

        window.HandleActivation(new ProtocolActivatedEventArgs(new Uri("sftp://host/var/log/app.log"))); // a web page must not connect anywhere
        window.HandleActivation(new ProtocolActivatedEventArgs(new Uri(WriteLog("b c.log"))));
        await WaitFor(() => ViewModel.Tabs.Count == 2);
        Assert.Equal("b c.log", ViewModel.CurrentLog!.Document.FileName);
        Assert.Null(window.Dialogs.Current);

        window.WindowState = WindowState.Minimized;
        window.HandleActivation(new ActivatedEventArgs(ActivationKind.Background));
        Assert.Equal(WindowState.Minimized, window.WindowState);
        window.HandleActivation(new ActivatedEventArgs(ActivationKind.Reopen));
        Assert.Equal(WindowState.Normal, window.WindowState);
    }

    [AvaloniaFact]
    public async Task Alt_and_a_letter_nothing_has_types_nothing()
    {
        var (window, _) = await Open(WriteLog("a.log"));
        Press(window, Shortcuts.Current.GoTo.Key, (RawInputModifiers)Shortcuts.Current.GoTo.KeyModifiers);
        Assert.NotNull(window.Dialogs.Current);

        // X11 sends the letter as text when nothing took the key.
        var taken = false;
        window.AddHandler(InputElement.KeyDownEvent, (_, e) => taken = e.Handled, Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        Press(window, Key.F, RawInputModifiers.Alt);
        Assert.True(taken);
        Press(window, Key.F);
        Assert.False(taken);
        Press(window, Key.Q, RawInputModifiers.Alt | RawInputModifiers.Control); // AltGr on some systems
        Assert.False(taken);
    }

    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public async Task High_contrast_has_outlined_badges_and_an_opaque_selection(ThemePreference theme)
    {
        var path = Path.Combine(Folder, "levels.log");
        File.WriteAllLines(path, new[] { "INF", "WRN", "ERR", "FTL", "DBG", "VRB" }.Select((l, i) => $"2026-11-13 10:15:0{i}.000 +00:00 [{l}] Order {i} shipped"));
        var (window, view) = await Open(path, theme);
        Application.Current!.RequestedThemeVariant = theme == ThemePreference.Dark ? ThemeService.HighContrastDark : ThemeService.HighContrastLight;
        Render(window, $"contrast-{theme}");

        var look = new LogRowLook(window.ActualThemeVariant, FontFamilyOf(view), Grid(view).Metrics);
        Assert.True(look.HighContrast);
        Assert.All(Enum.GetValues<LogLevel>(), level => Assert.Null(look.BadgeFill(level)));
        Assert.NotNull(look.Ink(selected: false).BadgeOutline);
        Assert.Equal(1, look.Selected.Opacity);
        Assert.Equal(255, ((Avalonia.Media.ISolidColorBrush)look.Selected).Color.A);
        look.Dispose();

        Press(window, Shortcuts.Current.Settings.Key, (RawInputModifiers)Shortcuts.Current.Settings.KeyModifiers);
        Render(window, $"contrast-settings-{theme}");
        window.Dialogs.CloseAll();
    }

    private static Avalonia.Media.FontFamily FontFamilyOf(LogView view) => view.FontFamily;

    private static List<KeyGesture> Defined(Shortcuts keys)
        => [.. typeof(Shortcuts).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.PropertyType == typeof(KeyGesture)).Select(p => (KeyGesture)p.GetValue(keys)!)];

    // What the menu bar of the system does; the interface for it is not public.
    private static void Choose(NativeMenuItem item)
    {
        var bridge = typeof(NativeMenuItem).GetInterfaces().Single(i => i.Name == "INativeMenuItemExporterEventsImplBridge");
        bridge.GetMethod("RaiseClicked")!.Invoke(item, null);
        Dispatcher.UIThread.RunJobs();
    }
}
