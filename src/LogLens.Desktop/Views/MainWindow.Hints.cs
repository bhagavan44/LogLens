using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using LogLens.Desktop.Services;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>
/// First-run hints (UX-7): two <see cref="HintTip"/>s shown one after the other the first time a log is open, once per computer
/// (<see cref="Core.Settings.AppSettings.HintsSeen"/>). Only the LogLens that owns the profile shows them; Help ▸ Show the first-run hints
/// again brings them back.
/// </summary>
public sealed partial class MainWindow
{
    private enum Hint
    {
        None,
        Filter,
        Tabs,
    }

    private Hint _hint;
    private bool _hintsQueued;

    /// <summary>The log in front changed: the hints follow it, go away with the last log, or show for the first time if they are still due.</summary>
    private void SyncHints()
    {
        if (CurrentView is null)
        {
            CloseHints();
        }
        else if (_hint != Hint.None)
        {
            ShowHint(_hint);
        }
        else if (!_hintsQueued && ViewModel.RemembersSession && !_settings.Current.HintsSeen)
        {
            _hintsQueued = true;
            Dispatcher.UIThread.Post(() =>
            {
                _hintsQueued = false;
                StartHints();
            }, DispatcherPriority.Loaded); // once the view of the log is laid out
        }
    }

    private void StartHints()
    {
        if (CurrentView is null)
        {
            return;
        }

        ShowHint(Hint.Filter);

        // Seen from the moment they show, so a crash or a quick close does not bring them back.
        _settings.Update(s => s with { HintsSeen = true });
    }

    private void ShowHint(Hint hint)
    {
        _hint = hint;
        if (hint == Hint.Filter)
        {
            HintTip.Show(
                CurrentView!.FilterTarget,
                "Find what matters",
                $"Type a query such as @l >= 'Warning' ({Shortcuts.Current.Text(Shortcuts.Current.FocusQuery)}); ? lists the syntax. Right-click a row to show or hide events like it. Saved keeps a filter for later.",
                "Skip",
                hasNext: true);
        }
        else
        {
            HintTip.Show(
                Tabs.AddTarget,
                "Several logs at once",
                "Open more files with + or by dropping them on the window. File ▸ Merge files into one view puts them on one timeline. F1 lists every shortcut.",
                "Got it",
                hasNext: false);
        }
    }

    private void CloseHints()
    {
        _hint = Hint.None;
        HintTip.Hide();
    }

    private void OnHintAnswered(object? sender, bool next)
    {
        if (next)
        {
            ShowHint(Hint.Tabs);
            HintTip.FocusButton();
        }
        else
        {
            CloseHints();
            FocusContent();
        }
    }

    private void OnShowHints(object? sender, RoutedEventArgs e)
    {
        if (CurrentView is null)
        {
            ViewModel.Notice = new Notice(NoticeSeverity.Informational, "Open a log first", "The hints point at parts of an open log.");
            return;
        }

        StartHints();
        Dispatcher.UIThread.Post(HintTip.FocusButton); // asked for, so the keyboard goes there once the menu is closed
    }
}
