using LogLens.Core.Formats;
using LogLens.Core.Remote;
using LogLens.Core.Settings;
using LogLens.Core.State;
using LogLens.Core.Streaming;
using LogLens.Desktop.Views;
using LogLens.Infrastructure;
using LogLens.Infrastructure.Loading;
using LogLens.Infrastructure.Remote;
using LogLens.Infrastructure.State;
using LogLens.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace LogLens.Desktop.Services;

/// <summary>The composition root: everything the app is made of, for one profile.</summary>
internal static class AppServices
{
    /// <param name="paths">Where the profile is.</param>
    /// <param name="log">The diagnostics log.</param>
    /// <param name="homeFolder">The folder whose <c>.ssh</c> has the user's SSH config, keys and known hosts; null for the user's own.</param>
    public static ServiceProvider Create(AppPaths paths, Serilog.ILogger log, string? homeFolder = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(paths);
        services.AddSingleton(log);
        services.AddSingleton<IStateStore>(sp => new JsonStateStore(sp.GetRequiredService<AppPaths>()));
        services.AddSingleton<ISettingsStore>(sp => new JsonSettingsStore(sp.GetRequiredService<AppPaths>()));
        services.AddSingleton(sp => new SettingsService(sp.GetRequiredService<ISettingsStore>()));
        services.AddSingleton(sp => new RecentFilesService(sp.GetRequiredService<IStateStore>()));
        services.AddSingleton(sp => new SessionService(sp.GetRequiredService<IStateStore>()));
        services.AddSingleton(sp => new BookmarkService(sp.GetRequiredService<IStateStore>(), ex =>
        {
            log.Warning(ex, "Could not save the bookmarks");
            sp.GetRequiredService<MainViewModel>().ReportBookmarksNotSaved(ex);
        }));
        services.AddSingleton<Func<FormatCatalog>>(sp =>
        {
            var settings = sp.GetRequiredService<SettingsService>();
            return () => settings.Formats; // custom templates take effect for the next file opened
        });

        // Remote hosts (FR-O7): host keys from ~/.ssh/known_hosts (read only) plus the ones accepted in LogLens; one SSH connection per login.
        var home = homeFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var sshFolder = Path.Combine(home, ".ssh");
        services.AddSingleton<IHostKeyTrust>(sp => new HostKeyTrust(
            sp.GetRequiredService<IStateStore>(),
            Path.Combine(sshFolder, "known_hosts"),
            onSaveError: ex => log.Warning(ex, "Could not save a trusted host key")));
        services.AddSingleton(sp => new SftpConnections(sp.GetRequiredService<IHostKeyTrust>(), sshFolder, log));
        services.AddSingleton<ISshPrompt>(sp => new SshPrompts(() => sp.GetRequiredService<MainWindow>().Dialogs)); // asked only once the window is up
        services.AddSingleton(sp => new RemoteHosts(
            sp.GetRequiredService<SftpConnections>(),
            sp.GetRequiredService<IHostKeyTrust>(),
            sp.GetRequiredService<ISshPrompt>(),
            sp.GetRequiredService<SettingsService>(),
            home));
        services.AddSingleton<IRemoteConnector>(sp => new RemoteConnector(
            sp.GetRequiredService<SftpConnections>(),
            sp.GetRequiredService<RemoteHosts>().Known,
            sp.GetRequiredService<ISshPrompt>(),
            log));

        services.AddSingleton<ILogStreamFactory>(sp => new FileLogStreamFactory(
            formats: sp.GetRequiredService<Func<FormatCatalog>>(),
            remoteFileSystem: sp.GetRequiredService<SftpConnections>().FileSystemFor));
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
        return services.BuildServiceProvider();
    }
}
