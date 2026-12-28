using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LogLens.Core.Remote;
using LogLens.Core.Settings;
using LogLens.Core.State;
using LogLens.Desktop.Views;
using LogLens.Infrastructure.Remote;
using LogLens.ViewModels;

namespace LogLens.Desktop.Tests;

/// <summary>Open from remote host (FR-O7) against a host in memory, with the app's own questions.</summary>
public sealed class RemoteDialogTests : LogViewTest
{
    private const string Secret = "Corr3ct Horse";

    private static readonly RemoteHost Web = new() { Name = "web01", Address = "web01.example.com", UserName = "deploy", StartFolder = "/var/log" };
    private static readonly RemoteHost Db = new() { Name = "db01", Address = "10.0.0.5", UserName = "admin", Port = 2222 };
    private static readonly RemoteHost Share = new() { Kind = RemoteHostKind.WindowsShare, Name = "File server", Address = @"\\srv\logs" };

    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public async Task A_host_is_connected_to_browsed_and_its_files_are_chosen(ThemePreference theme)
    {
        var window = ShowRemote(theme, new MemoryFolders());
        var hosts = Part<ListBox>(window, "HostList");
        Render(window, $"remote-hosts-{theme}");
        Assert.Equal(["web01", "db01", "File server", "build"], hosts.Items.Cast<RemoteHostItem>().Select(h => h.Host.DisplayName));
        Assert.True(hosts.ContainerFromIndex(0)!.IsFocused);

        Press(window, Key.Enter);
        await WaitFor(() => Files(window).ItemCount == 3);
        Assert.Equal(["today.log", "app-2.log", "app-1.log"], Files(window).Items.Cast<FolderFile>().Select(f => f.Name)); // newest first
        Assert.Equal("Open in tabs", Part<Button>(window, "PART_Primary").Content);
        Assert.False(Part<Button>(window, "PART_Primary").IsEnabled);

        Click(window, Files(window).ContainerFromIndex(1)!);
        Assert.True(Part<Button>(window, "PART_Primary").IsEnabled);
        Assert.False(Part<Button>(window, "PART_Secondary").IsEnabled);
        Click(window, Files(window).ContainerFromIndex(2)!);
        Render(window, $"remote-browse-{theme}");
        Assert.True(Part<Button>(window, "PART_Secondary").IsEnabled);

        // Ordering and filtering keep what is ticked and still listed.
        Part<ComboBox>(window, "SortBox").SelectedIndex = 0;
        Assert.Equal(["app-1.log", "app-2.log"], Files(window).Selection.SelectedItems.Cast<FolderFile>().Select(f => f.Name).Order());
        Part<TextBox>(window, "FileFilterBox").Text = "app-1";
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("app-1.log", Assert.Single(Files(window).Selection.SelectedItems.Cast<FolderFile>()).Name);
        Assert.StartsWith("1 selected · 2 folders, 1 matching file", Part<TextBlock>(window, "SummaryText").Text, StringComparison.Ordinal);

        Press(window, Key.Escape);
        Assert.Null(window.Dialogs.Current);
        Assert.Empty(ViewModel.Tabs);
    }

