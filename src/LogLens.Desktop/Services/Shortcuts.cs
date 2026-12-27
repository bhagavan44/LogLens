using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using CommunityToolkit.Mvvm.Input;

namespace LogLens.Desktop.Services;

/// <summary>The keyboard shortcuts of the menus (UX-1), in one place, with Cmd instead of Ctrl on macOS.</summary>
internal static class Shortcuts
{
    /// <summary>The modifier of commands, and of clicks that add to a selection.</summary>
    public static readonly KeyModifiers Command = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;

    public static KeyGesture Open { get; } = new(Key.O, Command);

    public static KeyGesture OpenFolder { get; } = new(Key.O, Command | KeyModifiers.Shift);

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

    // Handled by the event grid; here for the menus that show them.

    public static KeyGesture Copy { get; } = new(Key.C, Command);

    public static KeyGesture CopyRaw { get; } = new(Key.C, Command | KeyModifiers.Shift);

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
