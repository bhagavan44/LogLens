using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using LogLens.Core.Analysis;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>The timeline above the list (FR-N2): its bars (<see cref="TimelineChart"/>), the times at its ends and the link that clears a range.</summary>
public sealed partial class TimelineStrip : UserControl
{
    public TimelineStrip()
    {
        InitializeComponent();
        Chart.PropertyChanged += (_, e) =>
        {
            if (e.Property == TimelineChart.DataProperty)
            {
                var data = Chart.Data;
                StartText.Text = data.IsEmpty ? string.Empty : TimelineText.Time(data.Start);
                EndText.Text = data.IsEmpty ? string.Empty : TimelineText.Time(data.End);
            }
        };
    }

    private LogViewModel ViewModel => (LogViewModel)DataContext!;

    private void OnRangeSelected(object? sender, (DateTime From, DateTime To) range) => ViewModel.SelectTimeRange(range.From, range.To);

    private void OnClearRequested(object? sender, EventArgs e) => ViewModel.ClearTime();

    private void OnAnnounced(object? sender, string text) => Announcer.Say(text);

    // The link goes away with the range, and with it the focus: that stays on the timeline.
    private void OnClearClick(object? sender, RoutedEventArgs e)
    {
        var byKeyboard = ((IPseudoClasses)ClearButton.Classes).Contains(":focus-visible");
        ViewModel.ClearTime();
        Chart.Focus(byKeyboard ? NavigationMethod.Tab : NavigationMethod.Pointer);
    }
}
