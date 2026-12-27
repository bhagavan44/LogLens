using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>Sets the time window of a log (FR-S2): its last part, the time around the selected event, or a range that is typed.</summary>
public sealed partial class TimeFilterForm : UserControl
{
    public TimeFilterForm() => InitializeComponent();

    /// <summary>The window was set or cleared.</summary>
    public event EventHandler? Done;

    private LogViewModel ViewModel => (LogViewModel)DataContext!;

    private static TimeSpan SpanOf(object? button) => TimeSpan.FromSeconds(int.Parse((string)((Button)button!).Tag!, CultureInfo.InvariantCulture));

    private void OnLastClick(object? sender, RoutedEventArgs e)
    {
        ViewModel.SetLast(SpanOf(sender));
        Finish();
    }

    private void OnAroundClick(object? sender, RoutedEventArgs e) => FinishIf(ViewModel.SetAround(SpanOf(sender)));

    private void OnApplyClick(object? sender, RoutedEventArgs e) => FinishIf(ViewModel.ApplyTimeBoxes());

    private void OnClearClick(object? sender, RoutedEventArgs e)
    {
        ViewModel.ClearTime();
        Finish();
    }

    private void OnBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            FinishIf(ViewModel.ApplyTimeBoxes());
            e.Handled = true;
        }
    }

    // When it could not be done, the form stays open and says why.
    private void FinishIf(bool done)
    {
        if (done)
        {
            Finish();
        }
    }

    private void Finish() => Done?.Invoke(this, EventArgs.Empty);
}
