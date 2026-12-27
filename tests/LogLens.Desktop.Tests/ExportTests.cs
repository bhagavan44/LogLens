using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LogLens.Core.Settings;
using LogLens.Desktop.Views;
using LogLens.ViewModels;

namespace LogLens.Desktop.Tests;

/// <summary>Exporting events (FR-E1).</summary>
public class ExportTests : LogViewTest
{
    private static ExportDialog Dialog(MainWindow window) => window.GetVisualDescendants().OfType<ExportDialog>().Single();

    private string Target => Path.Combine(Folder, "out.txt");

    /// <summary>Opens the dialog on a log of twenty events and has the save dialog answer with <paramref name="path"/>.</summary>
    private async Task<(MainWindow Window, LogView View)> OpenExport(string? path, ThemePreference theme = ThemePreference.Light)
    {
        var (window, view) = await Open(WriteStructuredLog(), theme);
        window.SavePicker = async _ => path is null ? null : await SaveTarget(window, path);
        Press(window, Key.S, RawInputModifiers.Control);
        return (window, view);
    }

    // Headless Avalonia gives a file only when it is there, and a file to save to may not be.
    private static async Task<IStorageFile?> SaveTarget(MainWindow window, string path)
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

    private static void Save(MainWindow window) => Click(window, Part<Button>(window, "PART_Primary"));

    [AvaloniaTheory]
    [InlineData(0, "2026-11-13", ThemePreference.Light)]
    [InlineData(1, "{\"@t\":", ThemePreference.Dark)]
    [InlineData(2, "<!DOCTYPE html>", ThemePreference.Light)]
    [InlineData(3, "{\"@t\":\"2026-11-13T10:15:01.000Z\",\"@l\":\"Information\"", ThemePreference.Light)]
    [InlineData(4, "| ", ThemePreference.Light)]
    public async Task Every_format_is_written(int format, string expected, ThemePreference theme)
    {
        var (window, view) = await OpenExport(Target, theme);
        Part<ComboBox>(window, "FormatBox").SelectedIndex = format;
        Render(window, $"export-{format}-{theme}");
        Save(window);
        await WaitFor(() => ViewModel.Notice is not null);

        Assert.Contains(expected, await File.ReadAllTextAsync(Target, TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.Contains("20 events", ViewModel.Notice!.Title, StringComparison.Ordinal);
        await WaitFor(() => Grid(view).IsKeyboardFocusWithin);
        Render(window, "export-done");

        // The format is offered again.
        Press(window, Key.S, RawInputModifiers.Control);
        Assert.Equal(format, Part<ComboBox>(window, "FormatBox").SelectedIndex);
        Press(window, Key.Escape);
    }

    [AvaloniaFact]
    public async Task Only_the_selected_rows_are_written()
    {
        var (window, view) = await Open(WriteStructuredLog());
        window.SavePicker = _ => SaveTarget(window, Target);
        Grid(view).RevealIndex(3);
        Press(window, Key.Down, RawInputModifiers.Shift);
        Press(window, Key.S, RawInputModifiers.Control);
        Part<ComboBox>(window, "FormatBox").SelectedIndex = 3;
        var selected = Part<RadioButton>(window, "SelectedRadio");
        Assert.Equal("Only the selected rows (2)", selected.Content);
        Click(window, selected);
        Save(window);
        await WaitFor(() => ViewModel.Notice is not null);

        Assert.Equal(2, (await File.ReadAllLinesAsync(Target, TestContext.Current.CancellationToken)).Length);
    }

    [AvaloniaFact]
    public async Task An_open_log_is_never_written_over_and_a_cancelled_save_dialog_stays()
    {
        var path = Path.Combine(Folder, "orders.clef");
        var (window, _) = await OpenExport(path);
        var before = await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);
        Save(window);
        await WaitFor(() => Dialog(window).Error is not null);
        Render(window, "export-open-log");
        Assert.Equal(before, await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        Assert.Null(ViewModel.Notice);

        window.SavePicker = _ => Task.FromResult<IStorageFile?>(null);
        Save(window);
        Dispatcher.UIThread.RunJobs();
        Assert.True(Part<Button>(window, "PART_Primary").IsEnabled);

        window.SavePicker = _ => throw new PlatformNotSupportedException("No portal");
        Save(window);
        await WaitFor(() => Dialog(window).Error is { } error && error.Contains("no file dialog", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public async Task A_file_that_cannot_be_written_is_a_notice()
    {
        var (window, _) = await OpenExport(Target);
        window.SavePicker = async _ =>
        {
            var file = await SaveTarget(window, Target);
            Directory.CreateDirectory(Target); // in the way
            return file;
        };
        Save(window);
        await WaitFor(() => ViewModel.Notice is not null);
        Render(window, "export-failed");

        Assert.Equal(NoticeSeverity.Error, ViewModel.Notice!.Severity);
        Assert.DoesNotContain(Directory.GetFiles(Folder), f => f.EndsWith(".tmp", StringComparison.Ordinal));

    }

    [AvaloniaFact]
    public async Task Escape_stops_the_writing()
    {
        var window = ShowMainWindow();
        var stopped = false;
        var dialog = new ExportDialog(1, 0, default, _ => Task.FromResult<string?>("/logs/out.csv"), async (_, _, progress, cancellation) =>
        {
            progress.Report(0.5);
            try
            {
                await Task.Delay(Timeout.Infinite, cancellation);
            }
            finally
            {
                stopped = true;
            }
        });
        var shown = window.Dialogs.ShowAsync(dialog);
        Dispatcher.UIThread.RunJobs();
        Save(window);
        await WaitFor(() => Part<ProgressBar>(window, "Progress").Value > 0);
        Render(window, "export-progress");
        Assert.False(Part<ComboBox>(window, "FormatBox").IsEffectivelyEnabled);

        Press(window, Key.Escape);
        await WaitFor(() => stopped && shown.IsCompleted);
        Assert.NotEqual(DialogResult.Primary, await shown);
    }
}
