using LogLens.Core;
using LogLens.Core.Remote;

namespace LogLens.Infrastructure;

/// <summary>The file to write to is a log that is open: LogLens never changes those (NFR-10).</summary>
public sealed class OpenLogException : IOException
{
    public OpenLogException(string path)
        : base($"{Path.GetFileName(path)} is open in LogLens, which never changes a log. Choose another name.")
    {
    }
}

/// <summary>
/// Writes a file the user chose, such as an export (FR-E1). It is written under a temporary name beside it and gets its own name when it is
/// complete: a full disk, a cancelled export or a crash leaves the file that was there before as it was.
/// </summary>
public static class OutputFile
{
    private const int MaxLinks = 40; // as many as Linux follows before it gives up

    /// <summary>
    /// Creates or replaces <paramref name="path"/> with what <paramref name="write"/> writes to the stream, and returns its result. The file work
    /// is done on a worker thread; <paramref name="write"/> is called on the caller's.
    /// </summary>
    /// <param name="path">The file; through a symbolic link, the file it leads to.</param>
    /// <param name="openLogs">Files that must not be written over.</param>
    /// <param name="write">Writes the contents.</param>
    /// <param name="cancellationToken">Cancelling removes what was written at once, also when the app is about to end.</param>
    /// <exception cref="OpenLogException">The file is one of <paramref name="openLogs"/>.</exception>
    /// <exception cref="IOException">The file could not be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The file or its folder is not writable.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static async Task<T> WriteAsync<T>(string path, IReadOnlyCollection<string> openLogs, Func<Stream, Task<T>> write, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(openLogs);
        ArgumentNullException.ThrowIfNull(write);

        var (target, temporary, stream) = await Task.Run(() => Begin(path, openLogs), cancellationToken);
        await using var removal = cancellationToken.Register(() => Remove(temporary));
        try
        {
            T result;
            await using (stream)
            {
                result = await write(stream);
                await Task.Run(() => stream.Flush(flushToDisk: true), CancellationToken.None);
            }

            cancellationToken.ThrowIfCancellationRequested();
            await Task.Run(() => File.Move(temporary, target, overwrite: true), CancellationToken.None);
            return result;
        }
        catch (Exception ex)
        {
            Remove(temporary);
            if (ex is not OperationCanceledException)
            {
                cancellationToken.ThrowIfCancellationRequested(); // it failed because the file was removed under it
            }

            throw;
        }
    }

    private static (string Target, string Temporary, FileStream Stream) Begin(string path, IReadOnlyCollection<string> openLogs)
    {
        var target = ResolveLinks(path);
        if (openLogs.Any(log => !RemoteLocation.IsRemote(log) && LocalPath.Comparer.Equals(ResolveLinks(log), target)))
        {
            throw new OpenLogException(path);
        }

        var exists = File.Exists(target);
        if (exists)
        {
            // Replacing a file needs only a writable folder. One that is write-protected is not meant to be replaced.
            File.Open(target, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete).Dispose();
        }

        var temporary = Path.Combine(Path.GetDirectoryName(target)!, $".{Guid.NewGuid():N}.tmp");
        FileStream stream;
        try
        {
            // Shared for deletion, so that cancelling can remove the file while it is being written.
            stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.Delete);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new UnauthorizedAccessException($"The folder {Path.GetDirectoryName(target)} is not writable.", ex);
        }

        if (exists && !OperatingSystem.IsWindows())
        {
            try
            {
                File.SetUnixFileMode(temporary, File.GetUnixFileMode(target)); // who may read the file stays as it was
            }
            catch
            {
                stream.Dispose();
                Remove(temporary);
                throw;
            }
        }

        return (target, temporary, stream);
    }

    /// <summary>The full path with every symbolic link in it followed, so that two ways to one file compare equal.</summary>
    internal static string ResolveLinks(string path)
    {
        var links = 0;
        return Resolve(Path.GetFullPath(path));

        string Resolve(string full)
        {
            if (Path.GetDirectoryName(full) is not { } folder)
            {
                return full;
            }

            var here = Path.Combine(Resolve(folder), Path.GetFileName(full));
            if (new FileInfo(here).LinkTarget is not { } link)
            {
                return here;
            }

            return ++links <= MaxLinks ? Resolve(Path.GetFullPath(link, Path.GetDirectoryName(here)!)) : throw new IOException($"Too many symbolic links in '{path}'.");
        }
    }

    private static void Remove(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // the folder went away, or the disk: nothing left to do
        }
    }
}
