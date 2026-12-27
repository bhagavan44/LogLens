using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Selection;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LogLens.Core.Layout;
using LogLens.Core.Remote;
using LogLens.Desktop.Services;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>
/// File ▸ Open from remote host (FR-O7): the saved hosts (and those in <c>~/.ssh/config</c>), adding and editing them, connecting, and browsing
/// the host's folders to choose files. Everything but the focus is in <see cref="RemoteDialogViewModel"/>.
/// </summary>
public sealed partial class RemoteDialog : AppDialog
{
    private readonly Func<Task<string?>> _pickKeyFile;
    private bool _refilling;

    /// <param name="viewModel">The dialog's state.</param>
    /// <param name="pickKeyFile">Asks for a private key file; null when the user changed their mind.</param>
    public RemoteDialog(RemoteDialogViewModel viewModel, Func<Task<string?>> pickKeyFile)
    {
        DataContext = ViewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _pickKeyFile = pickKeyFile ?? throw new ArgumentNullException(nameof(pickKeyFile));
        InitializeComponent();
        TextElement.SetFontFeatures(Body, AppFonts.Verbatim); // hosts, paths and file names as written

        // Enter is the first button, except in the folders, which it opens. The lists would take it to select the row.
        HostList.AddHandler(KeyDownEvent, OnListKeyDown, RoutingStrategies.Tunnel);
        FileList.AddHandler(KeyDownEvent, OnListKeyDown, RoutingStrategies.Tunnel);
        FolderList.AddHandler(KeyDownEvent, OnFolderListKeyDown, RoutingStrategies.Tunnel);
        AddHandler(KeyDownEvent, OnDialogKeyDown);
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
        ShowHosts();
    }

    public RemoteDialogViewModel ViewModel { get; }

    protected internal override Control? InitialFocus => HostList.ContainerFromIndex(HostList.SelectedIndex) ?? (Control)AddHostButton;

    protected override void FitHeight(double available) => Body.Height = DialogSizing.Fit(430, available, 200);

    protected override Task<bool> OnAcceptAsync(DialogResult result) => ViewModel.AcceptAsync();

