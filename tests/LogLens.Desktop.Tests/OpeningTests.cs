using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using LogLens.Core.Formats;
using LogLens.Core.Settings;
using LogLens.Core.State;
using LogLens.Core.Streaming;
using LogLens.Desktop.Services;
using LogLens.Desktop.Views;
using LogLens.Infrastructure;
using LogLens.Infrastructure.Instances;
using LogLens.ViewModels;

using Avalonia.VisualTree;

namespace LogLens.Desktop.Tests;

/// <summary>Opening logs from a folder, by dropping them and as one view (FR-O1 … FR-O4, FR-O6).</summary>
public sealed class OpeningTests : LogViewTest
{
    private static readonly Point Middle = new(300, 300);

    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public async Task A_dropped_folder_offers_its_log_files_and_opens_the_chosen_ones(ThemePreference theme)
    {
        var window = ShowMainWindow(theme);
        var folder = LogFolder();

        await Drop(window, folder);
        await WaitFor(() => Files(window).ItemCount == 4);
        Assert.Equal("0 of 4 chosen", Part<TextBlock>(window, "CountText").Text);
        Assert.False(Part<Button>(window, "PART_Primary").IsEnabled);

        Click(window, Files(window).ContainerFromIndex(0)!);
        Assert.True(Part<Button>(window, "PART_Primary").IsEnabled);
        Assert.False(Part<Button>(window, "PART_Secondary").IsEnabled);
        Click(window, Files(window).ContainerFromIndex(3)!);
        Render(window, $"openfolder-{theme}");
        Assert.Equal("2 of 4 chosen", Part<TextBlock>(window, "CountText").Text);

        Click(window, Part<Button>(window, "PART_Primary"));
        await WaitFor(() => ViewModel.Tabs.Count == 2);
        Assert.Equal(["app 1.log", "Übersicht.log"], ViewModel.Tabs.Select(t => t.Document.FileName));
    }

    [AvaloniaFact]
    public async Task The_files_of_a_folder_merge_into_one_view_and_the_pattern_is_remembered()
    {
        var window = ShowMainWindow();
        var folder = LogFolder();
        Directory.CreateDirectory(Path.Combine(folder, "old"));
        File.Copy(Path.Combine(folder, "app 1.log"), Path.Combine(folder, "old", "app 0.log"));

        await Drop(window, folder);
        await WaitFor(() => Files(window).ItemCount == 4);
        var pattern = Part<TextBox>(window, "PatternBox");
        Assert.True(pattern.IsFocused);
        pattern.SelectAll();
        window.KeyTextInput("app*");
        await WaitFor(() => Files(window).ItemCount == 2);
        Click(window, Part<CheckBox>(window, "SubfoldersBox"));
        await WaitFor(() => Files(window).ItemCount == 3);

        Click(window, Part<Button>(window, "SelectAllButton"));
        Click(window, Part<Button>(window, "PART_Secondary"));
        await WaitFor(() => ViewModel.CurrentLog is { IsMerged: true, IsLoading: false });
        Assert.Equal(["app 1.log", "app 2.log", "app 0.log"], ViewModel.CurrentLog!.Document.MergedFiles!.Select(Path.GetFileName));

        await Drop(window, folder);
        Assert.Equal("app*", Part<TextBox>(window, "PatternBox").Text);
        Press(window, Key.Escape);
        Assert.Single(ViewModel.Tabs);
    }

    [AvaloniaFact]
    public async Task The_open_folder_dialog_shrinks_with_the_window()
    {
        var window = ShowMainWindow();
        await Drop(window, LogFolder());
        await WaitFor(() => Files(window).ItemCount == 4);
        Assert.Equal(280, Files(window).Height);

        (window.Width, window.Height) = (window.MinWidth, window.MinHeight);
        Render(window, "openfolder-minimum");

        Assert.Equal(120, Files(window).Height);
        foreach (var name in new[] { "PART_Primary", "PART_Secondary", "PART_Close" })
        {
            var button = Part<Button>(window, name);
            var corner = button.TranslatePoint(new Point(button.Bounds.Width, button.Bounds.Height), window)!.Value;
            Assert.InRange(corner.X, 0, window.MinWidth);
            Assert.InRange(corner.Y, 0, window.MinHeight);
        }
    }

