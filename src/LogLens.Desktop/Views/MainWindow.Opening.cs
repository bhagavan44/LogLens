using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using LogLens.Core.Diagnostics;
using LogLens.Desktop.Services;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>Opening logs (FR-O1 … FR-O4) and choosing where to save: the pickers of the desktop, the files of a folder, and what is dropped on the window.</summary>
public sealed partial class MainWindow
{
    private static readonly FilePickerFileType LogFiles = new("Log files") { Patterns = ["*.log", "*.txt", "*.clef", "*.json", "*.jsonl", "*.ndjson", "*.xml"] };
    private static readonly FilePickerFileType SettingsFiles = new("Settings (JSON)") { Patterns = ["*.json"] };
    private static readonly FilePickerFileType AllFiles = new("All files") { Patterns = ["*"] };

    private bool _picking;

    /// <summary>The file dialog of the desktop.</summary>
    internal Func<FilePickerOpenOptions, Task<IReadOnlyList<IStorageFile>>> FilePicker { get => field ?? StorageProvider.OpenFilePickerAsync; set; }

    /// <summary>The folder dialog of the desktop.</summary>
    internal Func<FolderPickerOpenOptions, Task<IReadOnlyList<IStorageFolder>>> FolderPicker { get => field ?? StorageProvider.OpenFolderPickerAsync; set; }

    /// <summary>The save dialog of the desktop.</summary>
    internal Func<FilePickerSaveOptions, Task<IStorageFile?>> SavePicker { get => field ?? StorageProvider.SaveFilePickerAsync; set; }

    private async void OnAddTab(object? sender, EventArgs e) => await PickAndOpenAsync();

    private async void OnEmptyStateOpen(object? sender, EventArgs e) => await PickAndOpenAsync();

    private async void OnEmptyStateOpenFolder(object? sender, EventArgs e) => await PickFolderAndOpenAsync();

    private void OnRecentFileRequested(object? sender, string path) => Open([path]);

    private void OnCancelLoad(object? sender, RoutedEventArgs e) => ViewModel.CancelLoad();

    /// <summary>
    /// macOS doesn't start LogLens again for a file opened in the Finder, but tells the one that runs. The same event comes for the file it
    /// was started with, and for a click on its icon in the Dock.
    /// </summary>
    internal async void HandleActivation(ActivatedEventArgs e)
    {
        if (e.Kind is not (ActivationKind.File or ActivationKind.OpenUri or ActivationKind.Reopen))
        {
            return; // only another window lost or got the focus
        }

        BringToFront();
        switch (e)
        {
            case FileActivatedEventArgs { Files: var items }:
                var paths = LocalPaths(items);
                await ViewModel.OpenAsync(paths.Usable);
                NameUnreachable(paths.Unreachable);
                break;
            case ProtocolActivatedEventArgs { Uri: { IsAbsoluteUri: true, IsFile: true } uri }: // no other link opens anything
                await ViewModel.OpenAsync([uri.LocalPath]);
                break;
        }
    }

    // ---------------------------------------------------------------- pickers

    /// <summary>File ▸ Open: one or more files, each in a tab of its own (FR-O2).</summary>
    private async Task PickAndOpenAsync()
    {
        var paths = LocalPaths(await PickAsync(() => PickFilesAsync("Open log files")));
        await ViewModel.OpenAsync(paths.Usable);
        NameUnreachable(paths.Unreachable);
    }

    /// <summary>File ▸ Merge files: two or more files in one view ordered by time (FR-O4).</summary>
    private async Task PickAndMergeAsync()
    {
        var picked = await PickAsync(() => PickFilesAsync("Merge log files"));
        if (picked.Count == 1)
        {
            ViewModel.Notice = new Notice(NoticeSeverity.Informational, "Choose two or more files", $"A merged view combines several files. Select them together in the file dialog ({Shortcuts.Current.AddClick}).");
            return;
        }

        var paths = LocalPaths(picked);
        if (paths.Usable.Count > 0)
        {
            await ViewModel.OpenMergedAsync(paths.Usable);
        }

        NameUnreachable(paths.Unreachable);
    }

    /// <summary>File ▸ Open folder (FR-O3).</summary>
    private async Task PickFolderAndOpenAsync()
        => await OpenFolderAsync(await PickAsync(async () => await FolderPicker(new FolderPickerOpenOptions { Title = "Open folder" })));

    private async Task<IReadOnlyList<IStorageItem>> PickFilesAsync(string title)
        => await FilePicker(new FilePickerOpenOptions { Title = title, AllowMultiple = true, FileTypeFilter = [LogFiles, AllFiles] });