    protected internal override void OnClosed()
    {
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        ViewModel.Dispose();
        PathBar.Browser = null;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(RemoteDialogViewModel.Stage):
                Dispatcher.UIThread.Post(FocusStage); // what is visible follows after this
                break;
            case nameof(RemoteDialogViewModel.Hosts) or nameof(RemoteDialogViewModel.SelectedHost):
                ShowHosts();
                break;
            case nameof(RemoteDialogViewModel.Browser):
                PathBar.Browser = ViewModel.Browser;
                break;
            case nameof(RemoteDialogViewModel.Folders):
                ShowFolders();
                break;
            case nameof(RemoteDialogViewModel.Files):
                ShowFiles();
                break;
        }
    }

    /// <summary>What had the focus is hidden now: gives it to what the new stage is used with first.</summary>
    private void FocusStage()
    {
        UpdateLayout(); // the stage has only just become visible
        Control? first = ViewModel.Stage switch
        {
            RemoteStage.Hosts => InitialFocus,
            RemoteStage.Edit => NameBox,
            RemoteStage.Connecting => StopConnectingButton,
            _ => FileFilterBox,
        };
        first?.Focus(NavigationMethod.Tab);
        if (ViewModel.IsEdit)
        {
            FormScroller.Offset = default;
        }
    }

    // ---------------------------------------------------------------- hosts

    /// <summary>The list and the selected row. Not bound: a list drops its selection when it gets other rows, and would tell the view-model.</summary>
    private void ShowHosts()
    {
        _refilling = true;
        try
        {
            HostList.ItemsSource = ViewModel.Hosts;
            HostList.SelectedItem = ViewModel.SelectedHost;
        }
        finally
        {
            _refilling = false;
        }
    }

    private void OnHostSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_refilling)
        {
            ViewModel.SelectedHost = HostList.SelectedItem as RemoteHostItem;
        }
    }

    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            HandleKey(e);
        }
    }

    private void OnHostFilterKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down && HostList.ItemCount > 0)
        {
            e.Handled = true;
            var index = Math.Max(0, HostList.SelectedIndex);
            HostList.ScrollIntoView(index);
            HostList.ContainerFromIndex(index)?.Focus(NavigationMethod.Directional);
        }
        else
        {
            ClearWithEscape(HostFilterBox, e);
        }
    }

    // Esc clears a filter first; the next one closes the dialog.
    private static void ClearWithEscape(TextBox filter, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !string.IsNullOrEmpty(filter.Text))
        {
            e.Handled = true;
            filter.Clear();
        }
    }

    private async void OnHostDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (RowOf(e) is not null)
        {
            await ViewModel.ConnectAsync();
        }
    }

    // Not on the empty space below the rows.
    private static ListBoxItem? RowOf(RoutedEventArgs e) => (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true);

    private void OnAddHostClick(object? sender, RoutedEventArgs e) => ViewModel.AddHost();

    private void OnEditHostClick(object? sender, RoutedEventArgs e) => ViewModel.EditHost();

    private void OnDuplicateHostClick(object? sender, RoutedEventArgs e) => ViewModel.DuplicateHost();

    private void OnRemoveHostClick(object? sender, RoutedEventArgs e)
    {
        ViewModel.RemoveHost();
        if (!RemoveHostButton.IsEnabled)
        {
            InitialFocus?.Focus(NavigationMethod.Tab);
        }
    }

    private void OnBackClick(object? sender, RoutedEventArgs e) => ViewModel.BackToHosts();

    // ---------------------------------------------------------------- the form for a host

    private async void OnBrowseKeyClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel.Form is not { } form)
        {
            return;
        }

        try
        {
            if (await _pickKeyFile() is { } path)
            {
                form.KeyFile = path;
            }
        }
        catch (IOException ex)
        {
            Error = ex.Message;
        }
    }

    private void OnForgetKeyClick(object? sender, RoutedEventArgs e) => ViewModel.Form?.ForgetKey();

    // ---------------------------------------------------------------- folders and files

    private void OnDialogKeyDown(object? sender, KeyEventArgs e)
    {
        if (ViewModel.IsBrowse && Shortcuts.Current.FocusQuery.Matches(e))
        {
            e.Handled = true;
            PathBar.BeginTyping();
        }
    }

    private void ShowFolders()
    {
        var focused = FolderList.IsKeyboardFocusWithin;
        FolderList.ItemsSource = ViewModel.Folders;
        if (!focused)
        {
            return;
        }

        // Went into a folder with the keyboard: on with its first sub-folder.
        if (ViewModel.Folders.Count > 0)
        {
            FolderList.SelectedIndex = 0;
            UpdateLayout();
            FolderList.ContainerFromIndex(0)?.Focus(NavigationMethod.Directional);
        }
        else
        {
            PathBar.FocusCurrent();
        }
    }

    /// <summary>Fills the list, with the files that are still chosen ticked.</summary>
    private void ShowFiles()
    {
        var focused = FileList.IsKeyboardFocusWithin;
        var files = ViewModel.Files;
        var chosen = ViewModel.ChosenFiles;
        _refilling = true;
        try
        {
            FileList.Selection = new SelectionModel<object?> { SingleSelect = false }; // giving up thousands of ticks one by one takes many seconds
            FileList.ItemsSource = files;
            if (chosen.Count > 0)
            {
                var ticked = chosen.ToHashSet();
                using (FileList.Selection.BatchUpdate())
                {
                    // Run by run: row by row takes many seconds when all of a large folder is ticked.
                    for (int from = 0, to; from < files.Count; from = to + 1)
                    {
                        for (to = from; to < files.Count && ticked.Contains(files[to]); to++)
                        {
                        }

                        if (to > from)
                        {
                            FileList.Selection.SelectRange(from, to - 1);
                        }
                    }
                }
            }
        }
        finally
        {
            _refilling = false;
        }

        if (focused)
        {
            PathBar.FocusCurrent();
        }
    }

    private void OnFileSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_refilling)
        {
            ViewModel.Choose(FileList.Selection.SelectedItems.OfType<FolderFile>());
        }
    }

    private void OnFolderListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && RowOf(e) is { DataContext: RemoteEntry folder })
        {
            e.Handled = true;
            _ = ViewModel.OpenFolderAsync(folder.Path);
        }
    }

    private void OnFolderDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (RowOf(e) is { DataContext: RemoteEntry folder })
        {
            e.Handled = true;
            _ = ViewModel.OpenFolderAsync(folder.Path);
        }
    }

    private void OnUpClick(object? sender, RoutedEventArgs e)
    {
        _ = ViewModel.UpAsync();
        if (!UpButton.IsEnabled)
        {
            PathBar.FocusCurrent(); // the top: the button is off and would lose the focus
        }
    }

    private void OnRefreshClick(object? sender, RoutedEventArgs e) => _ = ViewModel.RefreshAsync();

    private void OnFileFilterKeyDown(object? sender, KeyEventArgs e) => ClearWithEscape(FileFilterBox, e);

    private void OnSelectAllClick(object? sender, RoutedEventArgs e) => FileList.SelectAll();

    private void OnSelectNoneClick(object? sender, RoutedEventArgs e) => FileList.UnselectAll();
}
