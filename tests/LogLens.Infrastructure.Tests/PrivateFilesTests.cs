using System.Runtime.Versioning;
using LogLens.Core.Settings;
using LogLens.Core.State;
using LogLens.Infrastructure.Diagnostics;
using LogLens.Infrastructure.Instances;
using LogLens.Infrastructure.State;

namespace LogLens.Infrastructure.Tests;

/// <summary>On Unix only the user can read what LogLens keeps.</summary>
[UnsupportedOSPlatform("windows")]
public sealed class PrivateFilesTests : IDisposable
{
    private const UnixFileMode OnlyUser = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private readonly string _dir = Directory.CreateTempSubdirectory("loglens-private-").FullName;

    private AppPaths Paths => new(_dir, _dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [UnixFact]
    public void Settings_and_state_are_private_when_created_and_after_every_save()
    {
        for (var save = 0; save < 2; save++)
        {
            new JsonSettingsStore(Paths).Save(new AppSettings());
            new JsonStateStore(Paths).Save(new AppState());

            Assert.Equal(OnlyUser | UnixFileMode.UserExecute, File.GetUnixFileMode(Paths.RoamingRoot));
            Assert.Equal(OnlyUser, File.GetUnixFileMode(Paths.SettingsFile));
            Assert.Equal(OnlyUser, File.GetUnixFileMode(Paths.StateFile));
        }
    }

    [UnixFact]
    public void A_file_everyone_could_read_is_private_once_saved()
    {
        Directory.CreateDirectory(Paths.RoamingRoot);
        File.WriteAllText(Paths.StateFile, "{}");
        File.SetUnixFileMode(Paths.StateFile, OnlyUser | UnixFileMode.GroupRead | UnixFileMode.OtherRead);

        new JsonStateStore(Paths).Save(new AppState());

        Assert.Equal(OnlyUser, File.GetUnixFileMode(Paths.StateFile));
    }

    [UnixFact]
    public void The_folder_is_private_too_when_diagnostics_or_the_instance_lock_create_it()
    {
        CrashReports.Write(Paths, new InvalidOperationException("x"), "test", "1.0.0", survived: true);
        Assert.Equal(OnlyUser | UnixFileMode.UserExecute, File.GetUnixFileMode(Paths.LocalRoot));

        var folder = Path.Combine(_dir, "other");
        using var instance = SingleInstance.Claim(folder, new LaunchRequest(_dir, []));
        Assert.Equal(OnlyUser | UnixFileMode.UserExecute, File.GetUnixFileMode(folder));
        Assert.Equal(OnlyUser, File.GetUnixFileMode(InstanceLock.PathFor(folder)));
    }
}
