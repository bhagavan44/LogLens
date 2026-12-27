using System.Text;

namespace LogLens.Infrastructure.Instances;

/// <summary>
/// Elects the primary instance on Unix: the process that holds the lock on a small file in the profile folder. The system drops the lock when
/// that process ends in any way, a crash included. A second file next to it holds the path of the primary's socket, so every launch finds it
/// whatever terminal or temporary folder it was started with. (A named <see cref="Mutex"/> would be per terminal, and keeps its files in a shared
/// folder.)
/// </summary>
internal sealed class InstanceLock : IDisposable
{
    private const string SocketPrefix = "LogLens-";
    private const string SocketExtension = ".sock";

    /// <summary>The longest socket path that is valid everywhere (macOS allows 104 bytes with the terminator, Linux 108).</summary>
    private const int MaxSocketPathBytes = 100;

    private readonly FileStream _file;

    private InstanceLock(FileStream file, string socketPath)
    {
        _file = file;
        SocketPath = socketPath;
    }

    /// <summary>Where this instance listens. The name is random: nobody else can take it first in a shared folder.</summary>
    public string SocketPath { get; }

    /// <summary>
    /// The lock file for <paramref name="profileFolder"/>. Like a Windows session, another X or Wayland display is another desktop: a launch
    /// there (such as over <c>ssh -X</c>) must not open its files in a window the user can't see.
    /// </summary>
    public static string PathFor(string profileFolder)
    {
        string? display = null;
        if (!OperatingSystem.IsMacOS())
        {
            display = Environment.GetEnvironmentVariable("DISPLAY");
            if (string.IsNullOrEmpty(display))
            {
                display = Environment.GetEnvironmentVariable("WAYLAND_DISPLAY");
            }
        }

        return Path.Combine(profileFolder, FileNameFor(display));
    }

    internal static string FileNameFor(string? display)
    {
        if (string.IsNullOrEmpty(display))
        {
            return "instance.lock";
        }

        // ":0" and ":0.0" are the same display: the part after the dot is the screen.
        var colon = display.LastIndexOf(':');
        var dot = colon < 0 ? -1 : display.IndexOf('.', colon);
        var name = (dot < 0 ? display : display[..dot]).TrimStart(':');
        return $"instance-{string.Concat(name.Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-'))}.lock";
    }

    /// <summary>Takes the lock, or returns null when another process holds it.</summary>
    /// <exception cref="IOException">The lock file can't be used.</exception>
    /// <exception cref="UnauthorizedAccessException">The profile folder isn't writable.</exception>
    public static InstanceLock? TryTake(string path)
    {
        PrivateFiles.CreateFolder(Path.GetDirectoryName(path)!);
        FileStream file;
        try
        {
            file = PrivateFiles.Open(path, FileMode.OpenOrCreate, FileAccess.ReadWrite);
        }
        catch (IOException ex) when (ex.HResult is 11 or 35) // EWOULDBLOCK on Linux and macOS
        {
            return null;
        }

        try
        {
            if (ReadSocketPath(path) is { } left)
            {
                DeleteSocket(left); // by an instance that crashed
            }

            // Swapped in, so that a launch reading it at the same time sees all of it or the old one.
            var socketPath = NewSocketPath();
            var addressFile = AddressFileFor(path);
            var temp = addressFile + ".tmp";
            using (var stream = PrivateFiles.Open(temp, FileMode.Create, FileAccess.Write))
            {
                stream.Write(Encoding.UTF8.GetBytes(socketPath));
            }

            File.Move(temp, addressFile, overwrite: true);
            return new InstanceLock(file, socketPath);
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    /// <summary>Where the instance holding the lock file <paramref name="path"/> listens; null when it hasn't written that yet.</summary>
    public static string? ReadSocketPath(string path)
    {
        try
        {
            var socketPath = File.ReadAllText(AddressFileFor(path));
            return IsSocketPath(socketPath) ? socketPath : null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>The file with the socket's path. Not the lock file itself: .NET doesn't open a locked file, not even for reading.</summary>
    internal static string AddressFileFor(string path) => Path.ChangeExtension(path, ".socket");

    public void Dispose()
    {
        DeleteSocket(SocketPath);
        _file.Dispose();
    }

    /// <summary>A new name in the user's own runtime folder, or in <c>/tmp</c> where there is none (macOS).</summary>
    private static string NewSocketPath()
    {
        var name = $"{SocketPrefix}{Guid.NewGuid():N}{SocketExtension}";
        if (Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } runtime && Path.IsPathRooted(runtime) && Directory.Exists(runtime))
        {
            var path = Path.Combine(runtime, name);
            if (Encoding.UTF8.GetByteCount(path) <= MaxSocketPathBytes)
            {
                return path;
            }
        }

        return Path.Combine("/tmp", name);
    }

    private static bool IsSocketPath(string path)
        => Path.IsPathRooted(path)
           && Path.GetFileName(path) is { } name
           && name.StartsWith(SocketPrefix, StringComparison.Ordinal)
           && name.EndsWith(SocketExtension, StringComparison.Ordinal);

    private static void DeleteSocket(string path)
    {
        if (!IsSocketPath(path))
        {
            return;
        }

        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // only a stale file
        }
    }
}
