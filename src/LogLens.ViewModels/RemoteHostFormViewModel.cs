using CommunityToolkit.Mvvm.ComponentModel;
using LogLens.Core.Remote;

namespace LogLens.ViewModels;

/// <summary>The fields of a host being added or edited in <em>Open from remote host</em> (FR-O7). It has none for a password: those are never saved.</summary>
public sealed partial class RemoteHostFormViewModel : ObservableObject
{
    private readonly Action<RemoteHost> _forgetKey;

    /// <param name="edit">What the form starts with.</param>
    /// <param name="canChooseKind">Whether the host can be made a Windows share or an SSH host here.</param>
    /// <param name="forgetKey">Forgets the host key accepted for a host.</param>
    public RemoteHostFormViewModel(RemoteHostEdit edit, bool canChooseKind, Action<RemoteHost> forgetKey)
    {
        ArgumentNullException.ThrowIfNull(edit);
        _forgetKey = forgetKey ?? throw new ArgumentNullException(nameof(forgetKey));
        Title = edit.Title;
        Replaces = edit.Replaces;
        CanChooseKind = canChooseKind;
        IsExisting = edit.Host is not null;
        var host = edit.Host ?? new RemoteHost();
        IsShare = host.Kind == RemoteHostKind.WindowsShare;
        Name = host.Name;
        Address = host.Address;
        Port = host.Port;
        UserName = host.UserName;
        KeyFile = host.KeyFile;
        StartFolder = host.StartFolder;
    }

    public string Title { get; }

    /// <summary>The saved host that saving replaces; null to add one.</summary>
    public RemoteHost? Replaces { get; }

    public bool CanChooseKind { get; }

    /// <summary>False for a new host, which has no key to forget yet.</summary>
    public bool IsExisting { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSsh), nameof(CanForgetKey), nameof(AddressLabel), nameof(AddressHint))]
    public partial bool IsShare { get; set; }

    public bool IsSsh
    {
        get => !IsShare;
        set => IsShare = !value;
    }

    [ObservableProperty]
    public partial string? Name { get; set; }

    [ObservableProperty]
    public partial string? Address { get; set; }

    /// <summary>The SSH port; null (the field was cleared) is the usual one.</summary>
    [ObservableProperty]
    public partial decimal? Port { get; set; }

    [ObservableProperty]
    public partial string? UserName { get; set; }

    [ObservableProperty]
    public partial string? KeyFile { get; set; }

    [ObservableProperty]
    public partial string? StartFolder { get; set; }

    public string AddressLabel => IsShare ? "Share folder" : "Host name or IP address";

    public string AddressHint => IsShare ? @"\\server\share\logs" : "web01.example.com";

    public string ShareHint => CanChooseKind
        ? "Windows signs in to the share. If it needs other credentials, open the share once in File Explorer first."
        : RemoteHostItem.UnavailableText;

    /// <summary>Why the host can't be saved; null while there is nothing to say.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; set; }

    public bool HasError => Error is not null;

    public bool CanForgetKey => IsExisting && IsSsh;

    /// <summary>What <see cref="ForgetKey"/> did; null before.</summary>
    [ObservableProperty]
    public partial string? ForgetKeyResult { get; private set; }

    /// <summary>The host as the fields describe it, not checked yet.</summary>
    public RemoteHost ToHost() => new RemoteHost
    {
        Kind = IsShare ? RemoteHostKind.WindowsShare : RemoteHostKind.Ssh,
        Name = Name ?? string.Empty,
        Address = Address ?? string.Empty,
        Port = Port is { } port ? (int)Math.Clamp(port, 0, 65536) : RemoteHost.DefaultSshPort, // one outside the range is refused, not changed
        UserName = IsShare ? string.Empty : UserName ?? string.Empty,
        KeyFile = IsShare ? string.Empty : KeyFile ?? string.Empty,
        StartFolder = IsShare ? string.Empty : StartFolder ?? string.Empty,
    }.Normalised();

    /// <summary>Forgets the host key accepted in LogLens, so it is checked again on the next connect.</summary>
    public void ForgetKey()
    {
        _forgetKey(ToHost());
        ForgetKeyResult = "Forgotten: the key will be checked again on the next connect.";
    }
}
