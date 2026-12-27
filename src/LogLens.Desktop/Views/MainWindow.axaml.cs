using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using LogLens.Core.Settings;
using LogLens.Core.State;
using LogLens.Desktop.Services;
using LogLens.Infrastructure.Instances;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>
/// The main window: the menu, the notice bar, and either the empty state or the log in front. State lives in <see cref="MainViewModel"/>;
/// what the XAML can't bind to it is kept in step here.
/// </summary>
public sealed partial class MainWindow : Window
{
    private static readonly FilePickerFileType LogFiles = new("Log files") { Patterns = ["*.log", "*.txt", "*.clef", "*.json"] };
    private static readonly FilePickerFileType AllFiles = new("All files") { Patterns = ["*"] };

    private readonly SettingsService _settings;
    private readonly Dictionary<LogViewModel, LogView> _views = []; // one per tab, so each keeps its scroll position and selection

    public MainWindow(MainViewModel viewModel, SettingsService settings)
    {
        ViewModel = viewModel;
        _settings = settings;
        DataContext = viewModel;
        InitializeComponent();
        ApplyInitialSize();

        Shortcuts.Assign(OpenItem, Shortcuts.Open);
        Shortcuts.Assign(CloseItem, Shortcuts.CloseTab);
        Shortcuts.Assign(NextTabItem, Shortcuts.NextTab);
        Shortcuts.Assign(PreviousTabItem, Shortcuts.PreviousTab);
        BindLogShortcuts();
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);

        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        viewModel.Tabs.CollectionChanged += OnTabsChanged;
        settings.Changed += OnSettingsChanged;
        Closed += (_, _) =>
        {
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            viewModel.Tabs.CollectionChanged -= OnTabsChanged;
            settings.Changed -= OnSettingsChanged;
            LogHost.Content = null; // the view lets go of its log
        };

