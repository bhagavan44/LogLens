using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using CommunityToolkit.Mvvm.Input;

namespace LogLens.Desktop.Services;

/// <summary>A line of the keyboard shortcut list.</summary>
/// <param name="Action">What the keys do.</param>
/// <param name="Keys">The keys, as the platform writes them.</param>
internal sealed record ShortcutInfo(string Action, string Keys)
{
    public ShortcutInfo(string action, params KeyGesture[] gestures)
        : this(action, string.Join(" / ", gestures.Select(Shortcuts.Text))) => Gestures = gestures;

    public IReadOnlyList<KeyGesture> Gestures { get; } = [];

    /// <summary>What a screen reader says for the line.</summary>
    public string Description => $"{Action}: {Keys}";
}

/// <summary>The keyboard shortcuts of the menus (UX-1), in one place, with Cmd instead of Ctrl on macOS.</summary>
internal static class Shortcuts
{
    /// <summary>The modifier of commands, and of clicks that add to a selection.</summary>
    public static readonly KeyModifiers Command = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;

    public static KeyGesture Open { get; } = new(Key.O, Command);

    public static KeyGesture OpenFolder { get; } = new(Key.O, Command | KeyModifiers.Shift);

    public static KeyGesture OpenRemote { get; } = new(Key.R, Command | KeyModifiers.Shift);

    public static KeyGesture CloseTab { get; } = new(Key.W, Command);

    // Ctrl on macOS too: Cmd+Tab switches between apps there.
    public static KeyGesture NextTab { get; } = new(Key.Tab, KeyModifiers.Control);

    public static KeyGesture PreviousTab { get; } = new(Key.Tab, KeyModifiers.Control | KeyModifiers.Shift);

    // The log in front (UX-1).

    public static KeyGesture FocusQuery { get; } = new(Key.L, Command);

    public static KeyGesture Find { get; } = new(Key.F, Command);

    public static KeyGesture FindNext { get; } = new(Key.F3);

    public static KeyGesture FindPrevious { get; } = new(Key.F3, KeyModifiers.Shift);

    public static KeyGesture FindAll { get; } = new(Key.F, Command | KeyModifiers.Shift);

    public static KeyGesture GoTo { get; } = new(Key.G, Command);

    public static KeyGesture Tail { get; } = new(Key.T, Command);

    public static KeyGesture PauseTail { get; } = new(Key.P, Command | KeyModifiers.Shift);

    public static KeyGesture Refresh { get; } = new(Key.F5);

    public static KeyGesture DetailPane { get; } = new(Key.D, Command);

    public static KeyGesture NextProblem { get; } = new(Key.E, Command);

    public static KeyGesture PreviousProblem { get; } = new(Key.E, Command | KeyModifiers.Shift);

    public static KeyGesture Export { get; } = new(Key.S, Command);

    public static KeyGesture ToggleBookmark { get; } = new(Key.F2, Command);

    public static KeyGesture NextBookmark { get; } = new(Key.F2);

    public static KeyGesture PreviousBookmark { get; } = new(Key.F2, KeyModifiers.Shift);

    public static KeyGesture Settings { get; } = new(Key.OemComma, Command);

    public static KeyGesture Help { get; } = new(Key.F1);

    // Handled by the event grid; here for the menus and the list that show them.

    public static KeyGesture SelectAll { get; } = new(Key.A, Command);

    public static KeyGesture Copy { get; } = new(Key.C, Command);

    public static KeyGesture CopyRaw { get; } = new(Key.C, Command | KeyModifiers.Shift);

    /// <summary>Help ▸ Keyboard shortcuts: every shortcut above, and the keys that work in one place only.</summary>
    public static IReadOnlyList<ShortcutInfo> List { get; } =
    [
        new("Open files", Open),
        new("Open folder", OpenFolder),
        new("Open from remote host", OpenRemote),
        new("Close tab", CloseTab),
        new("Next / previous tab", NextTab, PreviousTab),
        new("Export events", Export),
        new("Find", Find),
        new("Next / previous match", FindNext, FindPrevious),
        new("Find all events containing…", FindAll),
        new("Filter query", FocusQuery),
        new("Apply the query now / clear it", "Enter / Esc (in the query bar)"),
        new("Choose a suggestion and write it; Esc closes the list", "↓ ↑, then Enter or Tab (in the query bar)"),
        new("Go to event number or time", GoTo),
        new("Next / previous warning or error", NextProblem, PreviousProblem),
        new("Toggle bookmark", ToggleBookmark),
        new("Next / previous bookmark", NextBookmark, PreviousBookmark),
        new("Tail: show new events as they are written", Tail),
        new("Pause / resume the tail", PauseTail),
        new("Refresh: read what was written since", Refresh),
        new("Hide or show the details pane", DetailPane),
        new("Move through events (Shift extends the selection)", "↑ ↓ PgUp PgDn Home End"),
        new("Select all events", SelectAll),
        new("Copy rows / original lines", Copy, CopyRaw),
        new("Row menu", "Shift+F10 or the Menu key"),
        new("Settings", Settings),
        new("This list", Help),
    ];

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

    /// <summary>How the platform writes <paramref name="gesture"/>: <c>Ctrl+O</c>, or <c>⌘O</c> on macOS.</summary>
    public static string Text(KeyGesture gesture) => gesture.ToString("p", CultureInfo.CurrentCulture);
}
