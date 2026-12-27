using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace LogLens.Infrastructure.Loading;

/// <summary>
/// Opens a log on Linux and macOS without locking it (FR-O5). .NET takes an advisory lock (<c>flock</c>) on every file it opens there: that
/// can make a writer that locks its log fail, and .NET itself refuses to open a file whose writer holds a lock. So the file is opened with
/// the C library, which does neither.
/// </summary>
internal static class UnlockedFile
{
    // errno values, the same on Linux and macOS except for the last two.
    private const int NotPermitted = 1; // EPERM
    private const int NoEntry = 2; // ENOENT
    private const int Interrupted = 4; // EINTR
    private const int AccessDenied = 13; // EACCES
    private const int NotAFolder = 20; // ENOTDIR
    private static readonly int WouldBlock = OperatingSystem.IsMacOS() ? 35 : 11; // EAGAIN
    private static readonly int NameTooLong = OperatingSystem.IsMacOS() ? 63 : 36; // ENAMETOOLONG

    // O_RDONLY is 0. Close-on-exec keeps the file out of child processes.
    private static readonly int CloseOnExec = OperatingSystem.IsMacOS() ? 0x1000000 : 0x80000;
    private static readonly int NonBlocking = OperatingSystem.IsMacOS() ? 0x4 : 0x800;

    /// <summary>True where files are opened this way; elsewhere a <see cref="FileStream"/> with full sharing does not lock.</summary>
    public static bool IsSupported => OperatingSystem.IsLinux() || OperatingSystem.IsMacOS();

    /// <summary>Opens <paramref name="path"/> for reading. Fails with the exceptions a <see cref="FileStream"/> would.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="DirectoryNotFoundException">Its folder does not exist.</exception>
    /// <exception cref="UnauthorizedAccessException">The file can't be read with the current user's rights, or is a folder.</exception>
    /// <exception cref="IOException">Anything else, also when it is a pipe or a terminal rather than a file.</exception>
    public static FileStream OpenRead(string path)
    {
        var fullPath = Path.GetFullPath(path); // also rejects a null character, which would cut the name short below
        var flags = CloseOnExec | NonBlocking; // opening a named pipe returns at once instead of waiting for a writer
        int descriptor;
        int error;
        while (true)
        {
            descriptor = open(fullPath, flags);
            error = descriptor < 0 ? Marshal.GetLastPInvokeError() : 0;
            if (error == WouldBlock && (flags & NonBlocking) != 0)
            {
                flags &= ~NonBlocking; // a file server has a lease on the file and is giving it up: wait for that
            }
            else if (error != Interrupted)
            {
                break;
            }
        }

        if (error != 0)
        {
            throw ToException(error, fullPath);
        }

        var handle = new SafeFileHandle(descriptor, ownsHandle: true);
        try
        {
            if ((File.GetAttributes(handle) & FileAttributes.Directory) != 0)
            {
                throw new UnauthorizedAccessException($"Access to the path '{fullPath}' is denied.");
            }

            var stream = new FileStream(handle, FileAccess.Read, bufferSize: 1);
            return stream.CanSeek ? stream : throw new IOException($"'{fullPath}' is not a regular file.");
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    private static Exception ToException(int error, string path) => error switch
    {
        NoEntry when Directory.Exists(Path.GetDirectoryName(path)) => new FileNotFoundException($"Could not find file '{path}'.", path),
        NoEntry or NotAFolder => new DirectoryNotFoundException($"Could not find a part of the path '{path}'."),
        NotPermitted or AccessDenied => new UnauthorizedAccessException($"Access to the path '{path}' is denied."),
        _ when error == NameTooLong => new PathTooLongException($"The path '{path}' is too long."),
        _ => new IOException($"{Marshal.GetPInvokeErrorMessage(error)} : '{path}'", error),
    };

    [DllImport("libc", SetLastError = true)]
    private static extern int open([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags);
}
