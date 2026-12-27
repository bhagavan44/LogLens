using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using LogLens.Core.Remote;

namespace LogLens.ViewModels;

/// <summary>What <em>Open from remote host</em> shows.</summary>
public enum RemoteStage
{
    /// <summary>The list of hosts.</summary>
    Hosts,

    /// <summary>A host being added or edited.</summary>
    Edit,

    Connecting,

    /// <summary>The folders of the connected host.</summary>
    Browse,
}

/// <summary>
/// <em>File ▸ Open from remote host</em> (FR-O7): goes from the host list (<see cref="RemoteHostsViewModel"/>) or the form for a host
/// (<see cref="RemoteHostFormViewModel"/>) over connecting to browsing the host's folders (<see cref="RemoteBrowserViewModel"/>) and choosing
/// files in them. The questions asked while connecting are up to whoever connects.
/// </summary>
public sealed partial class RemoteDialogViewModel : ObservableObject, IDisposable
{
    private readonly RemoteHostsViewModel _hosts;
    private readonly Func<RemoteHost, CancellationToken, Task<IRemoteFolders>> _connect;
    private readonly Action<RemoteHost> _forgetKey;
    private string _patterns;
    private CancellationTokenSource? _connecting;
    private IReadOnlyList<FolderFile> _chosen = [];

    /// <param name="hosts">The host list.</param>
    /// <param name="connect">Connects to a host, asking the user what it needs. Fails with an <see cref="IOException"/> that says why, or is cancelled.</param>
    /// <param name="forgetKey">Forgets the host key accepted for a host.</param>
    /// <param name="patterns">The file patterns to start with.</param>
    public RemoteDialogViewModel(
        RemoteHostsViewModel hosts,
        Func<RemoteHost, CancellationToken, Task<IRemoteFolders>> connect,
        Action<RemoteHost> forgetKey,
        string patterns)
    {
        _hosts = hosts ?? throw new ArgumentNullException(nameof(hosts));
        _connect = connect ?? throw new ArgumentNullException(nameof(connect));
        _forgetKey = forgetKey ?? throw new ArgumentNullException(nameof(forgetKey));
        _patterns = patterns;
    }