    [AvaloniaFact]
    public async Task Folders_open_with_the_keyboard_the_path_and_by_typing()
    {
        var window = ShowRemote(ThemePreference.Light, new MemoryFolders());
        Press(window, Key.Enter);
        await WaitFor(() => Files(window).ItemCount == 3);

        var folders = Part<ListBox>(window, "FolderList");
        folders.ContainerFromIndex(0)!.Focus();
        Press(window, Key.Enter);
        await WaitFor(() => Browser(window) is { Folder: "/var/log/app", IsBusy: false });
        Assert.Equal(RemoteStage.Browse, Dialog(window).ViewModel.Stage);
        Assert.True(Part<FolderPathBar>(window, "PathBar").IsKeyboardFocusWithin); // it has no sub-folders
        Assert.Equal(["/", "var", "log", "app"], Crumbs(window));

        Click(window, Crumb(window, "var"));
        await WaitFor(() => Browser(window) is { Folder: "/var", IsBusy: false });

        Press(window, Key.L, RawInputModifiers.Control);
        var box = Part<TextBox>(window, "PathBox");
        Assert.True(box.IsFocused);
        Press(window, Key.Escape); // back to the path, not out of the dialog
        Assert.False(box.IsVisible);
        Press(window, Key.L, RawInputModifiers.Control);
        window.KeyTextInput("/nowhere");
        Press(window, Key.Enter);
        await WaitFor(() => Part<SelectableTextBlock>(window, "BrowseErrorText").IsVisible);
        Render(window, "remote-folder-missing");
        Assert.Equal("This folder doesn't exist.", Part<SelectableTextBlock>(window, "BrowseErrorText").Text);

        Click(window, Part<Button>(window, "BrowseBackButton"));
        Assert.True(Part<ListBox>(window, "HostList").IsKeyboardFocusWithin);
        Assert.False(Files(window).IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public async Task A_long_path_hides_its_first_parts_and_the_arrows_list_sub_folders()
    {
        const string Deep = "/srv/applications/production/order-processing/logs/2026/december";
        var folders = new MemoryFolders { StartFolder = Deep };
        folders.Content[Deep] = [];
        folders.Content["/srv/applications/production/order-processing/logs/2026"] = [FolderAt(Deep), .. Enumerable.Range(1, 300).Select(i => FolderAt($"/x/{i:000}"))];
        var window = ShowRemote(ThemePreference.Light, folders);
        (window.Width, window.Height) = (window.MinWidth, window.MinHeight);
        Press(window, Key.Enter);
        await WaitFor(() => Browser(window) is { IsBusy: false });
        Render(window, "remote-minimum");

        Assert.False(Crumb(window, "applications").IsVisible);
        Assert.True(Crumb(window, "december").IsEffectivelyVisible);
        AssertButtonsInside(window);
        var more = Crumb(window, "Folders further up");
        Assert.True(more.IsVisible);
        Click(window, more);
        var hidden = (MenuFlyout)more.Flyout!;
        Assert.True(hidden.IsOpen);
        Assert.Contains("applications", hidden.Items.Cast<MenuItem>().Select(Text));
        hidden.Hide();

        var arrow = Crumb(window, "Folders in 2026");
        Click(window, arrow);
        var menu = (MenuFlyout)arrow.Flyout!;
        await WaitFor(() => menu.Items.Count > 1);
        Render(window, "remote-subfolders");
        Assert.Equal(201, menu.Items.Count); // a menu of thousands would take seconds
        Assert.Equal("101 more: open the folder to see them", Text((MenuItem)menu.Items[^1]!));
        ((MenuItem)menu.Items[^2]!).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await WaitFor(() => Browser(window)!.Folder != Deep);

        static string? Text(MenuItem item) => ((TextBlock)item.Header!).Text;
    }

    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public async Task A_host_is_added_checked_edited_and_removed(ThemePreference theme)
    {
        var window = ShowRemote(theme, new MemoryFolders());
        Click(window, Part<Button>(window, "AddHostButton"));
        Assert.True(Part<TextBox>(window, "NameBox").IsFocused);
        Assert.False(Part<Control>(window, "ForgetKeyButton").IsEffectivelyVisible); // nothing to forget yet
        Assert.Equal(OperatingSystem.IsWindows(), Part<RadioButton>(window, "ShareRadio").IsEffectivelyVisible);

        window.KeyTextInput("mail");
        Press(window, Key.Enter);
        Render(window, $"remote-edit-error-{theme}");
        Assert.Equal("Enter the host name or IP address.", Dialog(window).ViewModel.Form!.Error);
        Assert.True(Part<SelectableTextBlock>(window, "FormErrorText").IsEffectivelyVisible);

        Part<TextBox>(window, "AddressBox").Text = "mail.example.com";
        Part<TextBox>(window, "UserBox").Text = "ops";
        Part<NumericUpDown>(window, "PortBox").Value = 2200;
        Click(window, Part<Button>(window, "PART_Primary"));
        Assert.Equal(("mail", 2200, "ops"), (Saved().Name, Saved().Port, Saved().UserName));
        Assert.Equal("mail", Dialog(window).ViewModel.SelectedHost!.Host.Name);
        Assert.True(Part<ListBox>(window, "HostList").IsKeyboardFocusWithin);

        Click(window, Part<Button>(window, "DuplicateHostButton"));
        Assert.Equal("mail (copy)", Part<TextBox>(window, "NameBox").Text);
        Click(window, Part<Button>(window, "EditBackButton"));

        Click(window, Part<Button>(window, "EditHostButton"));
        Render(window, $"remote-edit-{theme}");
        Part<HyperlinkButton>(window, "ForgetKeyButton").BringIntoView(); // below the fold where Windows shares can be chosen too
        Dispatcher.UIThread.RunJobs();
        Click(window, Part<HyperlinkButton>(window, "ForgetKeyButton"));
        Assert.StartsWith("Forgotten", Part<TextBlock>(window, "ForgetKeyText").Text, StringComparison.Ordinal);
        Click(window, Part<Button>(window, "EditBackButton"));

        Click(window, Part<Button>(window, "RemoveHostButton"));
        Assert.DoesNotContain(Settings.Current.RemoteHosts, h => h.Name == "mail");

        RemoteHost Saved() => Settings.Current.RemoteHosts[^1];
    }

    [AvaloniaFact]
    public void The_filter_finds_hosts_and_Esc_clears_it_first()
    {
        var window = ShowRemote(ThemePreference.Light, new MemoryFolders());
        var filter = Part<TextBox>(window, "HostFilterBox");
        filter.Focus();
        window.KeyTextInput("2222");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("db01", Dialog(window).ViewModel.SelectedHost!.Host.Name);
        Assert.Equal(0, Part<ListBox>(window, "HostList").SelectedIndex);

        window.KeyTextInput("x");
        Render(window, "remote-no-match");
        Assert.True(Part<TextBlock>(window, "NoHostsText").IsVisible);
        Assert.False(Part<Button>(window, "PART_Primary").IsEnabled);

        Press(window, Key.Escape);
        Assert.Equal(4, Part<ListBox>(window, "HostList").ItemCount);
        Press(window, Key.Down);
        Assert.True(Part<ListBox>(window, "HostList").IsKeyboardFocusWithin);
    }

    [AvaloniaFact]
    public void A_saved_share_is_kept_but_not_offered_where_it_cant_be_opened()
    {
        var window = ShowRemote(ThemePreference.Light, new MemoryFolders());
        Dialog(window).ViewModel.SelectedHost = Dialog(window).ViewModel.Hosts.Single(h => h.IsShare);
        Render(window, "remote-share");

        Assert.Equal(OperatingSystem.IsWindows(), Part<Button>(window, "PART_Primary").IsEnabled);
        Assert.Equal(!OperatingSystem.IsWindows(), Part<TextBlock>(window, "UnavailableText").IsVisible);
        Assert.Contains(Share, Settings.Current.RemoteHosts);
    }

    [AvaloniaFact]
    public async Task Questions_go_on_top_and_a_wrong_password_is_asked_again()
    {
        var asked = new List<string?>();
        var window = ShowRemote(ThemePreference.Light, async (host, token) =>
        {
            var prompt = Service<ISshPrompt>();
            var target = SshTarget.From(host);
            Assert.True(await prompt.ConfirmHostKeyAsync(target, new HostKeyInfo("ssh-ed25519", "SHA256:abcdefghijklmnopqrstuvwxyz0123456789ABCDEFG", "x"), token));
            asked.Add(await prompt.AskPasswordAsync(target, null, token));
            asked.Add(await prompt.AskPasswordAsync(target, "That password was not accepted. Try again.", token));
            return new MemoryFolders();
        });

        Press(window, Key.Enter);
        var question = Assert.IsType<SshPromptDialog>(window.Dialogs.Current);
        Render(window, "remote-unknown-host");
        Assert.Equal("Unknown host", question.Title);
        Assert.Contains("SHA256:abc", Part<SelectableTextBlock>(question, "FingerprintText").Text);
        Press(window, Key.Enter);

        await WaitFor(() => window.Dialogs.Current is SshPromptDialog { Title: "Sign in to web01" });
        window.KeyTextInput("wrong");
        Render(window, "remote-password");
        Press(window, Key.Enter);
        await WaitFor(() => window.Dialogs.Current is SshPromptDialog { Error: not null });
        var box = Part<PasswordBox>(window.Dialogs.Current!, "SecretBox");
        Assert.Null(box.Text);
        window.KeyTextInput(Secret);
        Render(window, "remote-password-again");
        Press(window, Key.Enter);

        await WaitFor(() => Browser(window) is { IsBusy: false });
        Assert.Equal(["wrong", Secret], asked);
        Assert.Null(box.Text);
        Assert.IsType<RemoteDialog>(window.Dialogs.Current);
    }

    [AvaloniaFact]
    public async Task A_typed_password_is_not_given_to_assistive_technology_or_kept()
    {
        var window = ShowMainWindow();
        var answer = Service<ISshPrompt>().AskPasswordAsync(SshTarget.From(Web), null, CancellationToken.None);
        Dispatcher.UIThread.RunJobs();
        var dialog = window.Dialogs.Current!;
        var box = Part<PasswordBox>(dialog, "SecretBox");
        var peer = ControlAutomationPeer.CreatePeerForElement(box);
        var told = new List<object?>();
        peer.PropertyChanged += (_, e) => told.AddRange([e.OldValue, e.NewValue]);

        window.KeyTextInput(Secret);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(Secret, box.Text);
        Assert.Equal(string.Empty, peer.GetProvider<IValueProvider>()!.Value);
        Assert.Equal("Password", peer.GetName());
        Assert.DoesNotContain(told, value => value is string text && Secret.Contains(text, StringComparison.Ordinal) && text.Length > 0);
        box.SelectAll();
        Assert.False(box.CanCopy || box.CanCut || box.CanUndo);

        Press(window, Key.Escape);
        Assert.Null(await answer);
        Assert.Null(box.Text);
    }

    [AvaloniaFact]
    public async Task Connecting_can_be_given_up_at_every_point()
    {
        var tokens = new List<CancellationToken>();
        var window = ShowRemote(ThemePreference.Light, async (host, token) =>
        {
            tokens.Add(token);
            if (tokens.Count == 2 && await Service<ISshPrompt>().AskPasswordAsync(SshTarget.From(host), null, token) is null)
            {
                throw new OperationCanceledException();
            }

            await Task.Delay(Timeout.Infinite, token);
            return new MemoryFolders();
        });

        // While it is connecting.
        Press(window, Key.Enter);
        Render(window, "remote-connecting");
        var back = Part<Button>(window, "StopConnectingButton");
        Assert.True(back.IsFocused);
        Click(window, back);
        Assert.True(tokens[0].IsCancellationRequested);
        Assert.True(Dialog(window).ViewModel.IsHosts);
        await WaitFor(() => Part<Button>(window, "PART_Primary").IsEnabled);

        // At a question.
        Press(window, Key.Enter);
        await WaitFor(() => window.Dialogs.Current is SshPromptDialog);
        Press(window, Key.Escape);
        await WaitFor(() => Dialog(window).ViewModel.IsHosts);
        Assert.Null(Dialog(window).ViewModel.HostsError); // the user knows
        await WaitFor(() => Part<Button>(window, "PART_Primary").IsEnabled);

        // With the dialog.
        Press(window, Key.Enter);
        await WaitFor(() => tokens.Count == 3);
        Press(window, Key.Escape);
        Assert.Null(window.Dialogs.Current);
        Assert.True(tokens[2].IsCancellationRequested);
    }

    [AvaloniaFact]
    public async Task A_question_goes_away_with_what_asked_it()
    {
        var window = ShowMainWindow();
        using var cancellation = new CancellationTokenSource();
        var answer = Service<ISshPrompt>().AskPassphraseAsync(SshTarget.From(Web), "/home/me/.ssh/id_rsa", null, cancellation.Token);
        Render(window, "remote-passphrase");
        Assert.Equal("Skip this key", window.Dialogs.Current!.CloseText); // not the host's own key

        await cancellation.CancelAsync();
        Assert.Null(await answer);
        Assert.Null(window.Dialogs.Current);
        Assert.Null(await Service<ISshPrompt>().AskPasswordAsync(SshTarget.From(Web), null, cancellation.Token));
        Assert.Null(window.Dialogs.Current);
    }

    [AvaloniaFact]
    public async Task A_host_that_cant_be_reached_says_why()
    {
        var window = ShowRemote(ThemePreference.Dark, (host, _) => throw new SshConnectFailedException($"{host.Address} refused the connection on port 22. Is an SSH server running there?"));
        Press(window, Key.Enter);
        await WaitFor(() => Part<SelectableTextBlock>(window, "HostsErrorText").IsVisible);
        Render(window, "remote-error");
        Assert.True(Part<Button>(window, "PART_Primary").IsEnabled);

        Dialog(window).ViewModel.SelectedHost = Dialog(window).ViewModel.Hosts[1];
        Click(window, Part<Button>(window, "EditHostButton"));
        Click(window, Part<Button>(window, "EditBackButton"));
        Assert.False(Part<SelectableTextBlock>(window, "HostsErrorText").IsVisible);
    }

    [AvaloniaFact]
    public async Task A_folder_with_very_many_files_stays_usable()
    {
        var folders = new MemoryFolders();
        folders.Content["/var/log"] = [.. Enumerable.Range(0, 50_000).Select(i => FileAt($"/var/log/app-{i:00000}.log", i))];
        var window = ShowRemote(ThemePreference.Light, folders);
        Press(window, Key.Enter);
        await WaitFor(() => Files(window).ItemCount == 50_000);

        Click(window, Part<HyperlinkButton>(window, "SelectAllButton"));
        Assert.Equal(50_000, Dialog(window).ViewModel.ChosenFiles.Count);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Part<ComboBox>(window, "SortBox").SelectedIndex = 0; // keeps them all
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(50_000, Files(window).Selection.SelectedItems.Count);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(3), $"Ordering took {watch.Elapsed}");
        Assert.InRange(Files(window).GetRealizedContainers().Count(), 1, 60);
    }

    [AvaloniaFact]
    public async Task Closing_the_window_at_a_question_of_the_restored_session_keeps_the_session()
    {
        const string Tab = "sftp://deploy@127.0.0.1:1/var/log/a.log";
        var store = Service<IStateStore>();
        var session = new SessionState { Tabs = [new SessionTab { Path = Tab }, new SessionTab { Path = WriteLog("b.log") }] };
        store.Save(store.Load() with { Session = session });
        MainWindow? window = null;
        var viewModel = new MainViewModel(
            Service<Core.Streaming.ILogStreamFactory>(),
            Service<RecentFilesService>(),
            new SessionService(store),
            Service<BookmarkService>(),
            remote: new AskingConnector(new SshPrompts(() => window!.Dialogs)));
        window = new MainWindow(viewModel, Settings, Service<Services.RemoteHosts>(), Service<Infrastructure.AppPaths>(), Serilog.Core.Logger.None);
        window.Show();

        var restoring = viewModel.RestoreSessionAsync();
        Dispatcher.UIThread.RunJobs();
        Render(window, "remote-connecting-session");
        Assert.True(Part<Panel>(window, "ConnectingOverlay").IsVisible);
        Assert.Equal("Connecting to 127.0.0.1…", viewModel.ConnectingText);
        Assert.IsType<SshPromptDialog>(window.Dialogs.Current);
        window.Close();
        await restoring;

        Assert.Equal(2, store.Load().Session.Tabs.Count);
    }

    [AvaloniaFact]
    public void The_start_screen_and_the_shortcut_open_the_dialog()
    {
        var window = ShowMainWindow();
        Render(window, "empty-with-remote");
        Click(window, Part<Button>(window, "OpenRemoteButton"));
        Render(window, "remote-empty");
        Assert.IsType<RemoteDialog>(window.Dialogs.Current);
        Assert.True(Part<Button>(window, "AddHostButton").IsFocused);
        Press(window, Key.Escape);
        Press(window, Key.R, RawInputModifiers.Control | RawInputModifiers.Shift);
        Assert.IsType<RemoteDialog>(window.Dialogs.Current);
    }

    private MainWindow ShowRemote(ThemePreference theme, IRemoteFolders folders) => ShowRemote(theme, (_, _) => Task.FromResult(folders));

    /// <summary>The dialog with three saved hosts and one from ~/.ssh/config, connecting with <paramref name="connect"/>.</summary>
    private MainWindow ShowRemote(ThemePreference theme, Func<RemoteHost, CancellationToken, Task<IRemoteFolders>> connect)
    {
        Directory.CreateDirectory(Path.Combine(Folder, ".ssh"));
        File.WriteAllText(Path.Combine(Folder, ".ssh", "config"), "Host build\n  HostName build.example.com\n  User ci\n");
        Settings.Update(s => s with { RemoteHosts = [Web, Db, Share] });
        var window = ShowMainWindow(theme);
        window.RemoteOpener = connect;
        Press(window, Key.R, RawInputModifiers.Control | RawInputModifiers.Shift);
        return window;
    }

    private static RemoteDialog Dialog(MainWindow window) => window.GetVisualDescendants().OfType<RemoteDialog>().Single();

    private static RemoteBrowserViewModel? Browser(MainWindow window) => Dialog(window).ViewModel.Browser;

    private static CheckList Files(MainWindow window) => Part<CheckList>(window, "FileList");

    private static Button Crumb(MainWindow window, string name)
        => Part<StackPanel>(window, "Parts").Children.OfType<Button>().Single(b => Avalonia.Automation.AutomationProperties.GetName(b) == name);

    private static IEnumerable<string?> Crumbs(MainWindow window)
        => Part<StackPanel>(window, "Parts").Children.OfType<Button>().Where(b => b.IsVisible && b.Content is TextBlock).Select(b => ((TextBlock)b.Content!).Text);

    private static void AssertButtonsInside(MainWindow window)
    {
        foreach (var name in new[] { "PART_Primary", "PART_Secondary", "PART_Close" })
        {
            var at = Centre(Part<Button>(window, name), window);
            Assert.InRange(at.X, 0, window.Width);
            Assert.InRange(at.Y, 0, window.Height);
        }
    }

    private static RemoteEntry FolderAt(string path) => new(RemoteLocation.FileName(path), path, true, 0, default);

    private static RemoteEntry FileAt(string path, int minute)
        => new(RemoteLocation.FileName(path), "sftp://deploy@web01.example.com" + path, false, 1_500_000, new DateTime(2026, 11, 13, 10, 0, 0).AddMinutes(minute));

    private sealed class MemoryFolders : IRemoteFolders
    {
        public Dictionary<string, RemoteEntry[]> Content { get; } = new()
        {
            ["/var/log"] = [FolderAt("/var/log/app"), FolderAt("/var/log/my_logs"), FileAt("/var/log/app-1.log", 1), FileAt("/var/log/app-2.log", 2), FileAt("/var/log/today.log", 3), FileAt("/var/log/lastlog", 4)],
            ["/var/log/app"] = [],
            ["/var"] = [FolderAt("/var/log")],
        };

        public string DisplayName => "web01";

        public string StartFolder { get; init; } = "/var/log";

        public string? Parent(string folder) => folder == "/" ? null : RemoteLocation.Parent(folder);

        public async Task<IReadOnlyList<RemoteEntry>> ListAsync(string folder, CancellationToken cancellationToken)
        {
            await Task.Yield();
            return Content.TryGetValue(folder, out var entries) ? entries : throw new DirectoryNotFoundException();
        }
    }

    private sealed class AskingConnector(ISshPrompt prompt) : IRemoteConnector
    {
        public async Task<RemoteConnectResult> ConnectAsync(string path, CancellationToken cancellationToken)
        {
            if (!RemoteLocation.IsRemote(path))
            {
                return RemoteConnectResult.Success;
            }

            return new RemoteConnectResult(await prompt.AskPasswordAsync(new SshTarget("127.0.0.1", 1, "deploy", string.Empty, "x"), null, cancellationToken) is not null, Cancelled: true);
        }
    }
}
