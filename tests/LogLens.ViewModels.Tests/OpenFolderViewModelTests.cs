using LogLens.ViewModels;

namespace LogLens.ViewModels.Tests;

public sealed class OpenFolderViewModelTests
{
    private static readonly DateTime Changed = new(2026, 11, 13, 10, 15, 0);

    private readonly List<(string Patterns, bool Subfolders)> _scans = [];
    private Func<string, FolderFile[]> _files = _ => [File("b.log"), File("a.log"), File("C.log")];

    [Fact]
    public async Task Lists_the_files_and_counts_the_chosen_ones()
    {
        // Held until the first check: a scan that ends at once would be over before it.
        using var held = new ManualResetEventSlim();
        var files = _files;
        _files = patterns =>
        {
            held.Wait(TimeSpan.FromSeconds(10));
            return files(patterns);
        };
        using var vm = Create();
        Assert.Equal("Looking for files…", vm.Summary);
        held.Set();
        await vm.WhenScannedAsync();

        Assert.Equal(["b.log", "a.log", "C.log"], vm.Files.Select(f => f.Name));
        Assert.Equal("0 of 3 chosen", vm.Summary);
        Assert.False(vm.CanOpen);

        vm.Choose(vm.Files.Take(1));
        Assert.True(vm.CanOpen);
        Assert.False(vm.CanMerge);

        vm.Choose(vm.Files);
        Assert.True(vm.CanMerge);
        Assert.Equal("3 of 3 chosen", vm.Summary);
        Assert.Equal(["/logs/a.log", "/logs/b.log", "/logs/C.log"], vm.ChosenPaths);
    }

    [Fact]
    public async Task Typing_a_pattern_scans_once_with_the_last_one_and_drops_the_choice()
    {
        using var vm = Create();
        await vm.WhenScannedAsync();
        vm.Choose(vm.Files);

        vm.Patterns = "*.t";
        vm.Patterns = "*.txt";
        await vm.WhenScannedAsync();
        Assert.Equal([("*.log", false), ("*.txt", false)], _scans);
        Assert.False(vm.CanOpen);

        vm.IncludeSubfolders = true;
        await vm.WhenScannedAsync();
        Assert.Equal(("*.txt", true), _scans[^1]);
    }

    [Fact]
    public async Task A_folder_without_logs_and_one_that_cannot_be_read_say_so()
    {
        _files = _ => [];
        using var vm = Create();
        await vm.WhenScannedAsync();
        Assert.Equal("No matching files in this folder.", vm.Summary);

        _files = _ => throw new UnauthorizedAccessException();
        vm.IncludeSubfolders = true;
        await vm.WhenScannedAsync();
        Assert.Equal("Access to this folder was denied.", vm.Error);

        _files = _ => throw new IOException("Input/output error");
        vm.IncludeSubfolders = false;
        await vm.WhenScannedAsync();
        Assert.Equal("This folder can't be read: Input/output error", vm.Error);

        _files = _ => [File("a.log")];
        vm.IncludeSubfolders = true;
        await vm.WhenScannedAsync();
        Assert.False(vm.HasError);
        Assert.Single(vm.Files);
    }

    [Fact]
    public async Task Closing_the_dialog_cancels_the_scan()
    {
        var running = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var vm = new OpenFolderViewModel("/logs", "*.log", (_, _, token) =>
        {
            running.SetResult();
            token.WaitHandle.WaitOne(TimeSpan.FromSeconds(10));
            token.ThrowIfCancellationRequested();
            return [File("late.log")];
        });
        await running.Task;

        vm.Dispose();
        await vm.WhenScannedAsync();

        Assert.Empty(vm.Files);
        Assert.False(vm.HasError);
    }

    [Fact]
    public void A_file_is_described_with_its_name_size_and_time()
        => Assert.StartsWith("a.log, 2.0 KB, changed 2026", File("a.log").Description, StringComparison.Ordinal);

    private static FolderFile File(string name) => new("/logs/" + name, name, 2048, Changed);

    private OpenFolderViewModel Create() => new("/logs", "*.log", (patterns, subfolders, _) =>
    {
        _scans.Add((patterns, subfolders));
        return _files(patterns);
    });
}