    // ------------------------------------------------------------------ stages and buttons

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHosts), nameof(IsEdit), nameof(IsConnecting), nameof(IsBrowse), nameof(PrimaryText), nameof(SecondaryText), nameof(CanPrimary))]
    public partial RemoteStage Stage { get; private set; }

    public bool IsHosts => Stage == RemoteStage.Hosts;

    public bool IsEdit => Stage == RemoteStage.Edit;

    public bool IsConnecting => Stage == RemoteStage.Connecting;

    public bool IsBrowse => Stage == RemoteStage.Browse;

    /// <summary>The first button.</summary>
    public string PrimaryText => Stage switch
    {
        RemoteStage.Edit => "Save",
        RemoteStage.Browse => "Open in tabs",
        _ => "Connect",
    };

    public bool CanPrimary => Stage switch
    {
        RemoteStage.Hosts => CanConnect,
        RemoteStage.Edit => true,
        RemoteStage.Browse => _chosen.Count >= 1,
        _ => false,
    };

    /// <summary>The second button; null for none.</summary>
    public string? SecondaryText => IsBrowse ? "Merge into one view" : null;

    public bool CanMerge => _chosen.Count >= 2;

    /// <summary>The first button was chosen: connects, or saves the host. True when files are chosen, and the dialog is done.</summary>
    public async Task<bool> AcceptAsync()
    {
        switch (Stage)
        {
            case RemoteStage.Hosts:
                await ConnectAsync();
                return false;
            case RemoteStage.Edit:
                SaveHost();
                return false;
            default:
                return CanPrimary;
        }
    }

    /// <summary>Goes back to the host list from anywhere; what is connecting is given up.</summary>
    public void BackToHosts()
    {
        StopConnecting();
        StopBrowsing();
        HostsError = null;
        Form = null;
        Stage = RemoteStage.Hosts;
    }

    /// <summary>The dialog closed: stops connecting and reading folders.</summary>
    public void Dispose()
    {
        StopConnecting();
        if (Browser is { } browser)
        {
            browser.PropertyChanged -= OnBrowserChanged;
            browser.Stop();
        }
    }

    // ------------------------------------------------------------------ hosts

    public IReadOnlyList<RemoteHostItem> Hosts => _hosts.Items;

    public RemoteHostItem? SelectedHost
    {
        get => _hosts.Selected;
        set
        {
            _hosts.Select(value);
            SelectionChanged();
        }
    }

    public string HostFilter
    {
        get => _hosts.Filter;
        set
        {
            if (value != _hosts.Filter)
            {
                _hosts.SetFilter(value);
                HostsChanged();
            }
        }
    }

    public bool HasNoHosts => _hosts.Items.Count == 0;

    public string NoHostsText => _hosts.EmptyText;

    public bool CanConnect => _hosts.CanConnect;

    public bool CanEditHost => _hosts.CanEdit;

    public bool CanDuplicateHost => _hosts.CanDuplicate;

    public bool CanRemoveHost => _hosts.CanRemove;

    /// <summary>Why the selected host can't be connected to on this system; null when it can.</summary>
    public string? UnavailableText => SelectedHost is { IsAvailable: false } ? RemoteHostItem.UnavailableText : null;

    /// <summary>Why connecting failed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHostsError))]
    public partial string? HostsError { get; private set; }

    public bool HasHostsError => HostsError is not null;

    public void RemoveHost()
    {
        _hosts.RemoveSelected();
        HostsChanged();
    }

    private void HostsChanged()
    {
        OnPropertyChanged(nameof(Hosts));
        OnPropertyChanged(nameof(HostFilter));
        OnPropertyChanged(nameof(HasNoHosts));
        OnPropertyChanged(nameof(NoHostsText));
        SelectionChanged();
    }

    private void SelectionChanged()
    {
        OnPropertyChanged(nameof(SelectedHost));
        OnPropertyChanged(nameof(CanConnect));
        OnPropertyChanged(nameof(CanEditHost));
        OnPropertyChanged(nameof(CanDuplicateHost));
        OnPropertyChanged(nameof(CanRemoveHost));
        OnPropertyChanged(nameof(UnavailableText));
        OnPropertyChanged(nameof(CanPrimary));
    }

    // ------------------------------------------------------------------ adding and editing a host

    /// <summary>The form while a host is added or edited.</summary>
    [ObservableProperty]
    public partial RemoteHostFormViewModel? Form { get; private set; }

    public void AddHost() => BeginEdit(RemoteHostsViewModel.AddHost());

    public void EditHost() => BeginEdit(_hosts.EditSelected());

    /// <summary>Opens the form filled in with the selected host's details, saved as a new host.</summary>
    public void DuplicateHost() => BeginEdit(_hosts.DuplicateSelected());

    private void BeginEdit(RemoteHostEdit? edit)
    {
        if (edit is null || Stage != RemoteStage.Hosts)
        {
            return;
        }

        HostsError = null;
        Form = new RemoteHostFormViewModel(edit, _hosts.SharesSupported, _forgetKey);
        Stage = RemoteStage.Edit;
    }

    private void SaveHost()
    {
        if (Form is not { } form)
        {
            return;
        }

        form.Error = _hosts.Save(form.ToHost(), form.Replaces);
        if (form.Error is null)
        {
            HostsChanged();
            BackToHosts();
        }
    }

    // ------------------------------------------------------------------ connecting

    [ObservableProperty]
    public partial string ConnectingText { get; private set; } = string.Empty;

    /// <summary>Connects to the selected host and shows its folders. Going back or closing the dialog gives up at once.</summary>
    public async Task ConnectAsync()
    {
        if (Stage != RemoteStage.Hosts || !CanConnect || SelectedHost is not { Host: { } host })
        {
            return;
        }

        HostsError = null;
        using var cancellation = _connecting = new CancellationTokenSource();
        ConnectingText = $"Connecting to {host.Summary}…";
        Stage = RemoteStage.Connecting;
        try
        {
            var folders = await _connect(host, cancellation.Token);
            if (!cancellation.IsCancellationRequested)
            {
                StartBrowsing(folders);
            }
        }
        catch (OperationCanceledException)
        {
            // given up, or a question was declined
        }
        catch (Exception ex) when (ex is IOException || cancellation.IsCancellationRequested)
        {
            if (!cancellation.IsCancellationRequested)
            {
                HostsError = ex.Message;
            }
        }
        finally
        {
            if (ReferenceEquals(_connecting, cancellation))
            {
                _connecting = null;
                if (Stage == RemoteStage.Connecting)
                {
                    Stage = RemoteStage.Hosts;
                }
            }
        }
    }

    private void StopConnecting()
    {
        var connecting = _connecting;
        _connecting = null;
        connecting?.Cancel();
    }

    // ------------------------------------------------------------------ browsing

    /// <summary>The names of the file orders, in the order of <see cref="SortIndex"/>.</summary>
    public static IReadOnlyList<string> Sorts { get; } = ["Name (A–Z)", "Name (Z–A)", "Modified (newest first)", "Modified (oldest first)"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HostName), nameof(FileFilter), nameof(SortIndex))]
    public partial RemoteBrowserViewModel? Browser { get; private set; }

    public string? HostName => Browser?.HostName;

    [ObservableProperty]
    public partial IReadOnlyList<RemoteEntry> Folders { get; private set; } = [];

    /// <summary>The files in the folder that match the pattern and the filter.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<FolderFile> Files { get; private set; } = [];

    /// <summary>The files that are ticked, among <see cref="Files"/>. They stay ticked when the listing is ordered or filtered again and still has them.</summary>
    public IReadOnlyList<FolderFile> ChosenFiles => _chosen;

    /// <summary>The ticked files (<c>sftp://</c> locations or share paths), by name — date order for rolling logs.</summary>
    public IReadOnlyList<string> ChosenPaths
        => [.. _chosen.Select(f => f.Path).Order(StringComparer.OrdinalIgnoreCase).ThenBy(p => p, StringComparer.Ordinal)];

    /// <summary>The file name patterns, kept for the next time.</summary>
    public string Patterns
    {
        get => _patterns;
        set
        {
            _patterns = value ?? string.Empty;
            if (Browser is { } browser)
            {
                browser.Patterns = _patterns;
            }

            OnPropertyChanged();
        }
    }

    public string FileFilter
    {
        get => Browser?.Filter ?? string.Empty;
        set => Browser?.Filter = value;
    }

    /// <summary>Which of <see cref="Sorts"/> the files are in.</summary>
    public int SortIndex
    {
        get => (Browser?.SortBy ?? RemoteSort.Modified, Browser?.SortDescending ?? true) switch
        {
            (RemoteSort.Name, false) => 0,
            (RemoteSort.Name, true) => 1,
            (_, true) => 2,
            _ => 3,
        };
        set
        {
            if (value >= 0)
            {
                Browser?.Sort(value < 2 ? RemoteSort.Name : RemoteSort.Modified, descending: value is 1 or 2);
            }
        }
    }

    public bool IsReading => Browser is { IsBusy: true };

    public string? BrowseError => Browser?.Error;

    public bool CanGoUp => Browser is { CanGoUp: true };

    public bool HasNoFolders => Browser is { IsBusy: false, Error: null } && Folders.Count == 0;

    public bool HasNoFiles => Browser is { IsBusy: false, Error: null } && Files.Count == 0;

    public string NoFilesText => FileFilter.Length > 0
        ? "No files match the filter. Change or clear it to see more files."
        : "No matching files here. Change the pattern below to see other files.";

    /// <summary>"2 selected · 3 folders, 12 matching files".</summary>
    public string Summary => Browser is not { } browser ? string.Empty
        : _chosen.Count > 0 ? string.Create(CultureInfo.InvariantCulture, $"{_chosen.Count:N0} selected · {browser.Summary}")
        : browser.Summary;

    /// <summary>The user ticked <paramref name="files"/> in the list.</summary>
    public void Choose(IEnumerable<FolderFile> files)
    {
        _chosen = [.. files];
        BrowseStateChanged();
    }

    public Task OpenFolderAsync(string folder) => Browser?.OpenFolderAsync(folder) ?? Task.CompletedTask;

    public Task UpAsync() => Browser?.UpAsync() ?? Task.CompletedTask;

    public Task RefreshAsync() => Browser?.RefreshAsync() ?? Task.CompletedTask;

    private void StartBrowsing(IRemoteFolders folders)
    {
        StopBrowsing();
        var browser = new RemoteBrowserViewModel(folders, _patterns);
        browser.PropertyChanged += OnBrowserChanged;
        Browser = browser;
        Stage = RemoteStage.Browse;
        _ = browser.LoadAsync();
    }

    private void StopBrowsing()
    {
        if (Browser is not { } browser)
        {
            return;
        }

        browser.PropertyChanged -= OnBrowserChanged;
        browser.Stop();
        Browser = null;
        _chosen = [];
        Folders = [];
        Files = [];
        BrowseStateChanged();
    }

    private void OnBrowserChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(RemoteBrowserViewModel.Entries):
                ShowEntries(Browser!.Entries);
                break;
            case nameof(RemoteBrowserViewModel.IsBusy) or nameof(RemoteBrowserViewModel.Error) or nameof(RemoteBrowserViewModel.Summary):
                BrowseStateChanged();
                break;
        }
    }

    private void ShowEntries(IReadOnlyList<RemoteEntry> entries)
    {
        var ticked = _chosen.Select(f => f.Path).ToHashSet(StringComparer.Ordinal);
        var folders = entries.Where(e => e.IsFolder).ToList();
        var files = entries.Where(e => !e.IsFolder).Select(e => new FolderFile(e.Path, e.Name, e.Length, e.LastWriteTime)).ToList();
        _chosen = ticked.Count == 0 ? [] : files.Where(f => ticked.Contains(f.Path)).ToList();
        if (!folders.SequenceEqual(Folders)) // filtering and ordering the files leaves the folders alone
        {
            Folders = folders;
        }

        Files = files;
        BrowseStateChanged();
    }

    private void BrowseStateChanged()
    {
        OnPropertyChanged(nameof(IsReading));
        OnPropertyChanged(nameof(BrowseError));
        OnPropertyChanged(nameof(CanGoUp));
        OnPropertyChanged(nameof(HasNoFolders));
        OnPropertyChanged(nameof(HasNoFiles));
        OnPropertyChanged(nameof(NoFilesText));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(CanPrimary));
        OnPropertyChanged(nameof(CanMerge));
    }
}