        ApplyWindowSettings(settings.Current);
        SyncTabs();
        SyncRecentFiles();
    }

    public MainViewModel ViewModel { get; }

    /// <summary>Opens files given on the command line or dropped on the window, each in a tab of its own, or as one merged view (<c>--merge</c>).</summary>
    public void Open(IReadOnlyList<string> paths, bool merge = false) => _ = merge ? ViewModel.OpenMergedAsync(paths) : ViewModel.OpenAsync(paths);

    /// <summary>Another start of LogLens handed its command line over (single instance): open its files here and come to the front.</summary>
    public void HandleLaunch(LaunchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        BringToFront();
        var commandLine = request.Resolve();
        if (commandLine.Files.Count > 0)
        {
            Open(commandLine.Files, commandLine.Merge);
        }
    }

    private void BringToFront()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
    }

    // ---------------------------------------------------------------- settings

    private void OnSettingsChanged(object? sender, EventArgs e) => ApplyWindowSettings(_settings.Current);

    private void ApplyWindowSettings(AppSettings settings)
    {
        ThemeService.Apply(settings.Theme);
        ViewModel.TailByDefault = settings.TailByDefault;
        foreach (var view in _views.Values)
        {
            view.ApplySettings(settings);
        }
    }

    // ---------------------------------------------------------------- view-model → view

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.CurrentLog):
                SyncTabs();
                break;
            case nameof(MainViewModel.RecentFiles):
                SyncRecentFiles();
                break;
        }
    }

    private void OnTabsChanged(object? sender, EventArgs e) => SyncTabs();

    private LogView? CurrentView => LogHost.Content as LogView;

    /// <summary>Keeps one view per open log, shows the one in front, and enables the menu items that need logs.</summary>
    private void SyncTabs()
    {
        // The log in front is still shown for a moment after its tab went.
        foreach (var closed in _views.Keys.Except(ViewModel.Tabs).Where(log => log != ViewModel.CurrentLog).ToList())
        {
            _views.Remove(closed);
        }

        LogView? view = null;
        if (ViewModel.CurrentLog is { } log && !_views.TryGetValue(log, out view))
        {
            view = _views[log] = new LogView(log, _settings);
        }

        LogHost.Content = view;
        CloseItem.IsEnabled = ViewModel.HasLog;
        CloseOthersItem.IsEnabled = NextTabItem.IsEnabled = PreviousTabItem.IsEnabled = ViewModel.Tabs.Count > 1;
    }

    /// <summary>Shows the recent files in the menu and in the empty state (FR-O1, UX-2).</summary>
    private void SyncRecentFiles()
    {
        var files = ViewModel.RecentFiles;
        EmptyState.SetRecentFiles(files);

        RecentMenu.Items.Clear();
        for (var i = 0; i < files.Count; i++)
        {
            var path = files[i];
            // The name is a text block: in a plain header an underscore would mark an access key.
            var item = new MenuItem { Header = new TextBlock { Text = $"{i + 1}  {Path.GetFileName(path)}" } };
            ToolTip.SetTip(item, path);
            item.Click += (_, _) => Open([path]);
            RecentMenu.Items.Add(item);
        }

        if (files.Count > 0)
        {
            RecentMenu.Items.Add(new Separator());
            var clear = new MenuItem { Header = "Clear recent files" };
            clear.Click += (_, _) => ViewModel.ClearRecentFiles();
            RecentMenu.Items.Add(clear);
        }
        else
        {
            RecentMenu.Items.Add(new MenuItem { Header = "No recent files", IsEnabled = false });
        }
    }

    /// <summary>The Close button of the notice had the focus and is gone: the focus goes to what is shown below it.</summary>
    private void OnNoticeClosed(object? sender, EventArgs e)
    {
        if (ViewModel.ShowEmptyState)
        {
            EmptyState.FocusOpen();
        }
        else
        {
            CurrentView?.FocusList();
        }
    }

    // ---------------------------------------------------------------- commands

    private async void OnOpen(object? sender, RoutedEventArgs e) => await PickAndOpenAsync();

    private async void OnEmptyStateOpen(object? sender, EventArgs e) => await PickAndOpenAsync();

    private void OnRecentFileRequested(object? sender, string path) => Open([path]);

    private void OnClose(object? sender, RoutedEventArgs e) => ViewModel.Close();

    private void OnCloseOthers(object? sender, RoutedEventArgs e)
    {
        if (ViewModel.CurrentLog is { } log)
        {
            ViewModel.CloseOthers(log);
        }
    }

    private void OnNextTab(object? sender, RoutedEventArgs e) => ViewModel.SelectNextTab(forward: true);

    private void OnPreviousTab(object? sender, RoutedEventArgs e) => ViewModel.SelectNextTab(forward: false);

    private void OnExit(object? sender, RoutedEventArgs e) => Close();

    /// <summary>The shortcuts of the log in front (UX-1) whose commands have no menu item yet.</summary>
    private void BindLogShortcuts()
    {
        Bind(Shortcuts.FocusQuery, view => view.FocusQuery());
        Bind(Shortcuts.Find, view => view.FocusFind());
        Bind(Shortcuts.FindNext, view => view.FindNext(forward: true));
        Bind(Shortcuts.FindPrevious, view => view.FindNext(forward: false));
        Bind(Shortcuts.Tail, view => view.ToggleTail());
        Bind(Shortcuts.PauseTail, view => view.TogglePause());
        Bind(Shortcuts.Refresh, view => view.Refresh());
        Bind(Shortcuts.DetailPane, view => view.ToggleDetailPane());
        Bind(Shortcuts.NextProblem, view => view.GoToProblem(forward: true));
        Bind(Shortcuts.PreviousProblem, view => view.GoToProblem(forward: false));

        void Bind(KeyGesture gesture, Action<LogView> command) => Shortcuts.Bind(this, gesture, () => command(CurrentView!), () => CurrentView is not null);
    }

    /// <summary>File ▸ Open: one or more files, each in a tab of its own (FR-O2).</summary>
    private async Task PickAndOpenAsync()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open log files",
            AllowMultiple = true,
            FileTypeFilter = [LogFiles, AllFiles],
        });
        await OpenItemsAsync(files);
    }

    // ---------------------------------------------------------------- drag and drop (FR-O1)

    private static void OnDragOver(object? sender, DragEventArgs e)
        => e.DragEffects = e.DataTransfer.TryGetFiles()?.Any(item => item is IStorageFile) == true ? DragDropEffects.Copy : DragDropEffects.None;

    private async void OnDrop(object? sender, DragEventArgs e)
        => await OpenItemsAsync([.. e.DataTransfer.TryGetFiles()?.OfType<IStorageFile>() ?? []]);

    /// <summary>Opens files that were picked or dropped. A desktop can offer some that have no path (a phone, a cloud drive): those are named.</summary>
    private async Task OpenItemsAsync(IReadOnlyList<IStorageFile> files)
    {
        await ViewModel.OpenAsync([.. files.Select(file => file.TryGetLocalPath()).OfType<string>()]);
        if (files.FirstOrDefault(file => file.TryGetLocalPath() is null) is { } unreachable)
        {
            ViewModel.Notice = new Notice(NoticeSeverity.Error, $"Could not open {unreachable.Name}", "It has no path on this computer. Copy it to a folder and open the copy.");
        }
    }
}
