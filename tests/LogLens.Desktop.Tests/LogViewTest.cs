using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LogLens.Core.Settings;
using LogLens.Desktop.Views;

namespace LogLens.Desktop.Tests;

/// <summary>Base of the tests of an open log: opens one, and finds and uses its parts.</summary>
public abstract class LogViewTest : UiTest
{
    private protected async Task<(MainWindow Window, LogView View)> Open(string path, ThemePreference theme = ThemePreference.Light)
    {
        var window = ShowMainWindow(theme);
        await ViewModel.OpenAsync([path]);
        await WaitFor(() => ViewModel.CurrentLog is { IsLoading: false } or { IsFollowing: true });
        Dispatcher.UIThread.RunJobs();
        return (window, View(window));
    }

    /// <summary>An event of every level, with a context and a few exceptions.</summary>
    private protected string WriteStructuredLog()
    {
        string[] levels = ["Information", "Warning", "Error", "Fatal", "Debug", "Verbose"];
        var path = Path.Combine(Folder, "orders.clef");
        File.WriteAllLines(path, Enumerable.Range(1, 20).Select(i =>
        {
            var level = levels[(i - 1) % levels.Length];
            var context = i % 2 == 1 ? "Orders.Api" : "Orders.Payment";
            var exception = level is "Error" or "Fatal" ? ",\"@x\":\"System.InvalidOperationException: Declined\"" : string.Empty;
            return $"{{\"@t\":\"2026-11-13T10:15:{i:00}.000Z\",\"@l\":\"{level}\",\"@m\":\"Order {i} -> shipped\",\"SourceContext\":\"{context}\"{exception}}}";
        }));
        return path;
    }

    private protected static LogView View(MainWindow window) => Assert.IsType<LogView>(window.FindControl<ContentControl>("LogHost")!.Content);

    private protected static LogGrid Grid(LogView view) => view.FindControl<LogGrid>("EventGrid")!;

    private protected static ColumnGrip Grip(LogView view, string name) => view.FindControl<ColumnGrip>(name)!;

    private protected static TextBlock Header(LogView view, string name) => view.FindControl<TextBlock>(name)!;

    private protected static Point Centre(Control control, Window window)
        => control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;

    /// <summary>A part of the view, by its name in the XAML of the control it is in.</summary>
    private protected static T Part<T>(Visual root, string name)
        where T : Control
        => root.GetVisualDescendants().OfType<T>().Single(c => c.Name == name);

    /// <summary>Clicks a control, wherever it is, with the left button.</summary>
    private protected static void Click(Window window, Control control)
    {
        var at = Centre(control, window);
        window.MouseMove(at);
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private protected static void Press(Window window, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPress(key, modifiers, PhysicalKey.None, null);
        window.KeyRelease(key, modifiers, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }

    // Headless Avalonia gives a file only when it is there, and a file to save to may not be.
    private protected static async Task<IStorageFile?> SaveTarget(MainWindow window, string path)
    {
        var folder = await window.StorageProvider.TryGetFolderFromPathAsync(Path.GetDirectoryName(path)!);
        var existed = File.Exists(path);
        var file = existed ? await window.StorageProvider.TryGetFileFromPathAsync(path) : await folder!.CreateFileAsync(Path.GetFileName(path));
        if (!existed)
        {
            File.Delete(path);
        }

        return file;
    }
}
