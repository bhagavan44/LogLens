using LogLens.Core.Remote;
using LogLens.Core.Settings;
using LogLens.Infrastructure.Remote;

namespace LogLens.Desktop.Services;

/// <summary>What the remote-host dialog needs besides the host list (FR-O7): connecting, host keys and the hosts in <c>~/.ssh/config</c>.</summary>
public sealed class RemoteHosts(SftpConnections connections, IHostKeyTrust trust, ISshPrompt prompt, SettingsService settings, string homeFolder)
{
    /// <summary>Where key files usually are.</summary>
    public string SshFolder { get; } = Path.Combine(homeFolder, ".ssh");

    /// <summary>The hosts in the user's <c>~/.ssh/config</c>; none when there is no such file.</summary>
    public IReadOnlyList<RemoteHost> FromConfig() => SshConfig.ReadHosts(SshConfig.DefaultPath(homeFolder), homeFolder, Environment.UserName);

    /// <summary>The saved hosts, then those in <c>~/.ssh/config</c>.</summary>
    public IEnumerable<RemoteHost> Known() => settings.Current.RemoteHosts.Concat(FromConfig());

    /// <summary>Connects to <paramref name="host"/> to browse its folders; the questions are asked in dialogs.</summary>
    public Task<IRemoteFolders> OpenAsync(RemoteHost host, CancellationToken cancellationToken) => connections.OpenFoldersAsync(host, prompt, cancellationToken);

    public void ForgetKey(RemoteHost host) => trust.Forget(host.Address, host.Port);

    /// <summary>Closes the connections; the passwords held for reconnecting go with them.</summary>
    public void Close() => connections.Dispose();
}
