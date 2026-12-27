using LogLens.Core.Remote;

namespace LogLens.ViewModels.Tests;

/// <summary><em>Open from remote host</em> (FR-O7) from the host list over connecting to the chosen files.</summary>
public sealed class RemoteDialogViewModelTests
{
    private static readonly RemoteHost Web = new() { Name = "web01", Address = "web01.example.com", UserName = "deploy" };
    private static readonly RemoteHost Share = new() { Kind = RemoteHostKind.WindowsShare, Name = "File server", Address = @"\\srv\logs" };

    private readonly List<RemoteHost> _forgotten = [];
    private IReadOnlyList<RemoteHost>? _saved;

    private RemoteDialogViewModel Make(Func<RemoteHost, CancellationToken, Task<IRemoteFolders>>? connect = null, bool shares = false, params RemoteHost[] hosts)
        => new(
            new RemoteHostsViewModel(hosts.Length > 0 ? hosts : [Web, Share], [], saved => _saved = saved, shares),
            connect ?? ((_, _) => Task.FromResult<IRemoteFolders>(new Folders())),
            _forgotten.Add,
            "*.log");

    [Fact]
    public async Task Connecting_shows_the_folders_and_the_ticked_files_are_opened()
    {
        var vm = Make();
        Assert.True(vm.IsHosts && vm.CanPrimary);
        Assert.False(await vm.AcceptAsync());

        Assert.True(vm.IsBrowse);
        Assert.Equal(("Open in tabs", "Merge into one view"), (vm.PrimaryText, vm.SecondaryText));
        Assert.Equal("app", Assert.Single(vm.Folders).Name);
        Assert.Equal(["b.log", "a.log"], vm.Files.Select(f => f.Name)); // newest first
        Assert.False(vm.CanPrimary);
        Assert.False(await vm.AcceptAsync());

        vm.Choose(vm.Files);
        Assert.True(vm.CanPrimary && vm.CanMerge);
        Assert.Equal(["sftp://u@h/a.log", "sftp://u@h/b.log"], vm.ChosenPaths);
        Assert.StartsWith("2 selected · 1 folder, 2 matching files", vm.Summary, StringComparison.Ordinal);
        Assert.True(await vm.AcceptAsync());

        var folders = vm.Folders;
        vm.FileFilter = "a";
        Assert.Equal(["sftp://u@h/a.log"], vm.ChosenPaths);
        Assert.Same(folders, vm.Folders);
        vm.FileFilter = "x";
        Assert.True(vm.HasNoFiles);
        Assert.StartsWith("No files match the filter", vm.NoFilesText, StringComparison.Ordinal);

        vm.BackToHosts();
        Assert.True(vm.IsHosts);
        Assert.Empty(vm.ChosenPaths);
    }

    [Theory]
    [InlineData(0, "a.log")]
    [InlineData(1, "b.log")]
    [InlineData(2, "b.log")]
    [InlineData(3, "a.log")]
    public async Task Each_order_is_what_it_is_called(int index, string first)
    {
        var vm = Make();
        await vm.ConnectAsync();
        vm.SortIndex = index;
        Assert.Equal(index, vm.SortIndex);
        Assert.Equal(first, vm.Files[0].Name);
    }

    [Fact]
    public async Task A_failure_is_said_a_declined_question_is_not()
    {
        Exception failure = new IOException("web01 didn't answer in time.");
        var vm = Make((_, _) => Task.FromException<IRemoteFolders>(failure));
        await vm.ConnectAsync();
        Assert.True(vm.IsHosts);
        Assert.Equal("web01 didn't answer in time.", vm.HostsError);

        failure = new OperationCanceledException();
        await vm.ConnectAsync();
        Assert.True(vm.IsHosts);
        Assert.Null(vm.HostsError);

        failure = new InvalidOperationException("a bug");
        await Assert.ThrowsAsync<InvalidOperationException>(vm.ConnectAsync);
        Assert.True(vm.IsHosts); // not stuck
    }

    [Fact]
    public async Task What_was_given_up_changes_nothing_when_it_finishes_after_all()
    {
        var answers = new List<TaskCompletionSource<IRemoteFolders>>();
        var tokens = new List<CancellationToken>();
        var vm = Make((_, token) =>
        {
            answers.Add(new());
            tokens.Add(token);
            return answers[^1].Task;
        });

        var first = vm.ConnectAsync();
        Assert.True(vm.IsConnecting);
        Assert.False(vm.CanPrimary);
        vm.BackToHosts();
        Assert.True(tokens[0].IsCancellationRequested);

        var second = vm.ConnectAsync();
        answers[0].SetException(new IOException("too late"));
        await first;
        Assert.True(vm.IsConnecting);
        Assert.Null(vm.HostsError);

        vm.Dispose();
        Assert.True(tokens[1].IsCancellationRequested);
        answers[1].SetResult(new Folders());
        await second;
        Assert.Null(vm.Browser);
    }

    [Fact]
    public void A_host_is_checked_saved_and_selected()
    {
        var vm = Make();
        vm.AddHost();
        Assert.Equal("Save", vm.PrimaryText);
        Assert.False(vm.Form!.CanForgetKey);
        vm.Form.Address = "db01";
        _ = vm.AcceptAsync();
        Assert.Equal("Enter the user name to sign in with.", vm.Form.Error);
        Assert.Null(_saved);

        vm.Form.UserName = "ops";
        vm.Form.Port = null; // cleared: the usual one
        _ = vm.AcceptAsync();
        Assert.Equal(new RemoteHost { Name = "db01", Address = "db01", UserName = "ops" }, _saved![^1]);
        Assert.True(vm.IsHosts);
        Assert.Equal("db01", vm.SelectedHost!.Host.Name);

        vm.EditHost();
        vm.Form!.ForgetKey();
        Assert.Equal("db01", Assert.Single(_forgotten).Address);
        Assert.NotNull(vm.Form.ForgetKeyResult);
    }

    [Fact]
    public async Task A_share_is_listed_kept_and_editable_but_not_connected_to_where_there_are_none()
    {
        var vm = Make(hosts: [Share]);
        Assert.False(vm.CanPrimary || vm.CanDuplicateHost);
        Assert.True(vm.CanEditHost && vm.CanRemoveHost);
        Assert.Contains("only be browsed on Windows", vm.UnavailableText);
        Assert.Contains("only available on Windows", vm.SelectedHost!.AccessibleName);
        await vm.ConnectAsync();
        Assert.True(vm.IsHosts);

        vm.EditHost();
        Assert.False(vm.Form!.CanChooseKind);
        vm.Form.Name = "Archive";
        await vm.AcceptAsync();
        Assert.Equal(Share with { Name = "Archive" }, Assert.Single(_saved!));

        var windows = Make(shares: true, hosts: [Share]);
        Assert.True(windows.CanPrimary);
        Assert.Null(windows.UnavailableText);
    }

    private sealed class Folders : IRemoteFolders
    {
        public string DisplayName => "web01";

        public string StartFolder => "/";

        public string? Parent(string folder) => null;

        public Task<IReadOnlyList<RemoteEntry>> ListAsync(string folder, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<RemoteEntry>>(
        [
            new("app", "/app", true, 0, default),
            new("a.log", "sftp://u@h/a.log", false, 1, new DateTime(2026, 1, 1)),
            new("b.log", "sftp://u@h/b.log", false, 1, new DateTime(2026, 1, 2)),
        ]);
    }
}
