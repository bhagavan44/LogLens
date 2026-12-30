using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using LogLens.Core.Formats;
using LogLens.Core.Models;
using LogLens.Desktop.Services;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>The menu bar: its shortcuts, which items are on and ticked, the menus filled in code, and what the items do.</summary>
public sealed partial class MainWindow
{
    private MenuItem[] LogItems => 
    [
        ExportItem, CloseItem, FindItem, FindNextItem, FindPreviousItem, FindAllItem, FilterItem, ClearFiltersItem, BookmarksPanelItem, StatisticsItem, TimeColumnMenu,
        FormatMenu, EncodingMenu, GoToItem, NextProblemItem, PreviousProblemItem, ToggleBookmarkItem, NextBookmarkItem, PreviousBookmarkItem,
    ];

    /// <summary>The menu bar of macOS; null elsewhere.</summary>
    internal NativeMenuBar? NativeMenus { get; private set; }

    /// <summary>
    /// The shortcuts of the menu (UX-1). An item shows its own, and the keys do nothing while the item is off. On macOS the menu itself moves
    /// into the menu bar of the system, which then also listens for most of the keys.
    /// </summary>
    internal void SetUpMenu(Shortcuts keys)
    {
        var native = keys.Desktop == DesktopKind.MacOS;
        KeyBindings.Clear();
        Assign(OpenItem, keys.Open);
        Assign(OpenFolderItem, keys.OpenFolder);
        Assign(OpenRemoteItem, keys.OpenRemote);
        Assign(ExportItem, keys.Export);
        Assign(CloseItem, keys.CloseTab);
        Assign(FindItem, keys.Find);
        Assign(FindNextItem, keys.FindNext);
        Assign(FindPreviousItem, keys.FindPrevious);
        Assign(FindAllItem, keys.FindAll);
        Assign(FilterItem, keys.FocusQuery);
        Assign(TailItem, keys.Tail);
        Assign(PauseItem, keys.PauseTail);
        Assign(RefreshItem, keys.Refresh);
        Assign(DetailPaneItem, keys.DetailPane);
        Assign(GoToItem, keys.GoTo);
        Assign(NextProblemItem, keys.NextProblem);
        Assign(PreviousProblemItem, keys.PreviousProblem);
        Assign(ToggleBookmarkItem, keys.ToggleBookmark);
        Assign(NextBookmarkItem, keys.NextBookmark);
        Assign(PreviousBookmarkItem, keys.PreviousBookmark);
        Assign(NextTabItem, keys.NextTab);
        Assign(PreviousTabItem, keys.PreviousTab);
        Assign(SettingsItem, keys.Settings);
        Assign(ShortcutsItem, keys.Help);

        if (!native)
        {
            return;
        }

        MainMenu.IsVisible = false;
        NativeMenus = new NativeMenuBar(MainMenu, [AboutItem, SettingsItem], [ExitItem], NoDialog); // the system adds Quit
        NativeMenus.Window.Items.Insert(NativeMenus.Window.Items.Count - 1, WindowMenu()); // before Help
        NativeMenu.SetMenu(this, NativeMenus.Window);
        Dialogs.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty)
            {
                NativeMenus.Refresh();
            }
        };

        bool NoDialog() => Dialogs.Current is null;

        void Assign(MenuItem item, KeyGesture gesture)
        {
            if (native && NativeMenuBar.Handles(gesture))
            {
                item.InputGesture = gesture;
            }
            else
            {
                Shortcuts.Assign(this, item, gesture, NoDialog);
            }
        }
    }

    /// <summary>The Window menu every macOS app has.</summary>
    private NativeMenuItem WindowMenu()
    {
        var minimize = new NativeMenuItem("Minimize") { Gesture = new KeyGesture(Key.M, KeyModifiers.Meta) };
        minimize.Click += (_, _) => WindowState = WindowState.Minimized;
        var zoom = new NativeMenuItem("Zoom");
        zoom.Click += (_, _) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        return new NativeMenuItem("Window") { Menu = [minimize, zoom] };
    }

    /// <summary>
    /// Alt with a letter is for the menus and buttons that show it. When none has that letter, the text box with the focus must not get it as
    /// text, which X11 would do. On macOS Option is how some characters are typed, and AltGr is another key.
    /// </summary>
    private static void OnAltKey(object? sender, KeyEventArgs e)
    {
        if (Shortcuts.Current.Desktop != DesktopKind.MacOS && e is { KeyModifiers: KeyModifiers.Alt or (KeyModifiers.Alt | KeyModifiers.Shift), Key: >= Key.A and <= Key.Z or >= Key.D0 and <= Key.D9 })
        {
            e.Handled = true;
        }
    }

    // ---------------------------------------------------------------- the log in front

    private void ObserveLog(LogViewModel? log)
    {
        if (ReferenceEquals(log, _observedLog))
        {
            return;
        }

        if (_observedLog is not null)
        {
            _observedLog.PropertyChanged -= OnLogPropertyChanged;
        }

        _observedLog = log;
        if (log is not null)
        {
            log.PropertyChanged += OnLogPropertyChanged;
        }

        SyncFormatMenu();
        SyncEncodingMenu();
    }

    private void OnLogPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(LogViewModel.IsFollowing) or nameof(LogViewModel.IsPaused) or nameof(LogViewModel.FollowRolled)
                or nameof(LogViewModel.CanFollow) or nameof(LogViewModel.CanRefresh):
                SyncLiveItems();
                break;
            case nameof(LogViewModel.HasBookmarks) or nameof(LogViewModel.BookmarksPanelVisible) or nameof(LogViewModel.StatisticsVisible):
                SyncViewItems();
                break;
            case nameof(LogViewModel.Format):
                SyncFormatMenu();
                break;
            case nameof(LogViewModel.EncodingName):
                SyncEncodingMenu();
                break;
        }
    }

    private void SyncTabItems()
    {
        foreach (var item in LogItems)
        {
            item.IsEnabled = ViewModel.HasLog;
        }

        CloseOthersItem.IsEnabled = NextTabItem.IsEnabled = PreviousTabItem.IsEnabled = ViewModel.Tabs.Count > 1;
        SyncLiveItems();
        SyncViewItems();
    }

    private void SyncLiveItems()
    {
        var log = ViewModel.CurrentLog;
        TailItem.IsEnabled = log is { CanFollow: true };
        TailItem.IsChecked = log is { IsFollowing: true };
        PauseItem.IsEnabled = log is { IsFollowing: true };
        PauseItem.IsChecked = log is { IsPaused: true };
        FollowRolledItem.IsEnabled = log is { CanFollow: true };
        FollowRolledItem.IsChecked = log is { FollowRolled: true };
        RefreshItem.IsEnabled = log is { CanRefresh: true };
    }

    /// <summary>Ticks the items that show an option: the settings, the time column mode, and what the detail pane of the log in front shows.</summary>
    private void SyncViewItems()
    {
        var settings = _settings.Current;
        var log = ViewModel.CurrentLog;
        BookmarksPanelItem.IsChecked = log is { BookmarksPanelVisible: true };
        StatisticsItem.IsChecked = log is { StatisticsVisible: true };
        ClearBookmarksItem.IsEnabled = log is { HasBookmarks: true };
        TimelineItem.IsChecked = settings.ShowTimeline;
        DetailPaneItem.IsChecked = !settings.DetailPaneHidden;
        NewestFirstItem.IsChecked = settings.NewestFirst;
        WrapItem.IsChecked = settings.WrapMessages;
        TimeTimestampItem.IsChecked = _timeMode == TimeColumnMode.Timestamp;
        TimeSincePreviousItem.IsChecked = _timeMode == TimeColumnMode.SincePrevious;
        TimeSinceSelectedItem.IsChecked = _timeMode == TimeColumnMode.SinceSelected;
    }

    // A click has already turned the tick of the item; what it shows is set again from the state, which is what counts.

    private void OnTailClick(object? sender, RoutedEventArgs e)
    {
        CurrentView?.ToggleTail();
        SyncLiveItems();
    }

    private void OnPauseClick(object? sender, RoutedEventArgs e)
    {
        CurrentView?.TogglePause();
        SyncLiveItems();
    }

    private void OnFollowRolledClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel.CurrentLog is { } log)
        {
            log.FollowRolled = !log.FollowRolled;
        }

        SyncLiveItems();
    }

    private void OnDetailPaneClick(object? sender, RoutedEventArgs e) => _settings.Update(s => s with { DetailPaneHidden = !s.DetailPaneHidden });

    private void OnTimelineClick(object? sender, RoutedEventArgs e) => _settings.Update(s => s with { ShowTimeline = !s.ShowTimeline });

    private void OnStatisticsClick(object? sender, RoutedEventArgs e)
    {
        CurrentView?.ToggleStatistics();
        SyncViewItems();
    }

    private void OnBookmarksPanelClick(object? sender, RoutedEventArgs e)
    {
        CurrentView?.ToggleBookmarksPanel();
        SyncViewItems();
    }

    private void OnNewestFirstClick(object? sender, RoutedEventArgs e) => _settings.Update(s => s with { NewestFirst = !s.NewestFirst });

    private void OnWrapClick(object? sender, RoutedEventArgs e) => _settings.Update(s => s with { WrapMessages = !s.WrapMessages });

    private void OnTimeModeClick(object? sender, RoutedEventArgs e)
    {
        _timeMode = ReferenceEquals(sender, TimeSincePreviousItem) ? TimeColumnMode.SincePrevious
            : ReferenceEquals(sender, TimeSinceSelectedItem) ? TimeColumnMode.SinceSelected
            : TimeColumnMode.Timestamp;
        foreach (var view in _views.Values)
        {
            view.TimeMode = _timeMode;
        }

        SyncViewItems();
    }

    // ---------------------------------------------------------------- format (FR-F1)

    /// <summary>
    /// View ▸ Format: "Detect automatically" (naming what was detected) and every format of the catalog, the one the log in front is read with
    /// ticked; choosing one reads the log again with it. Rebuilt whenever it could change: another tab, a format detected, custom formats edited.
    /// </summary>
    private void SyncFormatMenu()
    {
        FormatMenu.Items.Clear();
        if (ViewModel.CurrentLog is not { } log)
        {
            return;
        }

        Add(log.ChosenFormat is null ? $"Detect automatically ({log.Format.DisplayName})" : "Detect automatically", null);
        FormatMenu.Items.Add(new Separator());
        foreach (var format in ViewModel.AvailableFormats)
        {
            Add(format.DisplayName, format);
        }

        FormatMenu.Items.Add(new Separator());
        var edit = new MenuItem { Header = "Custom formats…" };
        ToolTip.SetTip(edit, "Add the output template, layout, pattern or regular expression of your app's text logs (Settings ▸ Formats)");
        edit.Click += OnCustomFormats;
        FormatMenu.Items.Add(edit);

        void Add(string text, ILogFormat? format)
        {
            // The name is a text block: in a plain header an underscore would mark an access key.
            var item = new MenuItem { Header = new TextBlock { Text = text }, ToggleType = MenuItemToggleType.Radio, GroupName = "Format", IsChecked = log.ChosenFormat?.Id == format?.Id };
            item.Click += (_, _) => ReopenWithFormat(log, format);
            FormatMenu.Items.Add(item);
        }
    }

    private async void ReopenWithFormat(LogViewModel log, ILogFormat? format)
    {
        try
        {
            await ViewModel.ReopenWithFormatAsync(log, format);
        }
        finally
        {
            SyncFormatMenu(); // also when it failed and the log is still read as before
        }
    }

    // ---------------------------------------------------------------- encoding (FR-F6)

    /// <summary>
    /// View ▸ Encoding, like View ▸ Format: "Detect automatically" (naming what was detected) and the encodings, the chosen one ticked; choosing
    /// one reads the log again with it.
    /// </summary>
    private void SyncEncodingMenu()
    {
        EncodingMenu.Items.Clear();
        if (ViewModel.CurrentLog is not { } log)
        {
            return;
        }

        Add(log is { ChosenEncoding: null, EncodingName.Length: > 0 } ? $"Detect automatically ({log.EncodingName})" : "Detect automatically", null);
        EncodingMenu.Items.Add(new Separator());
        foreach (var encoding in LogEncodings.All)
        {
            Add(encoding.IsSystemCodePage ? $"{encoding.DisplayName} (this computer's code page)" : encoding.DisplayName, encoding);
        }

        void Add(string text, LogEncoding? encoding)
        {
            // The name is a text block: in a plain header an underscore, as in shift_jis, would mark an access key.
            var item = new MenuItem { Header = new TextBlock { Text = text }, ToggleType = MenuItemToggleType.Radio, GroupName = "Encoding", IsChecked = log.ChosenEncoding?.Id == encoding?.Id };
            item.Click += (_, _) => ReopenWithEncoding(log, encoding);
            EncodingMenu.Items.Add(item);
        }
    }

    private async void ReopenWithEncoding(LogViewModel log, LogEncoding? encoding)
    {
        try
        {
            await ViewModel.ReopenWithEncodingAsync(log, encoding);
        }
        finally
        {
            SyncEncodingMenu(); // also when it failed and the log is still read as before
        }
    }

    // ---------------------------------------------------------------- recent files (FR-O1, UX-2)

    /// <summary>Shows the recent files in the menu and in the empty state.</summary>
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

    // ---------------------------------------------------------------- commands

    private async void OnOpen(object? sender, RoutedEventArgs e) => await PickAndOpenAsync();

    private async void OnOpenFolder(object? sender, RoutedEventArgs e) => await PickFolderAndOpenAsync();

    private async void OnOpenRemote(object? sender, RoutedEventArgs e) => await OpenRemoteAsync();

    private async void OnMergeFiles(object? sender, RoutedEventArgs e) => await PickAndMergeAsync();

    private async void OnExport(object? sender, RoutedEventArgs e) => await (CurrentView?.ExportAsync() ?? Task.CompletedTask);

    private void OnClose(object? sender, RoutedEventArgs e) => ViewModel.Close();

    private void OnCloseOthers(object? sender, RoutedEventArgs e)
    {
        if (ViewModel.CurrentLog is { } log)
        {
            ViewModel.CloseOthers(log);
        }
    }

    private void OnExit(object? sender, RoutedEventArgs e) => Close();

    private void OnFind(object? sender, RoutedEventArgs e) => CurrentView?.FocusFind();

    private void OnFindNext(object? sender, RoutedEventArgs e) => CurrentView?.FindNext(forward: true);

    private void OnFindPrevious(object? sender, RoutedEventArgs e) => CurrentView?.FindNext(forward: false);

    private async void OnFindAll(object? sender, RoutedEventArgs e) => await (CurrentView?.FindAllAsync() ?? Task.CompletedTask);

    private void OnFocusFilter(object? sender, RoutedEventArgs e) => CurrentView?.FocusQuery();

    private void OnClearFilters(object? sender, RoutedEventArgs e) => CurrentView?.ClearFilters();

    private void OnRefreshClick(object? sender, RoutedEventArgs e) => CurrentView?.Refresh();

    private async void OnGoTo(object? sender, RoutedEventArgs e) => await (CurrentView?.GoToAsync() ?? Task.CompletedTask);

    private void OnNextProblem(object? sender, RoutedEventArgs e) => CurrentView?.GoToProblem(forward: true);

    private void OnPreviousProblem(object? sender, RoutedEventArgs e) => CurrentView?.GoToProblem(forward: false);

    private void OnToggleBookmark(object? sender, RoutedEventArgs e) => CurrentView?.ToggleBookmark();

    private void OnNextBookmark(object? sender, RoutedEventArgs e) => CurrentView?.GoToBookmark(forward: true);

    private void OnPreviousBookmark(object? sender, RoutedEventArgs e) => CurrentView?.GoToBookmark(forward: false);

    private void OnClearBookmarks(object? sender, RoutedEventArgs e) => CurrentView?.ClearBookmarks();

    private void OnNextTab(object? sender, RoutedEventArgs e) => ViewModel.SelectNextTab(forward: true);

    private void OnPreviousTab(object? sender, RoutedEventArgs e) => ViewModel.SelectNextTab(forward: false);
}
