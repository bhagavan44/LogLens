using LogLens.Core.Formats;
using LogLens.Core.Settings;
using LogLens.Core.State;
using LogLens.Core.Streaming;
using LogLens.Desktop.Views;
using LogLens.Infrastructure;
using LogLens.Infrastructure.Loading;
using LogLens.Infrastructure.State;
using LogLens.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace LogLens.Desktop.Services;

/// <summary>The composition root: everything the app is made of, for one profile.</summary>
internal static class AppServices
{
    public static ServiceProvider Create(AppPaths paths, Serilog.ILogger log)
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
        services.AddSingleton<ILogStreamFactory>(sp => new FileLogStreamFactory(formats: sp.GetRequiredService<Func<FormatCatalog>>()));
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
        return services.BuildServiceProvider();
    }
}
