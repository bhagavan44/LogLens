using System.Runtime.InteropServices;

namespace LogLens.Infrastructure.Loading;

/// <summary>
/// When a file was created. .NET reports the last write as the creation time on Linux, and telling which file of a rolling log is newer by
/// that would jump back and forth between two files that are both being written. So the creation time is asked from the kernel there.
/// </summary>
internal static class FileBirthTime
{
    private const int CurrentFolder = -100; // AT_FDCWD
    private const uint BirthTime = 0x800; // STATX_BTIME

    /// <summary>
    /// The creation time of <paramref name="path"/>; <see cref="DateTime.MinValue"/> when the file system doesn't record it, so that no file
    /// counts as newer than another.
    /// </summary>
    public static DateTime GetUtc(string path)
    {
        if (!OperatingSystem.IsLinux())
        {
            return File.GetCreationTimeUtc(path);
        }

        try
        {
            return statx(CurrentFolder, path, 0, BirthTime, out var status) == 0 && (status.Mask & BirthTime) != 0
                ? DateTime.UnixEpoch.AddSeconds(status.BirthSeconds).AddTicks(status.BirthNanoseconds / 100)
                : DateTime.MinValue;
        }
        catch (Exception ex) when (ex is EntryPointNotFoundException or DllNotFoundException or ArgumentOutOfRangeException)
        {
            return DateTime.MinValue; // a C library without statx, or a nonsensical time
        }
    }

    /// <summary>The parts of <c>struct statx</c> used here; its layout is the same on every architecture.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private struct FileStatus
    {
        [FieldOffset(0)]
        public uint Mask;

        [FieldOffset(80)]
        public long BirthSeconds;

        [FieldOffset(88)]
        public uint BirthNanoseconds;
    }

    [DllImport("libc")]
    private static extern int statx(int folder, [MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags, uint mask, out FileStatus status);
}
