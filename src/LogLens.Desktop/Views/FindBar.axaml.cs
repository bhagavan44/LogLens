using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using LogLens.Desktop.Services;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>The find bar (FR-S3): the text and its options, the number of matches, and Only matches with context.</summary>
public sealed partial class FindBar : UserControl
{
    public FindBar()
    {
        InitializeComponent();
        ContextBox.Maximum = LogViewModel.MaxContextEvents;
        ToolTip.SetTip(PreviousButton, $"Previous match ({Shortcuts.Current.Text(Shortcuts.Current.FindPrevious)})");
        ToolTip.SetTip(NextButton, $"Next match ({Shortcuts.Current.Text(Shortcuts.Current.FindNext)})");
    }

    /// <summary>Go to the next match (<c>true</c>) or the previous one.</summary>
    public event EventHandler<bool>? StepRequested;

    public event EventHandler? CloseRequested;

    /// <summary>Puts the cursor in the box and selects the text.</summary>
    public void FocusText()
    {
        UpdateLayout(); // a bar shown a moment ago has no size yet
        Box.Focus();
        Box.SelectToStart();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled)
        {
            return;
        }

        if (e.Key == Key.Enter && ReferenceEquals(e.Source, Box))
        {
            StepRequested?.Invoke(this, !e.KeyModifiers.HasFlag(KeyModifiers.Shift));
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            CloseRequested?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }
    }

    private void OnNextClick(object? sender, RoutedEventArgs e) => StepRequested?.Invoke(this, true);

    private void OnPreviousClick(object? sender, RoutedEventArgs e) => StepRequested?.Invoke(this, false);

    private void OnCloseClick(object? sender, RoutedEventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);

    // An empty box counts as 0.
    private void OnContextChanged(object? sender, NumericUpDownValueChangedEventArgs e)
    {
        if (DataContext is LogViewModel viewModel)
        {
            viewModel.ContextEvents = (int)(e.NewValue ?? 0);
        }
    }
}
