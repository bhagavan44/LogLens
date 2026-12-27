using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using LogLens.Core.Analysis;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>One row of the statistics lists. New numbers replace what it shows, not the row, so the focus stays where it is.</summary>
public sealed partial class StatisticsRow : ObservableObject
{
    public StatisticsRow(StatGroup group) => Group = group;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountText), nameof(AccessibleName))]
    public partial StatGroup Group { get; set; }

    public string CountText => Group.Count.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>What a screen reader says for the row.</summary>
    public string AccessibleName => $"{CountText} times: {Group.Key}";
}

/// <summary>The statistics of the listed events in the detail pane (FR-X1); a click on a line shows only its events (FR-X2).</summary>
public sealed partial class StatisticsView : UserControl
{
    private LogViewModel? _observed;

    public StatisticsView()
    {
        InitializeComponent();
        MessageList.ItemsSource = new ObservableCollection<StatisticsRow>();
        ExceptionList.ItemsSource = new ObservableCollection<StatisticsRow>();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_observed is not null)
        {
            _observed.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _observed = DataContext as LogViewModel;
        if (_observed is not null)
        {
            _observed.PropertyChanged += OnViewModelPropertyChanged; // the view-model and its view live and go together
            ShowGroups();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LogViewModel.Statistics))
        {
            ShowGroups();
        }
    }

    private void ShowGroups()
    {
        Show(MessageList, _observed!.Statistics.TopMessages);
        Show(ExceptionList, _observed.Statistics.TopExceptions);
    }

    // The focus stays on the message it is on, also when that message moves up or down in the list.
    private static void Show(ActionList list, IReadOnlyList<StatGroup> groups)
    {
        var rows = (ObservableCollection<StatisticsRow>)list.ItemsSource!;
        var focused = list.FocusedRow;
        var key = focused < 0 ? null : rows[focused].Group.Key;
        for (var i = 0; i < groups.Count; i++)
        {
            if (i < rows.Count)
            {
                rows[i].Group = groups[i];
            }
            else
            {
                rows.Add(new StatisticsRow(groups[i]));
            }
        }

        while (rows.Count > groups.Count)
        {
            rows.RemoveAt(rows.Count - 1);
        }

        if (key is not null)
        {
            var now = groups.Select(g => g.Key).ToList().IndexOf(key);
            if (now != focused && rows.Count > 0)
            {
                list.FocusRow(now < 0 ? focused : now);
            }
        }
    }

    private void OnMessageInvoked(object? sender, object row) => _observed!.ShowOnlyMessage(((StatisticsRow)row).Group);

    private void OnExceptionInvoked(object? sender, object row) => _observed!.ShowOnlyException(((StatisticsRow)row).Group);
}
