using Avalonia.Interactivity;
using Avalonia.Platform;
using LogLens.Core.Settings;
using LogLens.Infrastructure.Shell;

namespace LogLens.Desktop.Views;

/// <summary>The Settings dialog (FR-P1 … FR-P7) and the Help menu: the keyboard shortcut list (UX-1, F1) and About.</summary>
public sealed partial class MainWindow
{
    /// <summary>How the system registers apps for file types (FR-P5); null where LogLens can't do it.</summary>
    internal IFileAssociations? FileAssociations { get; set; } = OpenWithRegistration.ForThisSystem(
        () => AssetLoader.Open(new Uri("avares://LogLens/Assets/AppIcon.png")));

    /// <summary>Shows a folder in the file manager of the system.</summary>
    internal Func<string, Task> FolderOpener { get; set; } = Infrastructure.Shell.FolderOpener.OpenAsync;

    private async void OnSettings(object? sender, RoutedEventArgs e) => await ShowSettingsAsync(SettingsSection.Appearance);

    private async void OnCustomFormats(object? sender, RoutedEventArgs e) => await ShowSettingsAsync(SettingsSection.Formats);

    private async Task ShowSettingsAsync(SettingsSection section)
    {
        var openWith = FileAssociations is { } associations && OpenWithRegistration.ThisApp() is { } app ? new OpenWithRegistration(associations, app) : null;
        if (await Dialogs.ShowAsync(new SettingsDialog(_settings, _paths, openWith, section)) == DialogResult.Primary)
        {
            _log.Information("Settings saved");
        }
    }

    private async void OnShortcuts(object? sender, RoutedEventArgs e) => await Dialogs.ShowAsync(new ShortcutsDialog());

    private async void OnAbout(object? sender, RoutedEventArgs e) => await Dialogs.ShowAsync(new AppDialog
    {
        Title = $"{AppInfo.Name} {AppInfo.Version}",
        Content = "An offline, read-only log viewer.\n\nLogLens never changes the files it opens and sends no telemetry. It makes no network calls except the read-only SSH/SFTP connections you start to hosts you chose; logs are never sent anywhere.\n\nLicensed under the GNU GPL v3.0. The Inter font is licensed under the SIL Open Font License 1.1.",
        CloseText = "Close",
    });
}
