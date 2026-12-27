using System.Runtime.Versioning;
using System.Text;

namespace LogLens.Infrastructure.Tests;

/// <summary>Writing a file the user chose without ever leaving half of one, or changing an open log (FR-E1, NFR-10).</summary>
public sealed class OutputFileTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("loglens-out-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string At(string name) => Path.Combine(_folder, name);

    private static Func<Stream, Task<int>> Text(string text) => async stream =>
    {
        await stream.WriteAsync(Encoding.UTF8.GetBytes(text));
        return text.Length;
    };

    [Fact]
    public async Task A_new_file_is_written_and_nothing_else_is_left()
    {
        Assert.Equal(5, await OutputFile.WriteAsync(At("a.csv"), [], Text("hello")));

        Assert.Equal("hello", await File.ReadAllTextAsync(At("a.csv")));
        Assert.Equal([At("a.csv")], Directory.GetFiles(_folder));
    }

    [Fact]
    public async Task An_existing_file_is_replaced_only_when_the_new_one_is_complete()
    {
        File.WriteAllText(At("a.csv"), "old and longer");

        await Assert.ThrowsAsync<IOException>(() => OutputFile.WriteAsync<int>(At("a.csv"), [], async stream =>
        {
            await Text("half")(stream);
            throw new IOException("No space left on device");
        }));
        Assert.Equal("old and longer", File.ReadAllText(At("a.csv")));
        Assert.Equal([At("a.csv")], Directory.GetFiles(_folder));

        await OutputFile.WriteAsync(At("a.csv"), [], Text("new"));
        Assert.Equal("new", File.ReadAllText(At("a.csv")));
    }

    [Fact]
    public async Task Cancelling_removes_what_was_written_at_once()
    {
        File.WriteAllText(At("a.csv"), "old");
        using var cancellation = new CancellationTokenSource();
        var goOn = new TaskCompletionSource();
        var started = new TaskCompletionSource();
        var writing = OutputFile.WriteAsync(At("a.csv"), [], async stream =>
        {
            await Text("half")(stream);
            started.SetResult();
            await goOn.Task;
            return 0;
        }, cancellation.Token);
        await started.Task;
        Assert.Equal(2, Directory.GetFiles(_folder).Length);

        cancellation.Cancel(); // the app may end now, before the writer notices
        Assert.Equal([At("a.csv")], Directory.GetFiles(_folder));

        goOn.SetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => writing);
        Assert.Equal("old", File.ReadAllText(At("a.csv")));
        Assert.Equal([At("a.csv")], Directory.GetFiles(_folder));
    }

    [Fact]
    public async Task An_open_log_is_never_written_over()
    {
        File.WriteAllText(At("app.log"), "log");

        var ex = await Assert.ThrowsAsync<OpenLogException>(
            () => OutputFile.WriteAsync(SameFile(At("app.log")), ["sftp://me@host/app.log", At("app.log")], Text("x")));

        Assert.Contains("is open in LogLens", ex.Message, StringComparison.Ordinal);
        Assert.Equal("log", File.ReadAllText(At("app.log")));
    }

    [UnixFact]
    public async Task An_open_log_is_recognised_through_links()
    {
        Directory.CreateDirectory(At("real"));
        File.WriteAllText(At("real/app.log"), "log");
        Directory.CreateSymbolicLink(At("logs"), "real");
        File.CreateSymbolicLink(At("export.csv"), At("logs/app.log"));

        await Assert.ThrowsAsync<OpenLogException>(() => OutputFile.WriteAsync(At("export.csv"), [At("real/app.log")], Text("x")));
        await Assert.ThrowsAsync<OpenLogException>(() => OutputFile.WriteAsync(At("real/app.log"), [At("logs/app.log")], Text("x")));
        Assert.Equal("log", File.ReadAllText(At("real/app.log")));
    }

    [UnixFact]
    [UnsupportedOSPlatform("windows")]
    public async Task A_link_leads_to_the_file_that_is_replaced_and_the_file_keeps_its_permissions()
    {
        const UnixFileMode Private = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        File.WriteAllText(At("real.csv"), "old");
        File.SetUnixFileMode(At("real.csv"), Private);
        File.CreateSymbolicLink(At("link.csv"), "real.csv");

        await OutputFile.WriteAsync(At("link.csv"), [], Text("new"));

        Assert.Equal("new", File.ReadAllText(At("real.csv")));
        Assert.Equal(Private, File.GetUnixFileMode(At("real.csv")));
        Assert.NotNull(new FileInfo(At("link.csv")).LinkTarget);
    }

    [UnixFact]
    public async Task Links_in_a_circle_are_an_error()
    {
        File.CreateSymbolicLink(At("a"), "b");
        File.CreateSymbolicLink(At("b"), "a");

        await Assert.ThrowsAsync<IOException>(() => OutputFile.WriteAsync(At("a"), [], Text("x")));
    }

    [Fact]
    public async Task A_missing_folder_is_an_error()
        => await Assert.ThrowsAnyAsync<IOException>(() => OutputFile.WriteAsync(At("gone/a.csv"), [], Text("x")));
}
