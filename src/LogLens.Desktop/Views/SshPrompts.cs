using LogLens.Infrastructure.Remote;

namespace LogLens.Desktop.Views;

/// <summary>
/// The SSH questions (password, passphrase, unknown host key) as dialogs over whatever the window shows: the remote-host dialog, or the log in
/// front when a remote file is opened from the recent files, the restored session or the command line (FR-O7).
/// </summary>
/// <param name="dialogs">Where they are shown.</param>
public sealed class SshPrompts(Func<DialogHost> dialogs) : ISshPrompt
{
    public Task<string?> AskPasswordAsync(SshTarget target, string? problem, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        return AskAsync(
            new SshPromptDialog(
                $"Sign in to {target.DisplayName}",
                $"Enter the password of {target.UserName} on {target.Host}. It is kept in memory only, so a dropped connection can be re-established until LogLens closes.",
                "Connect",
                secretName: "Password") { Error = problem },
            cancellationToken);
    }

    public Task<string?> AskPassphraseAsync(SshTarget target, string keyFile, string? problem, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        var chosen = keyFile == target.KeyFile; // the host's own key: without it there is no signing in
        return AskAsync(
            new SshPromptDialog(
                "Key passphrase",
                $"The key {keyFile} is protected by a passphrase. Enter it to sign in to {target.Host}{(chosen ? "." : ", or skip this key.")}",
                "Unlock",
                secretName: "Key passphrase") { Error = problem, CloseText = chosen ? "Cancel" : "Skip this key" },
            cancellationToken);
    }

    public async Task<bool> ConfirmHostKeyAsync(SshTarget target, HostKeyInfo key, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(key);
        return await AskAsync(
            new SshPromptDialog(
                "Unknown host",
                $"{target.Host} hasn't been used before: its host key isn't in your known_hosts file and wasn't accepted in LogLens. " +
                $"Check that the fingerprint below matches the server's (on the server: ssh-keygen -lf {key.ServerFile}) before trusting it.",
                "Trust and connect",
                fingerprint: $"{key.KeyType}\n{key.Fingerprint}"),
            cancellationToken) is not null;
    }

    /// <summary>The answer (empty for a question without a text), or null when it was cancelled.</summary>
    private async Task<string?> AskAsync(SshPromptDialog dialog, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return null;
        }

        var shown = dialogs().ShowAsync(dialog);
        await using var registration = cancellationToken.Register(dialog.Dismiss, useSynchronizationContext: true);
        return await shown == DialogResult.Primary && !cancellationToken.IsCancellationRequested ? dialog.Answer : null;
    }
}
