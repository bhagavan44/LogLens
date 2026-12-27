using Avalonia.Controls;
using Avalonia.Interactivity;
using LogLens.Desktop.Services;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>The bookmarks of a log in the detail pane (FR-N1): go to one, write a note on it, or remove it.</summary>
public sealed partial class BookmarksView : UserControl
{
    public BookmarksView()
    {
        InitializeComponent();
        EmptyText.Text = $"No bookmarks yet. Press {Shortcuts.Current.Text(Shortcuts.Current.ToggleBookmark)} on an event to bookmark it, then "
            + $"{Shortcuts.Current.Text(Shortcuts.Current.NextBookmark)} / {Shortcuts.Current.Text(Shortcuts.Current.PreviousBookmark)} to step through them.";
    }

    /// <summary>The user wants to see the event of a bookmark in the list.</summary>
    public event EventHandler<BookmarkItem>? GoToRequested;

    /// <summary>Why a bookmark can't be gone to; null for nothing.</summary>
    public string? Hint
    {
        get => HintText.IsVisible ? HintText.Text : null;
        set
        {
            HintText.IsVisible = value is not null;
            HintText.Text = value;
        }
    }

    private LogViewModel ViewModel => (LogViewModel)DataContext!;

    private void OnRowInvoked(object? sender, object row) => GoToRequested?.Invoke(this, (BookmarkItem)row);

    private void OnRemoveClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: BookmarkItem item })
        {
            var index = ViewModel.Bookmarks.IndexOf(item);
            ViewModel.RemoveBookmark(item);
            List.FocusRow(index); // the one that took its place
        }
    }

    private void OnClearClick(object? sender, RoutedEventArgs e) => ViewModel.ClearBookmarks();
}
