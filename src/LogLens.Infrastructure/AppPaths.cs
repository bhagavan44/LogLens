namespace LogLens.Infrastructure;

/// <summary>Where LogLens keeps its files (SPEC §6.5). The roots are injectable so tests and <c>--data-dir</c> never touch the real profile.</summary>
public sealed class AppPaths
{
    private const string AppFolder = "LogLens";

    public AppPaths(string roamingRoot, string localRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(roamingRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(localRoot);
        RoamingRoot = Path.Combine(roamingRoot, AppFolder);
        LocalRoot = Path.Combine(localRoot, AppFolder);
    }

    /// <summary>
    /// The paths for this start: everything under <c>&lt;folder&gt;\LogLens</c> with <c>--data-dir &lt;folder&gt;</c> (FR-P6; a relative folder is
    /// read against <paramref name="workingDirectory"/>), otherwise the user's profile: <c>%APPDATA%\LogLens</c> and <c>%LOCALAPPDATA%\LogLens</c>
    /// on Windows, the XDG folders <c>~/.config/LogLens</c> and <c>~/.local/state/LogLens</c> on Linux, and
    /// <c>~/Library/Application Support/LogLens</c> on macOS.
    /// </summary>
    /// <exception cref="ArgumentException"><c>--data-dir</c> has no usable folder, or there is no home folder. Callers must not fall back to the real profile.</exception>
    public static AppPaths Resolve(CommandLine commandLine, string workingDirectory)
    {
        ArgumentNullException.ThrowIfNull(commandLine);
        if (commandLine.DataDir is not { } dataDir)
        {
            return OperatingSystem.IsWindows()
                ? new AppPaths(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData))
                : ForUnixProfile(
                    OperatingSystem.IsMacOS(),
                    Environment.GetEnvironmentVariable,
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile, Environment.SpecialFolderOption.DoNotVerify));
        }

        if (string.IsNullOrWhiteSpace(dataDir))
        {
            throw new ArgumentException($"{CommandLine.DataDirOption} needs a folder: {CommandLine.DataDirOption} <folder>");
        }

        try
        {
            var folder = Path.GetFullPath(dataDir, workingDirectory);
            return new AppPaths(folder, folder);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new ArgumentException($"{CommandLine.DataDirOption}: \"{dataDir}\" is not a usable folder name.", ex);
        }
    }

    /// <summary>
    /// The profile folders on macOS and Linux. As the XDG specification asks, a variable that is empty or holds a relative path is ignored.
    /// </summary>
    /// <exception cref="ArgumentException">A folder has to be in the home folder, and there is none.</exception>
    internal static AppPaths ForUnixProfile(bool macOS, Func<string, string?> environmentVariable, string home)
    {
        if (macOS)
        {
            var support = InHome("Library", "Application Support");
            return new AppPaths(support, support);
        }

        return new AppPaths(
            Xdg("XDG_CONFIG_HOME") ?? InHome(".config"),
            Xdg("XDG_STATE_HOME") ?? InHome(".local", "state"));

        string? Xdg(string name) => environmentVariable(name) is { } value && Path.IsPathFullyQualified(value) ? value : null;

        string InHome(params string[] parts)
            => Path.IsPathFullyQualified(home)
                ? Path.Combine([home, .. parts])
                : throw new ArgumentException($"There is no home folder to keep the settings in. Set HOME, or use {CommandLine.DataDirOption} <folder>.");
    }

    /// <summary>Settings and state (<c>%APPDATA%\LogLens</c>).</summary>
    public string RoamingRoot { get; }

    /// <summary>Diagnostics (<c>%LOCALAPPDATA%\LogLens</c>).</summary>
    public string LocalRoot { get; }

    /// <summary>Recent files and the open logs.</summary>
    public string StateFile => Path.Combine(RoamingRoot, "state.json");

    /// <summary>View options and the other settings.</summary>
    public string SettingsFile => Path.Combine(RoamingRoot, "settings.json");

    /// <summary>The diagnostics log and crash reports (NFR-12).</summary>
    public string LogDirectory => Path.Combine(LocalRoot, "logs");

    /// <summary>Creates <see cref="LogDirectory"/>. <see cref="LocalRoot"/> can also be the settings folder, so it is made private first.</summary>
    internal void CreateLogDirectory()
    {
        PrivateFiles.CreateFolder(LocalRoot);
        Directory.CreateDirectory(LogDirectory);
    }

    /// <summary>Identifies this profile for single instance: another <c>--data-dir</c> is another LogLens.</summary>
    public string InstanceKey => RoamingRoot;
}