    [AvaloniaFact]
    public async Task The_rows_of_the_folder_list_are_chosen_with_the_space_bar()
    {
        var window = ShowMainWindow();
        await Drop(window, LogFolder());
        await WaitFor(() => Files(window).ItemCount == 4);
        Dispatcher.UIThread.RunJobs();

        Files(window).ContainerFromIndex(0)!.Focus(NavigationMethod.Tab);
        Press(window, Key.Space);
        Press(window, Key.End);
        Press(window, Key.Up);
        Press(window, Key.Down);
        Press(window, Key.Space);
        Assert.Equal("2 of 4 chosen", Part<TextBlock>(window, "CountText").Text);

        Press(window, Key.Enter); // the first button, not the row
        await WaitFor(() => ViewModel.Tabs.Count == 2);
        Assert.Equal(["app 1.log", "Übersicht.log"], ViewModel.Tabs.Select(t => t.Document.FileName));
    }

    [AvaloniaFact]
    public async Task Files_and_a_folder_dropped_together_open_the_files_and_offer_the_folder()
    {
        var window = ShowMainWindow();
        var folder = LogFolder();
        var data = new DataTransfer();
        data.Add(DataTransferItem.CreateFile((await window.StorageProvider.TryGetFileFromPathAsync(Path.Combine(folder, "app 1.log")))!));
        data.Add(DataTransferItem.CreateFile((await window.StorageProvider.TryGetFolderFromPathAsync(folder))!));

        window.DragDrop(Middle, RawDragEventType.DragEnter, data, DragDropEffects.Copy);
        window.DragDrop(Middle, RawDragEventType.Drop, data, DragDropEffects.Copy);

        await WaitFor(() => window.FindDescendantOfType<CheckList>() is { ItemCount: 4 });
        Assert.Equal("app 1.log", Assert.Single(ViewModel.Tabs).Document.FileName);
    }

