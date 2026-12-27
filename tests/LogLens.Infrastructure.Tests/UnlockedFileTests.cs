using System.Runtime.InteropServices;
using LogLens.Infrastructure.Loading;

namespace LogLens.Infrastructure.Tests;

/// <summary>FR-O5: on Linux and macOS reading a log neither locks it nor is stopped by the writer's lock.</summary>
public sealed class UnlockedFileTests : IDisposable
{
    private const string Line = "2026-11-13 10:15:32.123 +05:30 [INF] Order 42 shipped\n";
    private const int Exclusive = 2 | 4; // LOCK_EX | LOCK_NB

    private readonly string _folder = Directory.CreateTempSubdirectory("loglens-unlocked-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [UnixFact]
    public async Task A_log_whose_writer_holds_an_exclusive_lock_is_read()
    {
        var path = Write("app.log", Line);
        using var writer = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None); // flock(LOCK_EX) on Unix

        Assert.Throws<IOException>(() => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite).Dispose());
        var document = await new LogFileLoader().LoadAsync(path);

        Assert.Equal("Order 42 shipped", Assert.Single(document.Events).Message);
    }

    [UnixFact]
    public void A_writer_can_lock_a_log_that_is_being_read()
    {
        var path = Write("app.log", Line);
        using var reader = LocalLogFileSystem.Instance.OpenRead(path);
        using var writer = File.OpenHandle(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite); // takes no lock of its own

        Assert.Equal(0, flock((int)writer.DangerousGetHandle(), Exclusive));
    }

    [UnixFact]
    public void The_stream_seeks_and_sees_what_is_appended()
    {
        var path = Write("app.log", "one\n");
        using var reader = LocalLogFileSystem.Instance.OpenRead(path);
        Assert.Equal(4, reader.Length);

        File.AppendAllText(path, "two\n");

        Assert.Equal(8, reader.Length);
        reader.Seek(4, SeekOrigin.Begin);
        var buffer = new byte[4];
        reader.ReadExactly(buffer);
        Assert.Equal("two\n"u8, buffer);
        Assert.False(reader.CanWrite);
    }

    [UnixFact]
    public void Failures_are_the_ones_a_file_stream_reports()
    {
        AssertSameFailure(Path.Combine(_folder, "missing.log"));
        AssertSameFailure(Path.Combine(_folder, "missing", "app.log"));
        AssertSameFailure(_folder);
        AssertSameFailure(Path.Combine(Write("file.log", Line), "app.log"));
        AssertSameFailure(Path.Combine(_folder, "nul\0.log"));
        AssertSameFailure(Path.Combine(_folder, new string('a', 300)));
        if (!OperatingSystem.IsWindows() && Environment.UserName != "root") // who may read everything
        {
            var denied = Write("denied.log", Line);
            File.SetUnixFileMode(denied, UnixFileMode.None);
            AssertSameFailure(denied);
        }
    }

    [UnixFact]
    public async Task A_named_pipe_is_refused_instead_of_waited_for()
    {
        var path = Path.Combine(_folder, "pipe.log");
        Assert.Equal(0, mkfifo(path, Convert.ToUInt32("600", 8)));

        var open = Task.Run(() => LocalLogFileSystem.Instance.OpenRead(path));

        await Assert.ThrowsAsync<IOException>(() => open.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    private static void AssertSameFailure(string path)
    {
        var expected = Record.Exception(() => new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite).Dispose());
        var actual = Record.Exception(() => LocalLogFileSystem.Instance.OpenRead(path).Dispose());
        Assert.NotNull(expected);
        Assert.Equal(expected.GetType(), actual?.GetType());
    }

    private string Write(string name, string text)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, text);
        return path;
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int flock(int descriptor, int operation);

    [DllImport("libc", SetLastError = true)]
    private static extern int mkfifo([MarshalAs(UnmanagedType.LPUTF8Str)] string path, uint mode);
}
