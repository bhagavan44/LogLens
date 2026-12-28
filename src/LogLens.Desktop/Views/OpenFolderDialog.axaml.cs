using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.Selection;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using LogLens.Core.Layout;
using LogLens.Desktop.Services;
using LogLens.Infrastructure.Loading;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>Open folder (FR-O3): lists the log files of a folder, filtered by a pattern, to open in tabs or merge into one view.</summary>
public sealed partial class OpenFolderDialog : AppDialog
{
    /// <summary>What the dialog holds besides the file list (the folder, the pattern, the counts, the hint), in DIPs.</summary>
    private const double OtherContentHeight = 210;

    private readonly OpenFolderViewModel _viewModel;

    public OpenFolderDialog(string folder, string patterns)
    {
        DataContext = _viewModel = new OpenFolderViewModel(folder, patterns, (wanted, subfolders, token) =>
            [.. FolderScanner.Enumerate(folder, wanted, subfolders, token)
                .Select(f => new FolderFile(f.Path, subfolders ? Path.GetRelativePath(folder, f.Path) : f.Name, f.Length, f.LastWriteTime))]);
        InitializeComponent();
        ShowFiles();
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        TextElement.SetFontFeatures(this, AppFonts.Verbatim); // file names as written

        // Enter opens the chosen files. A row would take it like the space bar, which chooses.
        FileList.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                HandleKey(e);
            }
        }, RoutingStrategies.Tunnel);
    }

    /// <summary>The pattern the user ended up with, so it is offered again next time.</summary>
    public string Patterns => string.IsNullOrWhiteSpace(_viewModel.Patterns) ? FolderScanner.DefaultPatterns : _viewModel.Patterns.Trim();

    public IReadOnlyList<string> ChosenPaths => _viewModel.ChosenPaths;

    // The list gives way first, down to a few rows; below that the dialog scrolls.
    protected override void FitHeight(double available) => FileList.Height = DialogSizing.Fit(280, available - OtherContentHeight, 120);

    protected internal override void OnClosed()
    {
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel.Dispose();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OpenFolderViewModel.Files))
        {
            ShowFiles();
        }
    }

    private void ShowFiles()
    {
        ForgetTicks();
        FileList.ItemsSource = _viewModel.Files;
    }

    // With a new selection model: giving up thousands of ticks one by one takes many seconds.
    private void ForgetTicks() => FileList.Selection = new SelectionModel<object?> { SingleSelect = false };

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e) => _viewModel.Choose(FileList.Selection.SelectedItems.OfType<FolderFile>());

    private void OnSelectAllClick(object? sender, RoutedEventArgs e) => FileList.SelectAll();

    private void OnSelectNoneClick(object? sender, RoutedEventArgs e)
    {
        ForgetTicks();
        _viewModel.Choose([]);
    }
}