    [AvaloniaFact]
    public async Task A_large_folder_with_everything_ticked_is_listed_again_quickly()
    {
        var window = ShowMainWindow();
        var folder = Directory.CreateDirectory(Path.Combine(Folder, "many")).FullName;
        for (var i = 0; i < 5000; i++)
        {
            File.WriteAllText(Path.Combine(folder, $"app{i:0000}.log"), string.Empty);
        }

        await Drop(window, folder);
        await WaitFor(() => Files(window).ItemCount == 5000);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Click(window, Part<Button>(window, "SelectAllButton"));
        Click(window, Part<Button>(window, "SelectNoneButton"));
        Assert.Equal("0 of 5,000 chosen", Part<TextBlock>(window, "CountText").Text);
        Click(window, Part<Button>(window, "SelectAllButton"));
        Part<TextBox>(window, "PatternBox").Text = "app1*";
        await WaitFor(() => Files(window).ItemCount == 1000);
        Assert.Equal("0 of 1,000 chosen", Part<TextBlock>(window, "CountText").Text);
        TestContext.Current.TestOutputHelper?.WriteLine($"{clock.ElapsedMilliseconds} ms");
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"{clock.ElapsedMilliseconds} ms");
    }

    [AvaloniaFact]
    public async Task Dropped_files_open_in_tabs_and_text_is_refused()
    {
        var window = ShowMainWindow();
        var folder = LogFolder();
        var files = new DataTransfer();
        foreach (var name in new[] { "app 1.log", "Übersicht.log" })
        {
            files.Add(DataTransferItem.CreateFile((await window.StorageProvider.TryGetFileFromPathAsync(Path.Combine(folder, name)))!));
        }

        var text = new DataTransfer();
        text.Add(DataTransferItem.CreateText("not a file"));

        Assert.Equal(DragDropEffects.None, DragOver(window, text));
        window.DragDrop(Middle, RawDragEventType.Drop, text, DragDropEffects.Copy);
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(ViewModel.Tabs);

        Assert.Equal(DragDropEffects.Copy, DragOver(window, files));
        window.DragDrop(Middle, RawDragEventType.Drop, files, DragDropEffects.Copy);
        await WaitFor(() => ViewModel.Tabs.Count == 2);
        Assert.Equal("Übersicht.log — LogLens", window.Title);

        Press(window, Key.G, RawInputModifiers.Control);
        Assert.Equal(DragDropEffects.None, DragOver(window, files)); // not behind a dialog
    }

    [AvaloniaFact]
    public async Task A_second_start_with_merge_opens_one_view()
    {
        var window = ShowMainWindow();
        WriteLog("a.log");
        WriteLog("b.log");

        window.HandleLaunch(new LaunchRequest(Folder, ["--merge", "a.log", "b.log"]));
        await WaitFor(() => ViewModel.CurrentLog is { IsMerged: true });

        Assert.Single(ViewModel.Tabs);
    }

    [AvaloniaFact]
    public async Task The_menu_opens_and_merges_the_picked_files()
    {
        var window = ShowMainWindow();
        var a = (await window.StorageProvider.TryGetFileFromPathAsync(WriteLog("a.log")))!;
        var b = (await window.StorageProvider.TryGetFileFromPathAsync(WriteLog("b.log")))!;
        var shown = new List<TaskCompletionSource<IReadOnlyList<IStorageFile>>>();
        window.FilePicker = _ =>
        {
            shown.Add(new());
            return shown[^1].Task;
        };

        Press(window, Key.O, RawInputModifiers.Control);
        Press(window, Key.O, RawInputModifiers.Control); // the first is still open
        Assert.Single(shown).SetResult([a, b]);
        await WaitFor(() => ViewModel.Tabs.Count == 2);

        var merge = window.FindControl<MenuItem>("MergeItem")!;
        merge.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        shown[1].SetResult([a]);
        await WaitFor(() => ViewModel.Notice is { Title: "Choose two or more files" });

        merge.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        shown[2].SetResult([a, b]);
        await WaitFor(() => ViewModel.CurrentLog is { IsMerged: true });
        Assert.Equal(3, ViewModel.Tabs.Count);
    }

    [AvaloniaFact]
    public async Task Without_a_file_dialog_a_notice_says_what_to_do()
    {
        var window = ShowMainWindow();
        window.FilePicker = _ => throw new PlatformNotSupportedException("No portal");
        window.FolderPicker = _ => throw new PlatformNotSupportedException("No portal");

        Press(window, Key.O, RawInputModifiers.Control | RawInputModifiers.Shift);
        await WaitFor(() => ViewModel.Notice is not null);
        Render(window, "notice-no-picker");
        Assert.Equal("The file dialog can't be shown", ViewModel.Notice!.Title);

        ViewModel.Notice = null;
        Press(window, Key.O, RawInputModifiers.Control);
        await WaitFor(() => ViewModel.Notice is not null);
        Assert.Empty(ViewModel.Tabs);
    }

    [AvaloniaFact]
    public void The_progress_box_cancels_the_open()
    {
        var viewModel = new MainViewModel(new SlowStreams(), Service<RecentFilesService>(), Service<SessionService>(), Service<BookmarkService>());
        var window = new MainWindow(viewModel, Settings, Service<RemoteHosts>(), Service<AppPaths>(), Serilog.Core.Logger.None);
        window.Show();
        window.Open(["/logs/slow.log"]);
        Render(window, "loading");
        Assert.True(Part<Panel>(window, "LoadingOverlay").IsVisible);

        Click(window, Part<Button>(window, "CancelLoadButton"));

        Assert.False(Part<Panel>(window, "LoadingOverlay").IsVisible);
        Assert.Empty(viewModel.Tabs);
        Assert.True(Part<Button>(window, "OpenButton").IsFocused);
        window.Close();
    }

    private string LogFolder()
    {
        var folder = Directory.CreateDirectory(Path.Combine(Folder, "my logs")).FullName;
        foreach (var name in new[] { "app 1.log", "app 2.log", "Übersicht.log", "web.txt", "notes.md" })
        {
            File.Copy(WriteLog("source"), Path.Combine(folder, name));
        }

        return folder;
    }

    private static CheckList Files(MainWindow window) => Part<CheckList>(window, "FileList");

    private static async Task Drop(MainWindow window, string folder)
    {
        var data = new DataTransfer();
        data.Add(DataTransferItem.CreateFile((await window.StorageProvider.TryGetFolderFromPathAsync(folder))!));
        Assert.Equal(DragDropEffects.Copy, DragOver(window, data));
        window.DragDrop(Middle, RawDragEventType.Drop, data, DragDropEffects.Copy);
        Dispatcher.UIThread.RunJobs();
    }

    private static DragDropEffects DragOver(MainWindow window, DataTransfer data)
    {
        var seen = DragDropEffects.Link;
        void OnOver(object? sender, DragEventArgs e) => seen = e.DragEffects;
        window.AddHandler(DragDrop.DragOverEvent, OnOver);
        window.DragDrop(Middle, RawDragEventType.DragEnter, data, DragDropEffects.Copy);
        window.DragDrop(Middle, RawDragEventType.DragOver, data, DragDropEffects.Copy);
        window.RemoveHandler(DragDrop.DragOverEvent, OnOver);
        return seen;
    }

    /// <summary>Files from which nothing ever arrives.</summary>
    private sealed class SlowStreams : ILogStreamFactory, ILogStream
    {
        public ILogFormat Format => LogFormats.SerilogText;

        public bool Follow { get; set; }

        public bool FollowRolled { get; set; }

        public ILogStream Open(string path, ILogFormat? format = null, LogEncoding? encoding = null) => this;

        public ILogStream OpenMerged(IReadOnlyList<string> paths, ILogFormat? format = null, LogEncoding? encoding = null) => this;

        public void Refresh()
        {
        }

        public async IAsyncEnumerable<StreamBatch> ReadAsync([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            yield break;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
