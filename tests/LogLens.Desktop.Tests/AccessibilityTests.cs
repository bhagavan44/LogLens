using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LogLens.Core.Settings;
using LogLens.Desktop.Services;
using LogLens.Desktop.Views;

namespace LogLens.Desktop.Tests;

/// <summary>UX-5: everything that takes the keyboard has a name and is reached with it, and text stands out from what it is on.</summary>
public sealed class AccessibilityTests : LogViewTest
{
    private static List<string> Unnamed(Window window)
        => [.. window.GetVisualDescendants().OfType<Control>()
            .Where(c => c.Focusable && KeyboardNavigation.GetIsTabStop(c) && c.IsEffectivelyVisible && c.IsEffectivelyEnabled)
            .Where(c => string.IsNullOrWhiteSpace(ControlAutomationPeer.CreatePeerForElement(c).GetName()))
            .Select(c => $"{c.GetType().Name} {c.Name} in {c.FindAncestorOfType<UserControl>()?.GetType().Name}")
            .Distinct()];

    [AvaloniaFact]
    public async Task What_takes_the_keyboard_in_the_window_has_a_name()
    {
        var (window, view) = await Open(WriteStructuredLog());

        var found = Unnamed(window);
        ViewModel.CurrentLog!.FindBarVisible = true;
        ViewModel.CurrentLog.DetailView = ViewModels.DetailView.Statistics;
        Dispatcher.UIThread.RunJobs();
        found.AddRange(Unnamed(window));
        Grid(view).Focus();
        Press(window, Key.B, Avalonia.Input.RawInputModifiers.Control);
        ViewModel.CurrentLog.DetailView = ViewModels.DetailView.Bookmarks;
        Dispatcher.UIThread.RunJobs();
        found.AddRange(Unnamed(window));

        Assert.Empty(found);
    }

    [AvaloniaFact]
    public async Task What_takes_the_keyboard_in_the_dialogs_has_a_name()
    {
        var (window, _) = await Open(WriteStructuredLog());
        var found = new List<string>();

        var shortcuts = Shortcuts.Current;
        foreach (var key in new[] { shortcuts.Settings, shortcuts.GoTo, shortcuts.Export, shortcuts.FindAll, shortcuts.Help, shortcuts.OpenRemote })
        {
            Press(window, key.Key, (RawInputModifiers)key.KeyModifiers);
            await WaitFor(() => window.GetVisualDescendants().OfType<AppDialog>().Any());
            var dialog = window.GetVisualDescendants().OfType<AppDialog>().Last();

            if (dialog is SettingsDialog)
            {
                var sections = dialog.GetVisualDescendants().OfType<ListBox>().First();
                for (var i = 0; i < sections.ItemCount; i++)
                {
                    sections.SelectedIndex = i;
                    Dispatcher.UIThread.RunJobs();
                    found.AddRange(Unnamed(window));
                }
            }

            found.AddRange(Unnamed(window));
            Press(window, Key.Escape);
            await WaitFor(() => !window.GetVisualDescendants().OfType<AppDialog>().Any());
        }

        Assert.Empty(found);
    }

    [AvaloniaFact]
    public async Task The_column_menu_is_reached_with_the_keyboard()
    {
        var (window, view) = await Open(WriteStructuredLog());

        Grip(view, "TimeGrip").Focus(NavigationMethod.Tab);
        Press(window, Key.Apps);

        Assert.True(view.FindControl<Border>("Header")!.ContextFlyout!.IsOpen);
    }

    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public void Text_has_a_contrast_of_at_least_4_5_to_1(ThemePreference theme)
    {
        var window = ShowMainWindow(theme);
        Color Of(string key)
            => window.TryFindResource(key, window.ActualThemeVariant, out var found) && found is ISolidColorBrush brush
                ? brush.Color
                : throw new InvalidOperationException(key);

        var surface = Of("SolidBackgroundFillColorBaseBrush");
        var list = Over(Of("LayerFillColorDefaultBrush"), surface);
        var button = Over(Of("ButtonBackground"), surface);
        var failures = new List<string>();
        void Check(string what, Color text, Color background)
        {
            var ratio = Ratio(Over(text, background), background);
            if (ratio < 4.5)
            {
                failures.Add($"{what}: {ratio:0.00}");
            }
        }

        foreach (var name in new[] { "TextFillColorPrimaryBrush", "TextFillColorSecondaryBrush", "SystemFillColorSuccessBrush", "SystemFillColorCautionBrush", "SystemFillColorCriticalBrush" })
        {
            Check($"{name} on the window", Of(name), surface);
            Check($"{name} on the list", Of(name), list);
        }

        Check("a button", Of("ButtonForeground"), button);
        Check("a link", Of("HyperlinkButtonForeground"), surface);
        foreach (var tint in new[] { "Warning", "Error", "Fatal" })
        {
            var row = Over(Of($"LogRow{tint}TintBrush"), list);
            Check($"primary text of a {tint} row", Of("TextFillColorPrimaryBrush"), row);
            Check($"secondary text of a {tint} row", Of("TextFillColorSecondaryBrush"), row);
        }

        foreach (var level in new[] { "Unknown", "Verbose", "Debug", "Information", "Warning", "Error", "Fatal" })
        {
            Check($"{level} badge", Of($"LevelBadge{level}TextBrush"), Of($"LevelBadge{level}Brush"));
        }

        Assert.Empty(failures);
    }

    private static Color Over(Color top, Color under)
    {
        byte Mix(byte a, byte b) => (byte)Math.Round(((a * top.A) + (b * (255 - top.A))) / 255.0);
        return Color.FromRgb(Mix(top.R, under.R), Mix(top.G, under.G), Mix(top.B, under.B));
    }

    private static double Ratio(Color a, Color b)
    {
        static double Channel(byte value)
        {
            var c = value / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        static double Luminance(Color c) => (0.2126 * Channel(c.R)) + (0.7152 * Channel(c.G)) + (0.0722 * Channel(c.B));
        var (x, y) = (Luminance(a), Luminance(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }
}
