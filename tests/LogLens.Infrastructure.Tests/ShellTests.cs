using LogLens.Infrastructure.Shell;

namespace LogLens.Infrastructure.Tests;

/// <summary>Open with as the settings show it (FR-P5), and opening a folder.</summary>
public sealed class ShellTests : IDisposable
{
    private const string App = "/apps/LogLens";

    private readonly string _dir = Directory.CreateTempSubdirectory("loglens-shell-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void Open_with_is_registered_and_removed()
    {
        var openWith = new OpenWithRegistration(new Fake(), App);
        var state = openWith.Read();
        Assert.Equal((false, "Not registered."), (state.CanRemove, state.Text));
        Assert.Equal(LogFileTypes.Default, state.Chosen);

        Assert.StartsWith("Tick at least one", openWith.Register([]).Text, StringComparison.Ordinal);

        state = openWith.Register([".txt"]);
        Assert.Equal((true, "Registered for .txt."), (state.CanRemove, state.Text));
        Assert.Equal([".txt"], state.Chosen);

        Assert.Equal("Not registered.", openWith.Unregister(state.Chosen).Text);
    }

    [Fact]
    public void Another_copy_and_a_failure_are_explained()
    {
        var fake = new Fake { Exe = "/old/LogLens", Extensions = [".log"] };
        var openWith = new OpenWithRegistration(fake, App);
        Assert.Contains("another place (/old/LogLens)", openWith.Read().Text, StringComparison.Ordinal);

        fake.Failure = new UnauthorizedAccessException("Denied");
        var state = openWith.Register([".clef"]);
        Assert.Equal("Couldn't change the registration: Denied", state.Text);
        Assert.Equal([".clef"], state.Chosen);
    }

    [Fact]
    public async Task Without_a_file_manager_opening_a_folder_says_so()
    {
        var folder = Path.Combine(_dir, "new");
        var ex = await Assert.ThrowsAsync<IOException>(() => FolderOpener.OpenAsync(folder, "loglens-no-such-program", checkExitCode: true));
        Assert.Contains("no file manager", ex.Message, StringComparison.Ordinal);
        Assert.True(Directory.Exists(folder));

        if (!OperatingSystem.IsWindows())
        {
            await Assert.ThrowsAsync<IOException>(() => FolderOpener.OpenAsync(folder, "false", checkExitCode: true));
            await FolderOpener.OpenAsync(folder, "true", checkExitCode: true);
        }
    }

    private sealed class Fake : IFileAssociations
    {
        public string? Exe { get; set; }

        public IReadOnlyList<string> Extensions { get; set; } = [];

        public Exception? Failure { get; set; }

        public void Register(string exePath, IEnumerable<string> extensions)
        {
            if (Failure is not null)
            {
                throw Failure;
            }

            (Exe, Extensions) = (exePath, [.. extensions]);
        }

        public void Unregister(string exePath) => (Exe, Extensions) = (null, []);

        public IReadOnlyList<string> RegisteredExtensions() => Extensions;

        public AssociationStatus StatusFor(string exePath) => Exe is null ? AssociationStatus.NotRegistered
            : Exe == exePath ? AssociationStatus.Registered : AssociationStatus.RegisteredElsewhere;

        public string? RegisteredExePath() => Exe;
    }
}
