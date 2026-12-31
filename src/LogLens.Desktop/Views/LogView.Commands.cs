using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LogLens.Core.Models;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>What the menus, the shortcuts and the row menu do with the log, the clipboard, and where the keyboard focus goes.</summary>
public sealed partial class LogView
{
    /// <summary>Find all starts with the text of the event, but not with all of a huge one.</summary>
    private const int MaxFindAllSeedLength = 200;

    private Control? _lastFocused;
    private bool _lastFocusedInFilters;
    private NavigationMethod _lastFocusMethod;

    // ------------------------------------------------------------------ commands (menu and shortcuts)

    /// <summary>Moves the keyboard focus to the list.</summary>
    public void FocusList() => EventGrid.Focus();

    /// <summary>The query bar, for a hint to point at.</summary>
    public Control FilterTarget => Filters.QueryTarget;

    /// <summary>Ctrl+L: puts the cursor in the query bar.</summary>
    public void FocusQuery() => Filters.FocusQuery();

    /// <summary>Ctrl+F: shows the find bar and puts the cursor in it.</summary>
    public void FocusFind()
    {
        ViewModel.FindBarVisible = true;
        Find.FocusText();
    }

    /// <summary>F3 / Shift+F3: the next / previous match; opens the find bar first when it is closed.</summary>
    public void FindNext(bool forward)
    {
        if (!ViewModel.FindBarVisible)
        {
            FocusFind();
            return;
        }

        EventGrid.RevealIndex(ViewModel.StepMatch(EventGrid.ActiveIndex, forward));
    }

    /// <summary>Ctrl+E / Ctrl+Shift+E: the next / previous warning, error or fatal event (FR-N3).</summary>
    public void GoToProblem(bool forward) => EventGrid.RevealIndex(ViewModel.NextProblemRow(EventGrid.ActiveIndex, forward));

    /// <summary>Ctrl+G: jumps to an event number or a time (FR-G7).</summary>
    public async Task GoToAsync()
    {
        var dialog = new GoToDialog(ViewModel.ResolveGoTo);
        if (Dialogs is { } dialogs && await dialogs.ShowAsync(dialog) == DialogResult.Primary)
        {
            EventGrid.RevealIndex(dialog.TargetRow);
            FocusList();
        }
    }

    /// <summary>Ctrl+Shift+F: lists every event that contains a text (FR-N4), offering the one selected in the detail pane or the active message.</summary>
    public async Task FindAllAsync()
    {
        var seed = SelectedDetailText() ?? (EventGrid.ActiveEvent is { IsUnparsed: false } active ? LogText.FirstLine(active.Message) : string.Empty);
        var dialog = new FindAllDialog(LogText.Start(seed, MaxFindAllSeedLength), ViewModel.ContextEvents, ViewModel.IsMerged);
        if (Dialogs is { } dialogs && await dialogs.ShowAsync(dialog) == DialogResult.Primary)
        {
            ViewModel.FindAllContaining(dialog.Text, dialog.ContextEvents, dialog.ClearOtherFilters);
            FocusList();
        }
    }

    /// <summary>The first line of the text selected in the detail pane, if any.</summary>
    private string? SelectedDetailText()
        => ViewModel is { DetailView: DetailView.Event, DetailPaneHidden: false } && LogText.FirstLine(Details.SelectedText.Trim()).Trim() is { Length: > 0 } text ? text : null;

    private DialogHost? Dialogs => (TopLevel.GetTopLevel(this) as MainWindow)?.Dialogs;

    /// <summary>Ctrl+T: starts or stops showing new events as they are written (FR-T1).</summary>
    public void ToggleTail()
    {
        if (ViewModel.CanFollow)
        {
            ViewModel.IsFollowing = !ViewModel.IsFollowing;
        }
    }

    /// <summary>Ctrl+Shift+P: holds back new events, or shows them again.</summary>
    public void TogglePause()
    {
        if (ViewModel.IsFollowing)
        {
            ViewModel.IsPaused = !ViewModel.IsPaused;
        }
    }

    /// <summary>F5: reads what was written since, when the log isn't followed.</summary>
    public void Refresh()
    {
        if (ViewModel.CanRefresh)
        {
            ViewModel.Refresh();
        }
    }

    public void ClearFilters()
    {
        ViewModel.ClearFilters();
        ViewModel.ContextEvents = 0;
    }

    private void OnClearFiltersRequested(object? sender, EventArgs e) => ClearFilters();

    private void OnFiltersFinished(object? sender, EventArgs e) => FocusList();

    private void OnFindStepRequested(object? sender, bool forward) => FindNext(forward);

    private void OnFindCloseRequested(object? sender, EventArgs e)
    {
        ViewModel.FindBarVisible = false;
        FocusList();
    }

    private void OnJumpToLatestClick(object? sender, RoutedEventArgs e)
    {
        ViewModel.JumpToLatest();
        FocusList();
    }

