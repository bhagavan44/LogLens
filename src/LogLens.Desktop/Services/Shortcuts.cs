using System.Globalization;
using System.Text;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using CommunityToolkit.Mvvm.Input;

namespace LogLens.Desktop.Services;

/// <summary>A line of the keyboard shortcut list.</summary>
/// <param name="Action">What the keys do.</param>
/// <param name="Keys">The keys, as the platform writes them.</param>
/// <param name="Gestures">The same as gestures; empty for keys that no menu has.</param>
internal sealed record ShortcutInfo(string Action, string Keys, IReadOnlyList<KeyGesture> Gestures)
{
    /// <summary>What a screen reader says for the line.</summary>
    public string Description => $"{Action}: {Keys}";
}

/// <summary>The desktops whose own shortcuts and conventions LogLens keeps clear of.</summary>
internal enum DesktopKind
{
    Windows,
    Linux,
    MacOS,
}

/// <summary>
/// The keyboard shortcuts of the menus (UX-1), in one place. They are the ones of the WinUI app, except where the desktop has its own use for
/// the keys. On macOS, Cmd takes the place of Ctrl, and commands that have a function key elsewhere get a letter: on Mac keyboards these keys
/// change the volume and the like. On Linux, KDE and Xfce switch workspaces with Ctrl+F1 to Ctrl+F4 and more.
/// </summary>
internal sealed class Shortcuts
{
    public Shortcuts(DesktopKind desktop)
    {
        Desktop = desktop;
        Command = IsMac ? KeyModifiers.Meta : KeyModifiers.Control;
        KeyGesture For(KeyGesture usual, KeyGesture mac) => IsMac ? mac : usual;

        Open = new(Key.O, Command);
        OpenFolder = new(Key.O, Command | KeyModifiers.Shift);
        OpenRemote = new(Key.R, Command | KeyModifiers.Shift);
        CloseTab = new(Key.W, Command);
        FocusQuery = new(Key.L, Command);
        Find = new(Key.F, Command);
        FindNext = For(new(Key.F3), new(Key.G, Command));
        FindPrevious = For(new(Key.F3, KeyModifiers.Shift), new(Key.G, Command | KeyModifiers.Shift));
        FindAll = new(Key.F, Command | KeyModifiers.Shift);
        GoTo = For(new(Key.G, Command), new(Key.J, Command));
        Tail = new(Key.T, Command);
        PauseTail = new(Key.P, Command | KeyModifiers.Shift);
        Refresh = For(new(Key.F5), new(Key.R, Command));
        DetailPane = For(new(Key.D, Command), new(Key.I, Command)); // Cmd+D bookmarks, as in a browser
        NextProblem = new(Key.E, Command);
        PreviousProblem = new(Key.E, Command | KeyModifiers.Shift);
        Export = new(Key.S, Command);
        ToggleBookmark = desktop switch
        {
            DesktopKind.MacOS => new(Key.D, Command),
            DesktopKind.Linux => new(Key.B, Command),
            _ => new(Key.F2, Command),
        };
        NextBookmark = For(new(Key.F2), new(Key.B, Command));
        PreviousBookmark = For(new(Key.F2, KeyModifiers.Shift), new(Key.B, Command | KeyModifiers.Shift));
        Settings = new(Key.OemComma, Command);
        Help = For(new(Key.F1), new(Key.OemQuestion, Command)); // the "/" key; with Shift it is the system's own search in the Help menu
        SelectAll = new(Key.A, Command);
        Copy = new(Key.C, Command);
        CopyRaw = new(Key.C, Command | KeyModifiers.Shift);
        List = CreateList();
    }

    /// <summary>The shortcuts on this system. Tests set them, to press the same keys everywhere.</summary>
    public static Shortcuts Current { get; internal set; } = new(
        OperatingSystem.IsMacOS() ? DesktopKind.MacOS : OperatingSystem.IsWindows() ? DesktopKind.Windows : DesktopKind.Linux);

    public DesktopKind Desktop { get; }

    private bool IsMac => Desktop == DesktopKind.MacOS;

    /// <summary>The modifier of commands, and of clicks that add to a selection.</summary>
    public KeyModifiers Command { get; }

    /// <summary>What to do with the mouse to add something to a selection.</summary>
    public string AddClick => IsMac ? "Cmd+click" : "Ctrl+click";

    public KeyGesture Open { get; }

    public KeyGesture OpenFolder { get; }

    public KeyGesture OpenRemote { get; }

    public KeyGesture CloseTab { get; }

    // Ctrl on macOS too: Cmd+Tab switches between apps there.
    public KeyGesture NextTab { get; } = new(Key.Tab, KeyModifiers.Control);

