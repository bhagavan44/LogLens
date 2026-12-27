using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using LogLens.Core.Layout;
using LogLens.Core.Settings;
using LogLens.Desktop.Services;
using LogLens.Infrastructure;
using LogLens.Infrastructure.Shell;
using LogLens.Infrastructure.State;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>
/// Settings (FR-P1 … FR-P7, FR-S6, FR-F2), edited in <see cref="SettingsViewModel"/> and saved together. Only <i>Open with</i>, which has buttons
/// of its own, changes something at once.
/// </summary>
public sealed partial class SettingsDialog : AppDialog
{
    private readonly SettingsService _settings;
    private readonly AppPaths _paths;
    private readonly OpenWithRegistration? _openWith;
    private readonly SettingsViewModel _viewModel;

    /// <param name="settings">The settings, which Save changes.</param>
    /// <param name="paths">Where settings and diagnostics live (shown and opened from the dialog).</param>
    /// <param name="openWith"><i>Open with</i>; null where the system has nothing LogLens can register with, and the section is left out.</param>
    /// <param name="section">The section to start with.</param>
    public SettingsDialog(SettingsService settings, AppPaths paths, OpenWithRegistration? openWith, SettingsSection section = SettingsSection.Appearance)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        _openWith = openWith;
        DataContext = _viewModel = new SettingsViewModel(settings.Current, openWith is not null) { Section = section };
        InitializeComponent();
        TextElement.SetFontFeatures(Body, AppFonts.Verbatim); // formats, rules and paths as written

        FontBox.ItemsSource = AppFonts.Installed();
        FoldersText.Text = $"Settings: {_paths.SettingsFile}\nDiagnostics: {_paths.LogDirectory}";
        foreach (var type in LogFileTypes.Known)
        {
            FileTypes.Children.Add(new CheckBox { Content = type, MinWidth = 0 });
        }

