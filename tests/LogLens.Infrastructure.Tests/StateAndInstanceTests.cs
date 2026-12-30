using System.Collections.Concurrent;
using LogLens.Core.State;
using LogLens.Infrastructure.Instances;
using LogLens.Infrastructure.State;

namespace LogLens.Infrastructure.Tests;

public sealed class JsonStateStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "loglens-tests", Guid.NewGuid().ToString("N"));

    private AppPaths Paths => new(_dir, _dir);

    private string StatePath => Paths.StateFile;

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void A_missing_file_gives_an_empty_state()
    {
        var state = new JsonStateStore(Paths).Load();

        Assert.Empty(state.RecentFiles);
        Assert.Empty(state.Session.Tabs);
    }

    [Fact]
    public void State_round_trips_through_the_file()
    {
        var store = new JsonStateStore(Paths);

        store.Save(new AppState
        {
            RecentFiles = [OsPath(@"C:\logs\a.txt"), OsPath(@"C:\logs\b.txt")],
            Session = new SessionState { Tabs = [new SessionTab { Path = OsPath(@"C:\logs\a.txt"), Follow = true }] },
        });

        var loaded = new JsonStateStore(Paths).Load();
        Assert.Equal([OsPath(@"C:\logs\a.txt"), OsPath(@"C:\logs\b.txt")], loaded.RecentFiles);
        var tab = Assert.Single(loaded.Session.Tabs);
        Assert.Equal(OsPath(@"C:\logs\a.txt"), tab.Path);
        Assert.True(tab.Follow);
        Assert.StartsWith(Path.Combine(_dir, "LogLens"), StatePath);
        Assert.False(File.Exists(StatePath + ".tmp"));
    }

    [Fact]
    public void A_corrupt_file_is_moved_aside_and_defaults_are_used()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StatePath)!);
        File.WriteAllText(StatePath, "{{{ nope");

        var state = new JsonStateStore(Paths).Load();

        Assert.Empty(state.RecentFiles);
        Assert.True(File.Exists(StatePath + ".corrupt"));
    }

    [Fact]
    public void Nulls_in_a_hand_edited_file_become_empty_lists()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StatePath)!);
        File.WriteAllText(StatePath, "{ \"recentFiles\": null, \"session\": { \"tabs\": null } }");

        var state = new JsonStateStore(Paths).Load();

        Assert.Empty(state.RecentFiles);
        Assert.Empty(state.Session.Tabs);
        Assert.Empty(new SessionService(new JsonStateStore(Paths)).Current.Tabs);
    }

    [Fact]
    public void Recent_files_and_the_session_persist_through_the_real_store()
    {
        var first = new RecentFilesService(new JsonStateStore(Paths));
        first.Add(OsPath(@"C:\logs\one.txt"));
        first.Add(OsPath(@"C:\logs\two.txt"));
        new SessionService(new JsonStateStore(Paths)).Save(new SessionState { Tabs = [new SessionTab { Path = OsPath(@"C:\logs\two.txt") }] });

        var store = new JsonStateStore(Paths);
        Assert.Equal([OsPath(@"C:\logs\two.txt"), OsPath(@"C:\logs\one.txt")], new RecentFilesService(store).Files);
        Assert.Equal(OsPath(@"C:\logs\two.txt"), new SessionService(store).Current.Tabs.Single().Path); // saving the session kept the recent files
    }
}

public class AppPathsTests
{
    [Fact]
    public void Without_data_dir_the_profile_folders_are_used()
    {
        var paths = AppPaths.Resolve(new CommandLine([], null), OsPath(@"C:\work"));

        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LogLens"), paths.RoamingRoot);
        if (OperatingSystem.IsWindows())
        {
            Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LogLens"), paths.LocalRoot);
        }
    }

    private static AppPaths Linux(string home, params (string Name, string Value)[] variables)
        => AppPaths.ForUnixProfile(macOS: false, name => variables.FirstOrDefault(v => v.Name == name).Value, home);

