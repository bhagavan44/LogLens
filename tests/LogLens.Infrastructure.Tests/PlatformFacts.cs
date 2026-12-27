namespace LogLens.Infrastructure.Tests;

/// <summary>A test of something only Windows has (the registry).</summary>
internal sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute() => Skip = OperatingSystem.IsWindows() ? null : "Uses the registry, which only Windows has.";
}

/// <summary>A test of something Windows doesn't have (file modes, Unix sockets).</summary>
internal sealed class UnixFactAttribute : FactAttribute
{
    public UnixFactAttribute() => Skip = OperatingSystem.IsWindows() ? "Tests what is done only on Linux and macOS." : null;
}

/// <summary>A test that needs a file system where names that differ only in case are different files.</summary>
internal sealed class LinuxFactAttribute : FactAttribute
{
    public LinuxFactAttribute() => Skip = OperatingSystem.IsLinux() ? null : "Needs file names that are told apart by case.";
}
