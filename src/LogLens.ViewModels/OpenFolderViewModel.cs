using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using LogLens.Core.Diagnostics;

namespace LogLens.ViewModels;

/// <summary>A log file offered by Open folder, as the list shows it.</summary>
/// <param name="Path">The full path.</param>
/// <param name="Name">The file name; with subfolders, the path below the folder.</param>
public sealed record FolderFile(string Path, string Name, long Length, DateTime LastWriteTime)
{
    public string SizeText => LogViewModel.FormatSize(Length);

    public string WhenText => LastWriteTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture);

    /// <summary>What a screen reader says for the row.</summary>
    public string Description => $"{Name}, {SizeText}, changed {WhenText}";
}

/// <summary>
/// Open folder (FR-O3): the log files of a folder, filtered by a pattern, and the ones chosen to open in tabs or merge. The folder is read off
/// the UI thread, and a newer pattern replaces a scan that is still running.
/// </summary>
public sealed partial class OpenFolderViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan TypingPause = TimeSpan.FromMilliseconds(200);

    private readonly Func<string, bool, CancellationToken, IReadOnlyList<FolderFile>> _scan;
    private CancellationTokenSource? _cancellation;
    private Task _scanning = Task.CompletedTask;
    private IReadOnlyList<FolderFile> _chosen = [];

    /// <param name="folder">The folder.</param>
    /// <param name="patterns">The pattern to start with.</param>
    /// <param name="scan">Lists the files for a pattern, with or without subfolders; runs on a worker thread.</param>
    public OpenFolderViewModel(string folder, string patterns, Func<string, bool, CancellationToken, IReadOnlyList<FolderFile>> scan)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        Folder = folder;
        _scan = scan ?? throw new ArgumentNullException(nameof(scan));
        Patterns = patterns;
        Refresh(TimeSpan.Zero);
    }

    public string Folder { get; }

    /// <summary>Wildcards separated by semicolons.</summary>
    [ObservableProperty]
    public partial string Patterns { get; set; }

    [ObservableProperty]
    public partial bool IncludeSubfolders { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial IReadOnlyList<FolderFile> Files { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial bool IsScanning { get; private set; }

    /// <summary>Why the folder can't be read; null when it can.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    public bool HasError => Error is not null;

    /// <summary>"2 of 14 chosen", or why there is nothing to choose.</summary>
    public string Summary => Files.Count > 0
        ? string.Create(CultureInfo.CurrentCulture, $"{_chosen.Count:N0} of {Files.Count:N0} chosen")
        : IsScanning ? "Looking for files…" : "No matching files in this folder.";

    public bool CanOpen => _chosen.Count >= 1;

    public bool CanMerge => _chosen.Count >= 2;

    /// <summary>The paths of the chosen files, in path order (which is date order for rolling logs).</summary>
    public IReadOnlyList<string> ChosenPaths
        => [.. _chosen.Select(f => f.Path).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ThenBy(p => p, StringComparer.Ordinal)];

    /// <summary>The user chose <paramref name="files"/> in the list.</summary>
    public void Choose(IEnumerable<FolderFile> files)
    {
        _chosen = [.. files];
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(CanOpen));
        OnPropertyChanged(nameof(CanMerge));
    }

    /// <summary>Completes when no scan is waiting or running.</summary>
    public async Task WhenScannedAsync()
    {
        while (!_scanning.IsCompleted)
        {
            await _scanning;
        }
    }

    /// <summary>Stops a scan that is still running.</summary>
    public void Dispose()
    {
        _cancellation?.Cancel();
        _cancellation = null;
    }

    partial void OnPatternsChanged(string value) => Refresh(TypingPause);

    partial void OnIncludeSubfoldersChanged(bool value) => Refresh(TimeSpan.Zero);

    private void Refresh(TimeSpan delay)
    {
        _cancellation?.Cancel();
        _cancellation = new CancellationTokenSource();
        _scanning = ScanAsync(delay, _cancellation.Token);
    }

    private async Task ScanAsync(TimeSpan delay, CancellationToken token)
    {
        IReadOnlyList<FolderFile> files = [];
        string? error = null;
        IsScanning = true;
        try
        {
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, token);
            }

            var (patterns, subfolders) = (Patterns, IncludeSubfolders);
            files = await Task.Run(() => _scan(patterns, subfolders, token), token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return; // a newer scan runs, or the dialog closed
        }
        catch (Exception ex) when (!CrashPolicy.IsCorrupting(ex))
        {
            error = ex is UnauthorizedAccessException or System.Security.SecurityException
                ? "Access to this folder was denied."
                : "This folder can't be read: " + ex.Message;
        }

        if (token.IsCancellationRequested)
        {
            return;
        }

        IsScanning = false;
        Error = error;
        Choose([]);
        Files = files;
    }
}