    private static string Under(string folder, string relative) => Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar));

    [Fact]
    public void On_Linux_the_xdg_folders_are_used()
    {
        var home = OsPath(@"C:\home\me");
        var usual = Linux(home);
        Assert.Equal(Under(home, ".config/LogLens"), usual.RoamingRoot);
        Assert.Equal(Under(home, ".local/state/LogLens"), usual.LocalRoot);

        var config = OsPath(@"D:\config");
        var state = OsPath(@"D:\state");
        var chosen = Linux(home, ("XDG_CONFIG_HOME", config), ("XDG_STATE_HOME", state));
        Assert.Equal(Under(config, "LogLens/state.json"), chosen.StateFile);
        Assert.Equal(Under(state, "LogLens/logs"), chosen.LogDirectory);
        Assert.Equal(chosen.RoamingRoot, Linux(string.Empty, ("XDG_CONFIG_HOME", config), ("XDG_STATE_HOME", state)).RoamingRoot); // needs no home
    }

    [Theory]
    [InlineData("")]
    [InlineData("relative/folder")]
    public void An_unusable_xdg_variable_is_ignored(string value)
    {
        var home = OsPath(@"C:\home\me");
        var paths = Linux(home, ("XDG_CONFIG_HOME", value), ("XDG_STATE_HOME", value));

        Assert.Equal(Linux(home).RoamingRoot, paths.RoamingRoot);
        Assert.Equal(Linux(home).LocalRoot, paths.LocalRoot);
    }

    [Fact]
    public void On_macOS_everything_is_in_application_support()
    {
        var home = OsPath(@"C:\Users\me");
        var paths = AppPaths.ForUnixProfile(macOS: true, _ => OsPath(@"D:\ignored"), home);

        Assert.Equal(Under(home, "Library/Application Support/LogLens"), paths.RoamingRoot);
        Assert.Equal(paths.RoamingRoot, paths.LocalRoot);
    }

    [Theory]
    [InlineData("")]
    [InlineData("me")]
    public void Without_a_home_folder_there_is_an_error_rather_than_a_relative_path(string home)
    {
        Assert.Throws<ArgumentException>(() => Linux(home));
        Assert.Throws<ArgumentException>(() => AppPaths.ForUnixProfile(macOS: true, _ => null, home));
    }

    [Fact]
    public void Data_dir_keeps_everything_under_that_folder_read_against_the_working_directory()
    {
        var paths = AppPaths.Resolve(CommandLine.Parse(["--data-dir", "scratch"], OsPath(@"C:\work")), OsPath(@"C:\work"));

        Assert.Equal(OsPath(@"C:\work\scratch\LogLens"), paths.RoamingRoot);
        Assert.Equal(OsPath(@"C:\work\scratch\LogLens"), paths.LocalRoot);
        Assert.Equal(OsPath(@"C:\work\scratch\LogLens\state.json"), paths.StateFile);
    }

    [Fact]
    public void Data_dir_without_a_folder_is_refused_rather_than_falling_back_to_the_profile()
        => Assert.Throws<ArgumentException>(() => AppPaths.Resolve(CommandLine.Parse(["--data-dir"], OsPath(@"C:\work")), OsPath(@"C:\work")));

    [Fact]
    public void Another_data_dir_is_another_instance()
    {
        var a = AppPaths.Resolve(CommandLine.Parse(["--data-dir", OsPath(@"D:\a")], OsPath(@"C:\")), OsPath(@"C:\"));
        var b = AppPaths.Resolve(CommandLine.Parse(["--data-dir", OsPath(@"D:\b")], OsPath(@"C:\")), OsPath(@"C:\"));

        Assert.NotEqual(a.InstanceKey, b.InstanceKey);
    }
}

/// <summary>
/// Run on their own: a launch gives the running instance three seconds to answer, and its server needs a thread-pool thread, which
/// tests running alongside can hold for longer than that.
/// </summary>
[CollectionDefinition(nameof(SingleInstanceTests), DisableParallelization = true)]
public sealed class SingleInstanceCollection;

[Collection(nameof(SingleInstanceTests))]
public sealed class SingleInstanceTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("loglens-instance-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    /// <summary>A profile folder of its own, as <see cref="AppPaths.InstanceKey"/> is.</summary>
    private string NewKey() => Path.Combine(_dir, Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Stands in for one LogLens process. A mutex belongs to the thread that took it (and is re-entrant on that thread), so each simulated
    /// process claims on, and later releases from, its own long-lived thread, like the real app's main thread.
    /// </summary>
    private sealed class FakeProcess : IDisposable
    {
        private readonly ManualResetEventSlim _claimed = new();
        private readonly ManualResetEventSlim _exit = new();
        private readonly Thread _thread;

        public FakeProcess(string key, LaunchRequest request, Action<int>? allowForeground = null)
        {
            _thread = new Thread(() =>
            {
                Instance = SingleInstance.Claim(key, request, allowForeground);
                _claimed.Set();
                _exit.Wait();
                Instance?.Dispose();
            });
            _thread.Start();
            _claimed.Wait();
        }

        /// <summary>The claimed instance; null when the request was handed to a running one.</summary>
        public SingleInstance? Instance { get; private set; }

        public void Dispose()
        {
            _exit.Set();
            _thread.Join();
        }
    }

    [Fact]
    public void Relative_paths_are_resolved_against_the_senders_folder_and_options_are_skipped()
    {
        var request = new LaunchRequest(OsPath(@"C:\work"), [OsPath(@"logs\a.txt"), "--data-dir", OsPath(@"D:\scratch"), OsPath(@"D:\b.txt"), " "]);

        Assert.Equal([OsPath(@"C:\work\logs\a.txt"), OsPath(@"D:\b.txt")], request.ResolvePaths());
    }

    [Fact]
    public void The_first_launch_becomes_primary_and_a_second_hands_its_files_over()
    {
        var key = NewKey();
        var received = new BlockingCollection<LaunchRequest>();
        using var primary = new FakeProcess(key, new LaunchRequest(OsPath(@"C:\"), []));
        Assert.True(primary.Instance!.IsPrimary);
        primary.Instance.Listen(received.Add);

        int? allowedPid = null;
        using var second = new FakeProcess(key, new LaunchRequest(OsPath(@"C:\work"), ["a.txt"]), pid => allowedPid = pid);

        Assert.Null(second.Instance); // delivered: the second process exits
        Assert.True(received.TryTake(out var request, TimeSpan.FromSeconds(5)));
        Assert.Equal([OsPath(@"C:\work\a.txt")], request!.ResolvePaths());
        Assert.Equal(Environment.ProcessId, allowedPid);
    }

    [Fact]
    public void Requests_that_arrive_before_the_window_listens_are_queued()
    {
        var key = NewKey();
        using var primary = new FakeProcess(key, new LaunchRequest(OsPath(@"C:\"), []));

        using (var early = new FakeProcess(key, new LaunchRequest(OsPath(@"C:\"), ["early.txt"])))
        {
            Assert.Null(early.Instance);
        }

        var received = new List<LaunchRequest>();
        primary.Instance!.Listen(received.Add);
        Assert.Equal(OsPath(@"C:\early.txt"), Assert.Single(received).ResolvePaths().Single());
    }

    [Fact]
    public void After_the_primary_exits_the_next_launch_becomes_primary()
    {
        var key = NewKey();
        new FakeProcess(key, new LaunchRequest(OsPath(@"C:\"), [])).Dispose();

        using var next = new FakeProcess(key, new LaunchRequest(OsPath(@"C:\"), []));

        Assert.True(next.Instance!.IsPrimary);
    }

    [Fact]
    public void Different_keys_do_not_share_an_instance()
    {
        using var a = new FakeProcess(NewKey(), new LaunchRequest(OsPath(@"C:\"), []));
        using var b = new FakeProcess(NewKey(), new LaunchRequest(OsPath(@"C:\"), []));

        Assert.True(a.Instance!.IsPrimary);
        Assert.True(b.Instance!.IsPrimary);
    }

    [Fact]
    public async Task Launches_at_the_same_time_elect_one_primary_and_lose_no_file()
    {
        const int launches = 12;
        var key = NewKey();
        var received = new ConcurrentBag<LaunchRequest>();
        var processes = await Task.WhenAll(Enumerable.Range(0, launches).Select(i => Task.Factory.StartNew(
            () => new FakeProcess(key, new LaunchRequest(_dir, [$"{i}.txt"])), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)));
        try
        {
            var primary = Assert.Single(processes, p => p.Instance is not null).Instance!;
            Assert.True(primary.IsPrimary);
            primary.Listen(received.Add);
            Assert.Equal(launches - 1, received.Select(r => r.ResolvePaths().Single()).Distinct().Count());
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }

    [UnixFact]
    public void A_socket_left_by_a_crash_is_removed_by_the_next_primary()
    {
        var key = NewKey();
        Directory.CreateDirectory(key);
        var stale = Path.Combine(_dir, "LogLens-stale.sock");
        File.WriteAllText(stale, string.Empty);
        File.WriteAllText(InstanceLock.AddressFileFor(InstanceLock.PathFor(key)), stale);

        using var next = new FakeProcess(key, new LaunchRequest(_dir, []));

        Assert.True(next.Instance!.IsPrimary);
        Assert.False(File.Exists(stale));
    }

    [UnixFact]
    public void A_profile_folder_that_cannot_be_used_never_stops_a_launch()
    {
        var key = NewKey();
        File.WriteAllText(key, "a file where the folder should be");

        using var process = new FakeProcess(key, new LaunchRequest(_dir, []));

        Assert.False(process.Instance!.IsPrimary);
    }

    [Theory]
    [InlineData(null, "instance.lock")]
    [InlineData(":0", "instance-0.lock")]
    [InlineData(":0.0", "instance-0.lock")]
    [InlineData("localhost:10.0", "instance-localhost-10.lock")]
    [InlineData("wayland-0", "instance-wayland-0.lock")]
    [InlineData("../x/:1", "instance----x--1.lock")]
    public void Each_display_has_its_own_lock_file(string? display, string fileName) => Assert.Equal(fileName, InstanceLock.FileNameFor(display));
}
