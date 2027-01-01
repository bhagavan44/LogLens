using LogLens.Core.Formats;
using LogLens.Core.State;
using LogLens.Core.Streaming;
using LogLens.Infrastructure.Loading;
using LogLens.Infrastructure.State;

namespace LogLens.Infrastructure.Tests;

/// <summary>Open folder (FR-O3), merge view (FR-O4) and what state.json keeps of them.</summary>
public sealed class MergeAndFolderTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("loglens-tests-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Write(string name, string text)
    {
        var path = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    private static string Line(int second, string message) => $"2026-11-13 08:00:{second:00}.000 +00:00 [INF] {message}\n";

    // ------------------------------------------------------------------ folder scan

    [Fact]
    public void Lists_the_matching_files_sorted_by_name()
    {
        Write("log20261114.txt", "x");
        Write("log20261113.txt", "x");
        Write("app.LOG", "x");
        Write("notes.md", "x");

        var files = FolderScanner.Enumerate(_folder);

        Assert.Equal(["app.LOG", "log20261113.txt", "log20261114.txt"], files.Select(f => f.Name));
        Assert.All(files, f => Assert.Equal(1, f.Length));
    }

    [Fact]
    public void Patterns_narrow_the_list_and_subfolders_are_included_on_request()
    {
        Write("a.txt", "x");
        Write("b.log", "x");
        Write(Path.Combine("sub", "c.log"), "x");

        Assert.Equal(["b.log"], FolderScanner.Enumerate(_folder, " *.log ; ").Select(f => f.Name));
        Assert.Equal(["b.log", "c.log"], FolderScanner.Enumerate(_folder, "*.log", includeSubfolders: true).Select(f => f.Name));
    }

    [Fact]
    public void Unusable_patterns_fall_back_to_the_defaults()
    {
        Assert.Equal(FolderScanner.DefaultPatterns.Split(';'), FolderScanner.ParsePatterns("  ;, "));
        Assert.Equal(FolderScanner.DefaultPatterns.Split(';'), FolderScanner.ParsePatterns("a/b"));
        Assert.Equal(["*.log", "app-*.txt"], FolderScanner.ParsePatterns("*.log, app-*.txt;*.LOG"));
    }

    [LinuxFact]
    public void Files_that_differ_only_in_case_are_all_listed()
    {
        Write("app.log", "x");
        Write("App.log", "xx");

        Assert.Equal(["App.log", "app.log"], FolderScanner.Enumerate(_folder, "*.log;app*").Select(f => f.Name));
    }

    [LinuxFact]
    public void A_link_shows_the_size_of_its_file_and_one_that_leads_nowhere_is_left_out()
    {
        Write("app.log", "x");
        File.CreateSymbolicLink(Path.Combine(_folder, "current.log"), Path.Combine(_folder, "app.log"));
        File.CreateSymbolicLink(Path.Combine(_folder, "circle.log"), Path.Combine(_folder, "circle.log"));
        File.CreateSymbolicLink(Path.Combine(_folder, "gone.log"), Path.Combine(_folder, "nowhere.log"));

        var length = new FileInfo(Path.Combine(_folder, "app.log")).Length;
        Assert.Equal([("app.log", length), ("current.log", length)], FolderScanner.Enumerate(_folder).Select(f => (f.Name, f.Length)));
    }

    [Fact]
    public void A_scan_can_be_cancelled_also_where_nothing_matches()
    {
        Write("app.log", "x");
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        Assert.Throws<OperationCanceledException>(() => FolderScanner.Enumerate(_folder, "*.none", includeSubfolders: true, cancelled.Token));
    }

    [Fact]
    public void A_missing_folder_is_reported()
        => Assert.Throws<DirectoryNotFoundException>(() => FolderScanner.Enumerate(Path.Combine(_folder, "nope")));

    // ------------------------------------------------------------------ merged stream

    [Fact]
    public async Task A_merged_stream_delivers_every_files_events_in_time_order_in_one_batch()
    {
        var a = Write("a.txt", Line(0, "a1") + Line(10, "a2"));
        var b = Write("b.txt", Line(5, "b1"));
        await using var stream = new FileLogStreamFactory().OpenMerged([a, b, a]);

        var chunk = Assert.IsType<ChunkBatch>(await stream.ReadAsync(CancellationToken.None).FirstAsync());
        Assert.True(chunk.InitialLoadComplete);
        Assert.Equal(["a1", "b1", "a2"], chunk.Delta.Events.Select(e => e.Message));
        Assert.Equal([a, b], chunk.MergedFiles!.Select(f => f.Path));
        Assert.Equal("UTF-8", chunk.EncodingName);
        Assert.Equal(new FileInfo(a).Length + new FileInfo(b).Length, chunk.FileLength);
    }

    [Fact]
    public async Task A_merged_stream_reads_every_file_with_the_chosen_encoding()
    {
        var western = LogEncodings.Find("windows-1252")!;
        var a = Path.Combine(_folder, "a.txt");
        var b = Path.Combine(_folder, "b.txt");
        File.WriteAllText(a, Line(0, "Müller"), western.Encoding);
        File.WriteAllText(b, Line(5, "Gärtner"), western.Encoding);

        Assert.True((await Single(null)).HasInvalidText);
        var chunk = await Single(western);

        Assert.Equal(["Müller", "Gärtner"], chunk.Delta.Events.Select(e => e.Message));
        Assert.Equal("Windows-1252", chunk.EncodingName);
        Assert.False(chunk.HasInvalidText);

        async Task<ChunkBatch> Single(LogEncoding? encoding)
        {
            await using var stream = new FileLogStreamFactory().OpenMerged([a, b], encoding: encoding);
            return Assert.IsType<ChunkBatch>(await stream.ReadAsync(CancellationToken.None).FirstAsync());
        }
    }

    [Fact]
    public async Task Refresh_and_tail_merge_delayed_writes_and_replace_only_the_truncated_source()
    {
        var a = Write("a.txt", Line(0, "first") + Line(10, "last"));
        var b = Write("b.txt", Line(5, "middle"));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var stream = new MergedLogStream([a, b]);
        await using var reader = stream.ReadAsync(timeout.Token).GetAsyncEnumerator();
        Assert.True((await Next(3)).InitialLoadComplete);

        File.AppendAllText(b, Line(7, "late"));
        File.AppendAllText(a, Line(15, "end"));
        stream.Refresh();
        var update = await Next(5);
        Assert.False(update.InitialLoadComplete);
        Assert.Equal(["first", "middle", "late", "last", "end"], update.Delta.Events.Select(e => e.Message));

        stream.Follow = true;
        File.AppendAllText(b, Line(10, "tie"));
        Assert.Equal(["first", "middle", "late", "last", "tie", "end"], (await Next(6)).Delta.Events.Select(e => e.Message));
        Write("a.txt", Line(9, "replacement"));
        Assert.Equal(["middle", "late", "replacement", "tie"], (await Next(4)).Delta.Events.Select(e => e.Message));

        async Task<ChunkBatch> Next(int count)
        {
            while (await reader.MoveNextAsync())
            {
                if (reader.Current is ChunkBatch chunk && chunk.Delta.Events.Count == count)
                {
                    return chunk;
                }
            }

            throw new InvalidOperationException("Merge stopped early.");
        }
    }

    [Fact]
    public async Task Rolling_into_another_selected_file_does_not_duplicate_its_events()
    {
        var a = Write("app20261113.txt", Line(1, "first"));
        var b = Write("app20261114.txt", Line(2, "second"));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var stream = new MergedLogStream([a, b], options: StreamHarness.Fast()) { Follow = true };
        await using var reader = stream.ReadAsync(timeout.Token).GetAsyncEnumerator();
        Assert.True(await reader.MoveNextAsync());
        var c = Write("app20261115.txt", Line(3, "third"));
        while (await reader.MoveNextAsync())
        {
            if (reader.Current is ChunkBatch chunk && chunk.Delta.Events.Any(e => e.SourceFile == c))
            {
                Assert.Equal([a, b, c], chunk.Delta.Events.Select(e => e.SourceFile));
                // Either reader can discover the successor first. Text segments are in reader order, events in time order.
                Assert.Equal(3, chunk.MergedFiles!.Count);
                Assert.All(chunk.Delta.Events, e =>
                {
                    var file = chunk.MergedFiles.Last(f => f.Start <= e.Offset);
                    Assert.Equal(e.SourceFile, file.Path);
                    Assert.Equal(file.Start, e.Offset);
                    Assert.Contains(e.Message, chunk.Text.Substring((int)e.Offset, e.Length));
                });
                Assert.Equal([a, b], chunk.MergeSources);
                return;
            }
        }

        Assert.Fail("Merge stopped before the next file.");
    }

    [Fact]
    public async Task A_missing_file_fails_the_merge_and_names_the_file()
    {
        var a = Write("a.txt", Line(0, "a1"));
        var missing = Path.Combine(_folder, "missing.txt");
        await using var stream = new MergedLogStream([a, missing]);

        var ex = await Assert.ThrowsAsync<MergeSourceException>(async () =>
        {
            await foreach (var _ in stream.ReadAsync(CancellationToken.None))
            {
            }
        });

        Assert.Equal(missing, ex.FilePath);
        Assert.IsType<FileNotFoundException>(ex.InnerException);
    }

    [Fact]
    public async Task A_merge_can_be_cancelled()
    {
        var a = Write("a.txt", Line(0, "a1"));
        await using var stream = new MergedLogStream([a, a + "x"]);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in stream.ReadAsync(cancellation.Token))
            {
            }
        });
    }

    [Fact]
    public void Merging_nothing_is_refused() => Assert.Throws<ArgumentException>(() => new MergedLogStream([" "]));

    // ------------------------------------------------------------------ state.json

    [Fact]
    public void Bookmarks_and_merged_tabs_persist_through_the_real_store()
    {
        var paths = new AppPaths(_folder, _folder);
        var store = new JsonStateStore(paths);
        new BookmarkService(store).Toggle(new Bookmark { File = OsPath(@"C:\a.txt"), Offset = 42, Timestamp = DateTimeOffset.UnixEpoch, Note = "n" });
        new SessionService(store).Save(new SessionState { Tabs = [new SessionTab { MergedFiles = [OsPath(@"C:\a.txt"), OsPath(@"C:\b.txt")] }] });

        var reloaded = new JsonStateStore(paths).Load();

        var bookmark = Assert.Single(reloaded.Bookmarks);
        Assert.Equal((OsPath(@"C:\a.txt"), 42L, "n"), (bookmark.File, bookmark.Offset, bookmark.Note));
        Assert.Equal(DateTimeOffset.UnixEpoch, bookmark.Timestamp);
        Assert.Equal([OsPath(@"C:\a.txt"), OsPath(@"C:\b.txt")], Assert.Single(reloaded.Session.Tabs).MergedFiles);
    }

    [Fact]
    public void A_state_file_without_bookmarks_loads_an_empty_list()
    {
        var paths = new AppPaths(_folder, _folder);
        Directory.CreateDirectory(Path.GetDirectoryName(paths.StateFile)!);
        File.WriteAllText(paths.StateFile, """{ "version": 1, "bookmarks": null }""");

        Assert.Empty(new JsonStateStore(paths).Load().Bookmarks);
    }
}
