namespace LogLens.Infrastructure;

/// <summary>
/// Creates LogLens's own folders and files so that only the user can read them on Unix, where the default permissions would let everyone.
/// On Windows the profile folder's access rights already do that, so nothing is set there.
/// </summary>
internal static class PrivateFiles
{
    /// <summary>Creates <paramref name="folder"/> as 0700. A folder that exists keeps its permissions; missing folders above it get the default ones.</summary>
    public static void CreateFolder(string folder)
    {
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(folder);
        }
        else
        {
            Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    /// <summary>Opens <paramref name="path"/> without sharing it; a file that is created gets 0600.</summary>
    public static FileStream Open(string path, FileMode mode, FileAccess access)
    {
        var options = new FileStreamOptions { Mode = mode, Access = access, Share = FileShare.None };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        return new FileStream(path, options);
    }
}
