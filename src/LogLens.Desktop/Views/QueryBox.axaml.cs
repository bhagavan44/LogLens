using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>
/// The query bar with its suggestions (FR-S4). What is suggested is worked out in <see cref="LogViewModel"/>; this shows the list and takes
/// the keys while it is open.
/// </summary>
public sealed partial class QueryBox : UserControl
{
    private LogViewModel? _viewModel;

    public QueryBox()
    {
        InitializeComponent();
        Box.AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
        Box.PropertyChanged += OnBoxPropertyChanged;
    }

    /// <summary>Enter applied the query: the user is done here.</summary>
    public event EventHandler? Applied;

    /// <summary>Puts the cursor in the box and selects the query.</summary>
    public void FocusQuery(NavigationMethod method = NavigationMethod.Unspecified)
    {
        Box.Focus(method);
        Box.SelectToStart();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _viewModel = (LogViewModel)DataContext!;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    // Another tab comes forward, or this one was closed.
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        CloseSuggestions();
        _viewModel!.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel = null;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(LogViewModel.Suggestions):
                ShowSuggestions();
                break;
            case nameof(LogViewModel.SuggestionIndex):
                ShowHighlightedSuggestion();
                break;
        }
    }

    // ------------------------------------------------------------------ keys

    // Keys the list takes while it is open; everything else, and Enter and Tab with nothing highlighted, does what it always does.
    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (_viewModel is not { } viewModel || e.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        var open = viewModel.HasSuggestions;
        switch (e.Key)
        {
            case Key.Down or Key.Up when open:
                viewModel.MoveSuggestion(e.Key == Key.Down ? 1 : -1);
                e.Handled = true;
                break;
            case Key.Down:
                viewModel.Suggest(Box.Text ?? string.Empty, Box.CaretIndex, requested: true);
                e.Handled = viewModel.HasSuggestions;
                break;
            case Key.Enter or Key.Tab when open && viewModel.SuggestionIndex >= 0:
                AcceptSuggestion(null);
                e.Handled = true;
                break;
            case Key.Enter or Key.Tab when open:
                CloseSuggestions();
                break;
            case Key.Escape when open:
                CloseSuggestions();
                e.Handled = true;
                break;
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            _viewModel?.ApplyQueryNow();
            Applied?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && Box.Text is { Length: > 0 })
        {
            Box.Clear();
            e.Handled = true;
        }
    }

    // ------------------------------------------------------------------ suggestions

    private void OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        // Text set by a click elsewhere (a saved filter, a property, Clear filters) opens nothing.
        if (Box.IsFocused)
        {
            _viewModel?.Suggest(Box.Text ?? string.Empty, Box.CaretIndex);
        }
    }

    // The caret moved: the list belongs to the word it is in now.
    private void OnBoxPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != TextBox.CaretIndexProperty && e.Property != TextBox.SelectionEndProperty || _viewModel is not { HasSuggestions: true } viewModel)
        {
            return;
        }

        if (Box.SelectionStart != Box.SelectionEnd)
        {
            CloseSuggestions();
        }
        else
        {
            viewModel.Suggest(Box.Text ?? string.Empty, Box.CaretIndex);
        }
    }

    private void OnGotFocus(object? sender, FocusChangedEventArgs e) => _viewModel?.PrepareSuggestions();

    private void OnLostFocus(object? sender, FocusChangedEventArgs e) => CloseSuggestions();

    private void OnSuggestionTapped(object? sender, TappedEventArgs e)
    {
        if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is { } line)
        {
            AcceptSuggestion(SuggestionList.IndexFromContainer(line));
        }
    }

    private void AcceptSuggestion(int? index)
    {
        if (_viewModel?.AcceptSuggestion(index) is { } caret)
        {
            Box.CaretIndex = caret; // the text has come through the binding
        }
    }

    private void CloseSuggestions()
    {
        _viewModel?.CloseSuggestions();
        SuggestionPopup.IsOpen = false;
    }

    private void ShowSuggestions()
    {
        var suggestions = _viewModel!.Suggestions;
        var wasOpen = SuggestionPopup.IsOpen;
        SuggestionList.ItemsSource = suggestions;
        SuggestionPopup.IsOpen = suggestions.Count > 0 && Box.IsFocused;
        if (SuggestionPopup.IsOpen && !wasOpen)
        {
            Announcer.Say(string.Create(CultureInfo.InvariantCulture, $"{suggestions.Count} {(suggestions.Count == 1 ? "suggestion" : "suggestions")}. Down to choose."));
        }
    }

    // The focus stays in the query box, so the highlighted line has to be said.
    private void ShowHighlightedSuggestion()
    {
        var suggestions = _viewModel!.Suggestions;
        var index = _viewModel.SuggestionIndex;
        SuggestionList.SelectedIndex = index;
        if (index < 0 || index >= suggestions.Count)
        {
            return;
        }

        SuggestionList.ScrollIntoView(index);
        var item = suggestions[index];
        var description = item.Description.Length > 0 ? ", " + item.Description : string.Empty;
        Announcer.Say(string.Create(CultureInfo.InvariantCulture, $"{item.Text}{description}, {index + 1} of {suggestions.Count}"));
    }
}