    private void OnStopLoadingClick(object? sender, RoutedEventArgs e) => ViewModel.StopLoading();

    // ------------------------------------------------------------------ keyboard focus

    private void OnDescendantGotFocus(object? sender, FocusChangedEventArgs e)
    {
        _lastFocused = e.Source as Control;
        _lastFocusedInFilters = _lastFocused is not null && Filters.IsVisualAncestorOf(_lastFocused);
        _lastFocusMethod = e.NavigationMethod;
    }

    // A control that is hidden, disabled or removed while it has the focus leaves the window without one, and the keyboard dead. The focus then
    // goes to what is next to it: a chip that was closed, Pause when the tail stops, Remove in the empty list, the detail pane.
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsKeyboardFocusWithinProperty && !change.GetNewValue<bool>())
        {
            Dispatcher.UIThread.Post(RestoreLostFocus);
        }
    }

    private void RestoreLostFocus()
    {
        if (TopLevel.GetTopLevel(this) is not Window { IsActive: true, FocusManager: { } focus } || focus.GetFocusedElement() is not null)
        {
            return; // another tab, another window, or the focus went somewhere else
        }

        if (_lastFocusedInFilters)
        {
            Filters.RestoreFocus(_lastFocused, _lastFocusMethod);
        }
        else
        {
            EventGrid.Focus(_lastFocusMethod);
        }
    }

    // ------------------------------------------------------------------ row context menu (FR-S5)

    // At the pointer, or at the active row for the menu key; an empty list has no menu.
    private void OnRowMenuRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (EventGrid.ActiveEvent is null)
        {
            e.Handled = true;
        }
        else if (!e.TryGetPosition(EventGrid, out _))
        {
            EventGrid.ContextFlyout!.ShowAt((Control?)EventGrid.ActiveRowVisual() ?? EventGrid);
            e.Handled = true;
        }
    }

    private void OnRowMenuOpening(object? sender, EventArgs e)
    {
        var active = EventGrid.ActiveEvent;
        RowShowLikeItem.IsEnabled = RowHideLikeItem.IsEnabled = active is { IsUnparsed: false };
        RowAroundItem.IsEnabled = active is { HasTimestamp: true };
        RowOnlyLevelItem.IsEnabled = RowHideLevelItem.IsEnabled = active is not null && ViewModel.CanFilterByLevel(active.Level);
        RowBookmarkItem.Header = active is not null && ViewModel.IsBookmarked(active) ? "Remove bookmark" : "Bookmark";
    }

    private void OnRowShowLikeClick(object? sender, RoutedEventArgs e)
    {
        if (EventGrid.ActiveEvent is { } active)
        {
            ViewModel.ShowOnlyLike(active);
        }
    }

    private void OnRowHideLikeClick(object? sender, RoutedEventArgs e)
    {
        if (EventGrid.ActiveEvent is { } active)
        {
            ViewModel.HideLike(active);
        }
    }

    private void OnRowOnlyLevelClick(object? sender, RoutedEventArgs e)
    {
        if (EventGrid.ActiveEvent is { } active)
        {
            ViewModel.ShowOnlyLevel(active.Level);
        }
    }

    private void OnRowHideLevelClick(object? sender, RoutedEventArgs e)
    {
        if (EventGrid.ActiveEvent is { } active)
        {
            ViewModel.HideLevel(active.Level);
        }
    }

    private void OnRowAroundClick(object? sender, RoutedEventArgs e) => ViewModel.SetAround(TimeSpan.FromSeconds(30));

    private async void OnRowFindAllClick(object? sender, RoutedEventArgs e) => await FindAllAsync();

    // ------------------------------------------------------------------ clipboard (FR-X2)

    private void OnCopyRequested(object? sender, bool raw) => CopySelection(raw);

    private void OnCopyClick(object? sender, RoutedEventArgs e) => CopySelection(raw: false);

    private void OnCopyRawClick(object? sender, RoutedEventArgs e) => CopySelection(raw: true);

    private async void OnCopyMarkdownClick(object? sender, RoutedEventArgs e)
    {
        var events = EventGrid.SelectedEvents().ToList();
        if (events.Count > 0)
        {
            await CopyAsync(await ViewModel.BuildMarkdownAsync(events));
        }
    }

    private async void OnDetailCopyRequested(object? sender, string text) => await CopyAsync(text);

    private async void CopySelection(bool raw)
    {
        if (EventGrid.SelectedCount > 0)
        {
            await CopyAsync(ViewModel.BuildCopyText(EventGrid.SelectedEvents(), raw));
        }
    }

    private async Task CopyAsync(string text)
    {
        try
        {
            if (TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
            {
                throw new InvalidOperationException("There is no clipboard on this desktop.");
            }

            await clipboard.SetTextAsync(text);
        }
        catch (Exception ex)
        {
            ViewModel.ReportCopyFailed(ex); // each platform fails in its own way, and none is worth losing the window for
        }
    }
}
