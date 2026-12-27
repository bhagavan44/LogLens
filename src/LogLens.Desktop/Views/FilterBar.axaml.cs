using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using LogLens.Core.Settings;
using LogLens.Desktop.Services;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>The filter bar of a log: the query with Tail, Pause and Refresh beside it, the filters, and the quick-filter chips.</summary>
public sealed partial class FilterBar : UserControl
{
    private const double MaxMenuTextWidth = 360;

    public FilterBar()
    {
        InitializeComponent();
        ToolTip.SetTip(TailButton, $"Show new events as they are written ({Shortcuts.Current.Text(Shortcuts.Current.Tail)})");
        ToolTip.SetTip(PauseButton, "Hold back new events so the list stays still; they are kept and shown on resume");
        ToolTip.SetTip(RefreshButton, $"Read what was written since ({Shortcuts.Current.Text(Shortcuts.Current.Refresh)})");
        ToolTip.SetTip(DetailPaneButton, $"Hide or show the details pane ({Shortcuts.Current.Text(Shortcuts.Current.DetailPane)})");
        Query.Applied += (_, _) => Finished?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The user applied a query or picked a saved filter: the focus goes to the list.</summary>
    public event EventHandler? Finished;

    public event EventHandler? ClearRequested;

    public event EventHandler? DetailPaneRequested;

    /// <summary>Where the saved filters are; set before the bar is shown.</summary>
    public SettingsService? Settings { get; set; }

    private LogViewModel ViewModel => (LogViewModel)DataContext!;

    /// <summary>The query bar, for a hint to point at.</summary>
    public Control QueryTarget => Query;

    public void FocusQuery(NavigationMethod method = NavigationMethod.Unspecified) => Query.FocusQuery(method);

    /// <summary>
    /// Takes the focus back after <paramref name="lost"/>, a control of this bar, went away: Tail for Pause and Refresh, which take each
    /// other's place, and the query for the rest.
    /// </summary>
    public void RestoreFocus(object? lost, NavigationMethod method)
    {
        if (!((ReferenceEquals(lost, PauseButton) || ReferenceEquals(lost, RefreshButton)) && TailButton.Focus(method)))
        {
            FocusQuery(method);
        }
    }

    private void OnRefreshClick(object? sender, RoutedEventArgs e) => ViewModel.Refresh();

    private void OnDetailPaneClick(object? sender, RoutedEventArgs e) => DetailPaneRequested?.Invoke(this, EventArgs.Empty);

    private void OnClearPinClick(object? sender, RoutedEventArgs e) => ViewModel.ClearPin();

    private void OnClearHiddenGroupsClick(object? sender, RoutedEventArgs e) => ViewModel.ClearHiddenGroups();

    private void OnClearFiltersClick(object? sender, RoutedEventArgs e) => ClearRequested?.Invoke(this, EventArgs.Empty);

    private void OnTimeFormDone(object? sender, EventArgs e) => TimeButton.Flyout!.Hide();

    // ------------------------------------------------------------------ saved filters (FR-S7)

    // A new menu every time: one that is filled while it opens stays empty on screen.
    private void OnSavedFiltersClick(object? sender, RoutedEventArgs e) => CreateSavedFiltersMenu().ShowAt(SavedFiltersButton);

    /// <summary>The Saved menu: one item per saved filter (ticked when it is in force), then Save and Delete.</summary>
    private MenuFlyout CreateSavedFiltersMenu()
    {
        var flyout = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
        var menu = flyout.Items;
        var saved = Settings!.Current.SavedFilters;
        foreach (var filter in saved)
        {
            var item = new MenuItem { Header = NameOf(filter), ToggleType = MenuItemToggleType.CheckBox, IsChecked = ViewModel.Matches(filter) };
            ToolTip.SetTip(item, ViewModel.Describe(filter));
            item.Click += (_, _) =>
            {
                ViewModel.ApplySavedFilter(filter);
                Finish();
            };
            menu.Add(item);
        }

        if (saved.Count == 0)
        {
            menu.Add(new MenuItem { Header = "No saved filters yet", IsEnabled = false });
        }

        menu.Add(new Separator());
        var save = new MenuItem { Header = "Save current filter…", Icon = Icon("SaveIcon") };
        save.Click += (_, _) => AskForFilterName();
        menu.Add(save);

        if (saved.Count > 0)
        {
            var delete = new MenuItem { Header = "Delete", Icon = Icon("DeleteIcon") };
            foreach (var filter in saved)
            {
                var item = new MenuItem { Header = NameOf(filter) };
                item.Click += (_, _) => Settings.Update(s => s.WithoutSavedFilter(filter.Name));
                delete.Items.Add(item);
            }

            menu.Add(delete);
        }

        return flyout;

        // A text block: in a plain header an underscore would mark an access key.
        static TextBlock NameOf(SavedFilter filter) => new() { Text = filter.Name, MaxWidth = MaxMenuTextWidth, TextTrimming = TextTrimming.CharacterEllipsis };

        PathIcon Icon(string key) => new() { Data = (Geometry)this.FindResource(key)! };
    }

    // The menu is still closing, and gives the focus back when it has.
    private void AskForFilterName() => Dispatcher.UIThread.Post(() =>
    {
        SaveFilterForm.Reset();
        FlyoutBase.ShowAttachedFlyout(SavedFiltersButton);
        SaveFilterForm.FocusName();
    });

    // The menu that was used gives the focus back first.
    private void Finish() => Dispatcher.UIThread.Post(() => Finished?.Invoke(this, EventArgs.Empty));

    /// <summary>Saves the query and level buttons under the name; a filter with that name is replaced.</summary>
    private void OnSaveFilter(object? sender, string name)
    {
        Settings!.Update(s => s.WithSavedFilter(ViewModel.CaptureFilter(name)));
        FlyoutBase.GetAttachedFlyout(SavedFiltersButton)!.Hide();
    }

    private void OnSaveFilterCanceled(object? sender, EventArgs e) => FlyoutBase.GetAttachedFlyout(SavedFiltersButton)!.Hide();
}
