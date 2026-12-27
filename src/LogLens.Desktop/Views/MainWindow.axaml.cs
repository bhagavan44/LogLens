using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using LogLens.Core.Models;
using LogLens.Core.Settings;
using LogLens.Core.State;
using LogLens.Desktop.Services;
using LogLens.Infrastructure;
using LogLens.Infrastructure.Instances;
using LogLens.Infrastructure.Loading;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>
/// The main window: the menu, the tab strip (FR-O2), the notice bar, and either the empty state or the log in front. State lives in
/// <see cref="MainViewModel"/>; what the XAML can't bind to it is kept in step here.
/// </summary>
public sealed partial class MainWindow : Window
{
    private readonly SettingsService _settings;
    private readonly Serilog.ILogger _log;
    private readonly RemoteHosts _remoteHosts;
    private readonly AppPaths _paths;
    private readonly Dictionary<LogViewModel, LogView> _views = []; // one per tab, so each keeps its scroll position and selection
    private LogViewModel? _observedLog;
    private string _folderPatterns = FolderScanner.DefaultPatterns;

    // What the Time column shows (View ▸ Time column, FR-G5). Not saved: every start shows timestamps again.
    private TimeColumnMode _timeMode = TimeColumnMode.Timestamp;

    public MainWindow(MainViewModel viewModel, SettingsService settings, RemoteHosts remoteHosts, AppPaths paths, Serilog.ILogger log)
    {
        ViewModel = viewModel;
        _settings = settings;
        _remoteHosts = remoteHosts;
        _paths = paths;
        _log = log;
        DataContext = viewModel;
        InitializeComponent();
        ApplyInitialSize();
        SetUpMenu(Shortcuts.Current);
        AddHandler(KeyDownEvent, OnAltKey);
        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);
        Dialogs.FocusLost += (_, _) => FocusContent();
        Dialogs.DialogFailed += (_, ex) => _log.Error(ex, "A dialog failed unexpectedly");
        Shell.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsKeyboardFocusWithinProperty && !Shell.IsKeyboardFocusWithin)
            {
                Dispatcher.UIThread.Post(RestoreLostFocus);
            }
        };

        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        viewModel.Tabs.CollectionChanged += OnTabsChanged;
        settings.Changed += OnSettingsChanged;
        Closed += (_, _) =>
        {
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            viewModel.Tabs.CollectionChanged -= OnTabsChanged;
            settings.Changed -= OnSettingsChanged;
            ObserveLog(null);
            Tabs.Detach();
            viewModel.RemembersSession = false; // closing the questions below ends the restore of a session: what it has so far is not the session
            viewModel.CancelLoad();
            Dialogs.CloseAll();
            CloseHints();
            LogHost.Content = null; // the view lets go of its log
        };

        ApplyWindowSettings(settings.Current);
        Tabs.Attach(viewModel);
        SyncLogs();
        SyncRecentFiles();
    }

    public MainViewModel ViewModel { get; }

    private LogView? CurrentView => LogHost.Content as LogView;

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

    /// <summary>Something went wrong that nothing handled: said in the dialog the user is in, or in the notice bar.</summary>
    public void ReportUnexpectedError(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (Dialogs.Current is { } dialog)
        {
            dialog.Error = $"Something went wrong: {exception.Message}";
        }
        else
        {
            ViewModel.ReportUnexpectedError(exception);
        }
    }

    private void BringToFront()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        if (!X11Focus.TryActivate(this))
        {
            Activate();
        }
    }

    // ---------------------------------------------------------------- settings

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        ApplyWindowSettings(_settings.Current);
        SyncViewItems();
        SyncFormatMenu(); // custom formats
    }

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
                Tabs.SyncSelected();
                SyncLogs();
                break;
            case nameof(MainViewModel.RecentFiles):
                SyncRecentFiles();
                break;
        }
    }

    private void OnTabsChanged(object? sender, EventArgs e) => SyncLogs();

    /// <summary>Keeps one view per open log, shows the one in front, and brings the menus in line with it.</summary>
    private void SyncLogs()
    {
        // The log in front is still shown for a moment after its tab went.
        foreach (var closed in _views.Keys.Except(ViewModel.Tabs).Where(log => log != ViewModel.CurrentLog).ToList())
        {
            _views.Remove(closed);
        }

        LogView? view = null;
        if (ViewModel.CurrentLog is { } log && !_views.TryGetValue(log, out view))
        {
            view = _views[log] = new LogView(log, _settings) { TimeMode = _timeMode };
        }

        if (!ReferenceEquals(LogHost.Content, view))
        {
            if (view is not null)
            {
                view.FocusOnLoad = !Tabs.HasKeyboardFocus; // the arrow keys go on through the tabs
            }

            LogHost.Content = view;
        }

        ObserveLog(ViewModel.CurrentLog);
        SyncTabItems();
        SyncHints();
    }

    // ---------------------------------------------------------------- keyboard focus

    /// <summary>Gives the focus to what the window shows: the log in front, or the Open button.</summary>
    private void FocusContent()
    {
        if (ViewModel.IsConnecting)
        {
            CancelConnectButton.Focus();
        }
        else if (ViewModel.IsLoading)
        {
            CancelLoadButton.Focus();
        }
        else if (CurrentView is { } view)
        {
            view.FocusList();
        }
        else
        {
            EmptyState.FocusOpen();
        }
    }

    // What had the focus was closed or hidden: a notice, a tab, the progress box. Without a focus the keyboard is dead.
    private void RestoreLostFocus()
    {
        if (IsActive && Dialogs.Current is null && FocusManager?.GetFocusedElement() is null)
        {
            FocusContent();
        }
    }
}