        // Enter saves. The list would take it to select the section that already is.
        SectionList.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                HandleKey(e);
            }
        }, RoutingStrategies.Tunnel);

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        SyncFontHint();
        if (_openWith is not null)
        {
            if (OperatingSystem.IsLinux())
            {
                OpenWithHelp.Text = "Adds LogLens to the Open with menu of your file manager for these file types, and to the list of applications. A default program that is set for a type stays as it is; for a type without one, such as .log on most systems, the desktop may choose LogLens. No administrator rights are needed. After moving or updating LogLens, register again.";
            }

            _ = UseOpenWithAsync(o => o.Read());
        }
    }

    protected internal override Control? InitialFocus => SectionList.ContainerFromIndex(SectionList.SelectedIndex);

    protected override void FitHeight(double available) => Body.Height = DialogSizing.Fit(540, available, 200);

    protected override Task<bool> OnAcceptAsync(DialogResult result)
    {
        if (_viewModel.Check() is { } problem)
        {
            Show(problem);
            return Task.FromResult(false);
        }

        _settings.Update(_viewModel.ApplyTo); // every tab and the window follow through SettingsService.Changed
        return Task.FromResult(true);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(SettingsViewModel.Section):
                Scroller.Offset = default;
                break;
            case nameof(SettingsViewModel.FontFamily):
                SyncFontHint();
                break;
        }
    }

    /// <summary>Puts the focus on the field to fix; its section is open already.</summary>
    private void Show(SettingsProblem problem)
    {
        UpdateLayout(); // the section has only just become visible
        var field = problem.Field switch
        {
            SettingsField.TimestampFormat => TimestampFormatBox,
            SettingsField.FormatName => InRow(FormatRows, problem.Row, "FormatName"),
            SettingsField.FormatTemplate => InRow(FormatRows, problem.Row, "FormatTemplate"),
            _ => InRow(RuleRows, problem.Row, "RuleQuery"),
        };
        field?.Focus(NavigationMethod.Tab);
        ((field?.Parent as Panel)?.Parent as Control ?? field)?.BringIntoView(); // with the message below it
    }

    private static Control? InRow(ItemsControl rows, int index, string name)
        => rows.ContainerFromIndex(index)?.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c.Name == name);

    // ---------------------------------------------------------------- appearance

    private void SyncFontHint()
    {
        var missing = !AppFonts.IsAvailable(_viewModel.FontFamily);
        FontHint.IsVisible = missing;
        FontHint.Text = missing ? $"There is no font called '{_viewModel.FontFamily!.Trim()}' on this computer. Inter is used until it is installed." : null;
    }

    // ---------------------------------------------------------------- custom formats and hide rules

    private void OnAddFormatClick(object? sender, RoutedEventArgs e)
    {
        _viewModel.AddFormat();
        FocusInRow(FormatRows, _viewModel.Formats.Count - 1, "FormatName", AddFormatButton);
    }

    private void OnRemoveFormatClick(object? sender, RoutedEventArgs e)
    {
        var row = (CustomFormatRow)((Control)sender!).DataContext!;
        var index = _viewModel.Formats.IndexOf(row);
        row.RemoveCommand.Execute(null);
        FocusInRow(FormatRows, Math.Min(index, _viewModel.Formats.Count - 1), "FormatDelete", AddFormatButton);
    }

    private void OnAddRuleClick(object? sender, RoutedEventArgs e)
    {
        _viewModel.AddRule();
        FocusInRow(RuleRows, _viewModel.HideRules.Count - 1, "RuleQuery", AddRuleButton);
    }

    private void OnRemoveRuleClick(object? sender, RoutedEventArgs e)
    {
        var row = (HideRuleRow)((Control)sender!).DataContext!;
        var index = _viewModel.HideRules.IndexOf(row);
        row.RemoveCommand.Execute(null);
        FocusInRow(RuleRows, Math.Min(index, _viewModel.HideRules.Count - 1), "RuleDelete", AddRuleButton);
    }

    /// <summary>Gives the focus to a control of a row that was just added, or of the row next to one that was deleted.</summary>
    private void FocusInRow(ItemsControl rows, int index, string name, Control otherwise)
    {
        UpdateLayout(); // a new row has no controls yet
        (InRow(rows, index, name) ?? otherwise).Focus(NavigationMethod.Tab);
    }

    // ---------------------------------------------------------------- Open with (FR-P5)

    private IReadOnlyList<string> ChosenTypes => [.. FileTypes.Children.OfType<CheckBox>().Where(c => c.IsChecked == true).Select(c => (string)c.Content!)];

    private async void OnRegisterClick(object? sender, RoutedEventArgs e)
    {
        var chosen = ChosenTypes;
        await UseOpenWithAsync(o => o.Register(chosen));
    }

    private async void OnUnregisterClick(object? sender, RoutedEventArgs e)
    {
        var chosen = ChosenTypes;
        await UseOpenWithAsync(o => o.Unregister(chosen));
    }

    /// <summary>Reads or changes the registration off the UI thread and shows how it is then.</summary>
    private async Task UseOpenWithAsync(Func<OpenWithRegistration, OpenWithState> use)
    {
        var pressed = new[] { RegisterButton, UnregisterButton }.FirstOrDefault(b => b.IsFocused);
        RegisterButton.IsEnabled = UnregisterButton.IsEnabled = false;
        var state = await Task.Run(() => use(_openWith!));
        foreach (var check in FileTypes.Children.OfType<CheckBox>())
        {
            check.IsChecked = state.Chosen.Contains((string)check.Content!);
        }

        RegisterButton.IsEnabled = true;
        UnregisterButton.IsEnabled = state.CanRemove;
        OpenWithText.Text = state.Text;
        if (pressed is not null && TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is null)
        {
            (pressed.IsEnabled ? pressed : RegisterButton).Focus(); // it went when the button was switched off
        }
    }

    // ---------------------------------------------------------------- settings file (FR-P4) and folders

    private MainWindow? Window => TopLevel.GetTopLevel(this) as MainWindow;

    private async void OnExportClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (Window is not { } window || await window.PickSavePathAsync("Export settings", "LogLens-settings.json") is not { } path)
            {
                return;
            }

            var contents = JsonSettingsStore.Export(_viewModel.ApplyTo(_settings.Current));
            await OutputFile.WriteAsync(path, window.ViewModel.OpenFiles, async stream =>
            {
                await stream.WriteAsync(contents);
                return contents.Length;
            });
            FileStatus.Text = $"Saved to {path}.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            FileStatus.Text = "Couldn't save: " + ex.Message;
        }
    }

    private async void OnImportClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (Window is not { } window || await window.PickSettingsFileAsync() is not { } path)
            {
                return;
            }

            var current = _settings.Current;
            _viewModel.Import(await Task.Run(() => JsonSettingsStore.Import(path, current)));
            FileStatus.Text = $"Loaded {Path.GetFileName(path)}. Press Save to use these settings.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            FileStatus.Text = "Couldn't import: " + ex.Message;
        }
    }

    private async void OnOpenSettingsFolderClick(object? sender, RoutedEventArgs e) => await OpenFolderAsync(_paths.RoamingRoot);

    private async void OnOpenDiagnosticsFolderClick(object? sender, RoutedEventArgs e) => await OpenFolderAsync(_paths.LogDirectory);

    private async Task OpenFolderAsync(string folder)
    {
        FileStatus.Text = null;
        try
        {
            await (Window?.FolderOpener(folder) ?? Task.CompletedTask);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            FileStatus.Text = $"Couldn't open {folder}: {ex.Message}";
        }
    }
}