    public KeyGesture PreviousTab { get; } = new(Key.Tab, KeyModifiers.Control | KeyModifiers.Shift);

    // The log in front (UX-1).

    public KeyGesture FocusQuery { get; }

    public KeyGesture Find { get; }

    public KeyGesture FindNext { get; }

    public KeyGesture FindPrevious { get; }

    public KeyGesture FindAll { get; }

    public KeyGesture GoTo { get; }

    public KeyGesture Tail { get; }

    public KeyGesture PauseTail { get; }

    public KeyGesture Refresh { get; }

    public KeyGesture DetailPane { get; }

    public KeyGesture NextProblem { get; }

    public KeyGesture PreviousProblem { get; }

    public KeyGesture Export { get; }

    public KeyGesture ToggleBookmark { get; }

    public KeyGesture NextBookmark { get; }

    public KeyGesture PreviousBookmark { get; }

    public KeyGesture Settings { get; }

    public KeyGesture Help { get; }

    // Handled by the event grid; here for the menus and the list that show them.

    public KeyGesture SelectAll { get; }

    public KeyGesture Copy { get; }

    public KeyGesture CopyRaw { get; }

    /// <summary>Help ▸ Keyboard shortcuts: every shortcut above, and the keys that work in one place only.</summary>
    public IReadOnlyList<ShortcutInfo> List { get; }

    private ShortcutInfo[] CreateList() =>
    [
        Line("Open files", Open),
        Line("Open folder", OpenFolder),
        Line("Open from remote host", OpenRemote),
        Line("Close tab", CloseTab),
        Line("Next / previous tab", NextTab, PreviousTab),
        Line("Export events", Export),
        Line("Find", Find),
        Line("Next / previous match", FindNext, FindPrevious),
        Line("Find all events containing…", FindAll),
        Line("Filter query", FocusQuery),
        new("Apply the query now / clear it", "Enter / Esc (in the query bar)", []),
        new("Choose a suggestion and write it; Esc closes the list", "↓ ↑, then Enter or Tab (in the query bar)", []),
        Line("Go to event number or time", GoTo),
        Line("Next / previous warning or error", NextProblem, PreviousProblem),
        Line("Toggle bookmark", ToggleBookmark),
        Line("Next / previous bookmark", NextBookmark, PreviousBookmark),
        Line("Tail: show new events as they are written", Tail),
        Line("Pause / resume the tail", PauseTail),
        Line("Refresh: read what was written since", Refresh),
        Line("Hide or show the details pane", DetailPane),
        new("Move through events (Shift extends the selection)", "↑ ↓ PgUp PgDn Home End", []),
        Line("Select all events", SelectAll),
        Line("Copy rows / original lines", Copy, CopyRaw),
        new("Row menu", IsMac ? "Shift+F10, or click with Ctrl" : "Shift+F10 or the Menu key", []),
        Line("Settings", Settings),
        Line("This list", Help),
    ];

    private ShortcutInfo Line(string action, params KeyGesture[] gestures) => new(action, string.Join(" / ", gestures.Select(Text)), gestures);

    /// <summary>
    /// Makes <paramref name="gesture"/> run <paramref name="item"/> from anywhere in <paramref name="window"/>, and shows it in the menu. While
    /// the item is disabled, or <paramref name="canRun"/> says no, the key press goes on to the focused control. (The HotKey of a menu item
    /// would do the first two, but not see that its menu is disabled: a closed menu has no part in the window.)
    /// </summary>
    public static void Assign(Window window, MenuItem item, KeyGesture gesture, Func<bool> canRun)
    {
        item.InputGesture = gesture;
        window.KeyBindings.Add(new KeyBinding
        {
            Gesture = gesture,
            Command = new RelayCommand(() => item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)), () => item.IsEnabled && canRun()),
        });
    }

    /// <summary>How the desktop writes <paramref name="gesture"/>: <c>Ctrl+Shift+O</c>, or <c>⇧⌘O</c> on macOS.</summary>
    public string Text(KeyGesture gesture)
    {
        if (!IsMac)
        {
            return gesture.ToString("p", CultureInfo.CurrentCulture);
        }

        // Avalonia has the symbols too, but in another order and with plus signs between them.
        var text = new StringBuilder();
        foreach (var (modifier, symbol) in ((KeyModifiers, char)[])[(KeyModifiers.Control, '⌃'), (KeyModifiers.Alt, '⌥'), (KeyModifiers.Shift, '⇧'), (KeyModifiers.Meta, '⌘')])
        {
            if (gesture.KeyModifiers.HasFlag(modifier))
            {
                text.Append(symbol);
            }
        }

        return text.Append(new KeyGesture(gesture.Key).ToString("p", CultureInfo.CurrentCulture)).ToString();
    }
}
