using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using LogLens.Core.Remote;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>Remote hosts (FR-O7): File ▸ Open from remote host.</summary>
public sealed partial class MainWindow
{
    private string _remotePatterns = FilePatterns.Default;

    /// <summary>Connects to a host to browse its folders, asking the user what it needs.</summary>
    internal Func<RemoteHost, CancellationToken, Task<IRemoteFolders>> RemoteOpener { get => field ?? _remoteHosts.OpenAsync; set; }

    private async void OnEmptyStateOpenRemote(object? sender, EventArgs e) => await OpenRemoteAsync();

    /// <summary>Choose a host, browse its folders, then open the chosen files in tabs or merge them.</summary>
    private async Task OpenRemoteAsync()
    {
        var hosts = new RemoteHostsViewModel(
            _settings.Current.RemoteHosts,
            _remoteHosts.FromConfig(),
            saved => _settings.Update(s => s with { RemoteHosts = saved }));
        var dialog = new RemoteDialog(new RemoteDialogViewModel(hosts, RemoteOpener, _remoteHosts.ForgetKey, _remotePatterns), PickKeyFileAsync);
        var result = await Dialogs.ShowAsync(dialog);
        _remotePatterns = dialog.ViewModel.Patterns;
        switch (result)
        {
            case DialogResult.Primary:
                await ViewModel.OpenAsync(dialog.ViewModel.ChosenPaths);
                break;
            case DialogResult.Secondary:
                await ViewModel.OpenMergedAsync(dialog.ViewModel.ChosenPaths);
                break;
        }
    }

    /// <summary>Asks for a private key file, starting in the user's <c>.ssh</c> folder; null when the user changed their mind.</summary>
    /// <exception cref="IOException">No file can be chosen; the message says why.</exception>
    private Task<string?> PickKeyFileAsync()
        => PickOneAsync(async () => (await FilePicker(new FilePickerOpenOptions
        {
            Title = "Private key file",
            FileTypeFilter = [AllFiles],
            SuggestedStartLocation = Directory.Exists(_remoteHosts.SshFolder) ? await StorageProvider.TryGetFolderFromPathAsync(_remoteHosts.SshFolder) : null,
        })).FirstOrDefault());
}