    /// <summary>
    /// Shows one picker at a time; nothing is picked when it is cancelled. On Linux it comes from the desktop, and there may be none: a notice
    /// then says what to do instead.
    /// </summary>
    private async Task<IReadOnlyList<IStorageItem>> PickAsync(Func<Task<IReadOnlyList<IStorageItem>>> pick)
    {
        if (_picking)
        {
            return [];
        }

        _picking = true;
        try
        {
            return await pick();
        }
        catch (Exception ex) when (!CrashPolicy.IsCorrupting(ex))
        {
            _log.Error(ex, "The file dialog of the desktop failed");
            ViewModel.Notice = new Notice(
                NoticeSeverity.Error,
                "The file dialog can't be shown",
                "This desktop has no file dialog that LogLens can use. Drop files or a folder on the window instead, or start LogLens with the files on its command line.");
            return [];
        }
        finally
        {
            _picking = false;
        }
    }

    /// <summary>
    /// Asks for a file to write; null when the user changed their mind. The dialog of the desktop asks before a file is replaced. No extension or
    /// file type is given: Avalonia would add the extension to a name typed without one after that question, and so replace another file.
    /// </summary>
    /// <exception cref="IOException">No file can be chosen; the message says why.</exception>
    internal Task<string?> PickSavePathAsync(string title, string suggestedName)
        => PickOneAsync(() => SavePicker(new FilePickerSaveOptions { Title = title, SuggestedFileName = suggestedName, ShowOverwritePrompt = true }));

    /// <summary>Asks for a settings file to import (FR-P4); null when the user changed their mind.</summary>
    /// <exception cref="IOException">No file can be chosen; the message says why.</exception>
    internal Task<string?> PickSettingsFileAsync()
        => PickOneAsync(async () => (await FilePicker(new FilePickerOpenOptions { Title = "Import settings", FileTypeFilter = [SettingsFiles, AllFiles] })).FirstOrDefault());

    private async Task<string?> PickOneAsync(Func<Task<IStorageFile?>> pick)
    {
        if (_picking)
        {
            return null;
        }

        _picking = true;
        IStorageFile? file;
        try
        {
            file = await pick();
        }
        catch (Exception ex) when (!CrashPolicy.IsCorrupting(ex))
        {
            _log.Error(ex, "The file dialog of the desktop failed");
            throw new IOException("This desktop has no file dialog that LogLens can use.", ex);
        }
        finally
        {
            _picking = false;
        }

        return file is null ? null : file.TryGetLocalPath() ?? throw new IOException($"{file.Name} has no path on this computer. Choose another folder.");
    }

    /// <summary>Lists the log files of a picked or dropped folder to open in tabs or merge into one view.</summary>
    private async Task OpenFolderAsync(IReadOnlyList<IStorageItem> picked)
    {
        var (folders, unreachable) = LocalPaths(picked);
        if (folders.Count == 0)
        {
            NameUnreachable(unreachable);
            return;
        }

        var dialog = new OpenFolderDialog(folders[0], _folderPatterns);
        var result = await Dialogs.ShowAsync(dialog);
        _folderPatterns = dialog.Patterns;
        switch (result)
        {
            case DialogResult.Primary:
                await ViewModel.OpenAsync(dialog.ChosenPaths);
                break;
            case DialogResult.Secondary:
                await ViewModel.OpenMergedAsync(dialog.ChosenPaths);
                break;
        }
    }

    // ---------------------------------------------------------------- drag and drop (FR-O1, FR-O3)

    // Nothing can be dropped behind a dialog, and text or a link is no log file.
    private void OnDragOver(object? sender, DragEventArgs e)
        => e.DragEffects = Dialogs.Current is null && e.DataTransfer.TryGetFiles() is { Length: > 0 } ? DragDropEffects.Copy : DragDropEffects.None;

    /// <summary>Dropped files open in tabs; a dropped folder offers its log files, after the files when both were dropped.</summary>
    private async void OnDrop(object? sender, DragEventArgs e)
    {
        if (Dialogs.Current is not null || e.DataTransfer.TryGetFiles() is not { Length: > 0 } items)
        {
            return;
        }

        // Read before the first await: the data of a drop is gone afterwards.
        IReadOnlyList<IStorageItem> folders = [.. items.OfType<IStorageFolder>()];
        var paths = LocalPaths([.. items.OfType<IStorageFile>()]);
        await ViewModel.OpenAsync(paths.Usable);
        NameUnreachable(paths.Unreachable);
        if (folders.Count > 0 && Dialogs.Current is null)
        {
            await OpenFolderAsync(folders);
        }
    }

    /// <summary>The paths of what was picked or dropped. A desktop can offer items that have none (a phone, a cloud drive): the first is named.</summary>
    private static (IReadOnlyList<string> Usable, string? Unreachable) LocalPaths(IReadOnlyList<IStorageItem> items)
        => ([.. items.Select(item => item.TryGetLocalPath()).OfType<string>()], items.FirstOrDefault(item => item.TryGetLocalPath() is null)?.Name);

    private void NameUnreachable(string? name)
    {
        if (name is not null)
        {
            ViewModel.Notice = new Notice(NoticeSeverity.Error, $"Could not open {name}", "It has no path on this computer. Copy it to a folder and open the copy.");
        }
    }
}
