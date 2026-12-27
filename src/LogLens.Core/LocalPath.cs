namespace LogLens.Core;

/// <summary>
/// How local file paths are compared: ignoring case on Windows and macOS, whose file systems do so by default, and exactly on Linux, where
/// <c>App.log</c> and <c>app.log</c> are two files. Paths that may also be remote go through
/// <see cref="Remote.RemoteLocation.FilePathComparer"/>, which uses this for the local ones.
/// </summary>
public static class LocalPath
{
    /// <summary>True when two local paths that differ only in case are the same file.</summary>
    public static bool IgnoresCase { get; } = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS();

    public static StringComparer Comparer { get; } = IgnoresCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
}
