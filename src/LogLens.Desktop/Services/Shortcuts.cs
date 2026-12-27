using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;

namespace LogLens.Desktop.Services;

/// <summary>The keyboard shortcuts of the menus (UX-1), in one place, with Cmd instead of Ctrl on macOS.</summary>
internal static class Shortcuts
{
    /// <summary>The modifier of commands, and of clicks that add to a selection.</summary>
    public static readonly KeyModifiers Command = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control;

    public static KeyGesture Open { get; } = new(Key.O, Command);

    public static KeyGesture CloseTab { get; } = new(Key.W, Command);

    // Ctrl on macOS too: Cmd+Tab switches between apps there.
    public static KeyGesture NextTab { get; } = new(Key.Tab, KeyModifiers.Control);

    public static KeyGesture PreviousTab { get; } = new(Key.Tab, KeyModifiers.Control | KeyModifiers.Shift);

    /// <summary>Makes <paramref name="gesture"/> run <paramref name="item"/> from anywhere in the window, and shows it in the menu.</summary>
    public static void Assign(MenuItem item, KeyGesture gesture)
    {
        item.HotKey = gesture;
        item.InputGesture = gesture;
    }

    /// <summary>How the platform writes <paramref name="gesture"/>: <c>Ctrl+O</c>, or <c>⌘O</c> on macOS.</summary>
    public static string Text(KeyGesture gesture) => gesture.ToString("p", CultureInfo.CurrentCulture);
}
