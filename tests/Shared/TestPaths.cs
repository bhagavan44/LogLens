namespace LogLens.Tests;

/// <summary>Local paths for tests, written the Windows way and valid on the platform the tests run on.</summary>
internal static class TestPaths
{
    /// <summary>
    /// <paramref name="windowsPath"/> itself on Windows. Elsewhere the drive becomes a folder and the separators are changed:
    /// <c>C:\logs\app.txt</c> → <c>/C/logs/app.txt</c>, <c>..\up.txt</c> → <c>../up.txt</c>.
    /// </summary>
    public static string OsPath(string windowsPath)
    {
        if (OperatingSystem.IsWindows())
        {
            return windowsPath;
        }

        var path = windowsPath.Replace('\\', '/');
        return path.Length > 1 && path[1] == ':' ? "/" + path[0] + path[2..] : path;
    }

    /// <summary>Another spelling of <paramref name="path"/> for the same file: in capitals where paths ignore case, unchanged on Linux.</summary>
    public static string SameFile(string path) => LogLens.Core.LocalPath.IgnoresCase ? path.ToUpperInvariant() : path;
}
