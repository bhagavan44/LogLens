using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LogLens.Core.Layout;
using LogLens.Desktop.Services;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>
/// The tab strip (FR-O2): one <see cref="LogTab"/> per open log, in the order of <see cref="MainViewModel.Tabs"/>. Drag a tab to move it, close
/// it with its button or a middle click, and scroll with the wheel when the tabs don't fit.
/// </summary>
public sealed partial class LogTabs : UserControl
{
    private const double WheelStep = 60;
    private const double DragThreshold = 6;

    private MainViewModel? _viewModel;
    private bool _syncing;
    private LogTab? _pressed;
    private Point _pressedAt;
    private bool _dragging;

    public LogTabs()
    {
        InitializeComponent();
        TextElement.SetFontFeatures(this, AppFonts.Verbatim); // file names as written
        ToolTip.SetTip(AddButton, $"Open files ({Shortcuts.Current.Text(Shortcuts.Current.Open)})");
        Scroller.AddHandler(PointerWheelChangedEvent, OnWheel, RoutingStrategies.Tunnel);

        // Tabs mark presses as handled when they select.
        Strip.AddHandler(PointerPressedEvent, OnStripPressed, handledEventsToo: true);
        Strip.AddHandler(PointerMovedEvent, OnStripMoved, handledEventsToo: true);
        Strip.AddHandler(PointerReleasedEvent, OnStripReleased, handledEventsToo: true);
        Strip.AddHandler(PointerCaptureLostEvent, OnStripCaptureLost);
    }

    /// <summary>The + button, for a hint to point at.</summary>
    public Control AddTarget => AddButton;

    /// <summary>The + button.</summary>
    public event EventHandler? AddRequested;

    /// <summary>True while the user is in the strip with the keyboard, so the focus should stay there when another tab comes to the front.</summary>
    public bool HasKeyboardFocus => Tabs.Any(tab => tab.Classes.Contains(":focus-visible"));

    private IEnumerable<LogTab> Tabs => Strip.Items.OfType<LogTab>();

    /// <summary>Shows the tabs of <paramref name="viewModel"/> from now on, until <see cref="Detach"/>.</summary>
    public void Attach(MainViewModel viewModel)
    {
        _viewModel = viewModel;
        viewModel.Tabs.CollectionChanged += OnTabsChanged;
        viewModel.TabChanged += OnTabChanged;
        Sync();
    }

    public void Detach()
    {
        if (_viewModel is { } viewModel)
        {
            viewModel.Tabs.CollectionChanged -= OnTabsChanged;
            viewModel.TabChanged -= OnTabChanged;
        }
    }

    /// <summary>Selects the tab of the log in front and scrolls to it.</summary>
    public void SyncSelected()
    {
        var hadFocus = HasKeyboardFocus;
        var selected = Tabs.FirstOrDefault(tab => ReferenceEquals(tab.Log, _viewModel!.CurrentLog));
        Quietly(() => Strip.SelectedItem = selected);
        if (hadFocus)
        {
            selected?.Focus(NavigationMethod.Directional);
        }

        // A new tab has no place yet.
        Dispatcher.UIThread.Post(() => (Strip.SelectedItem as LogTab)?.BringIntoView(), DispatcherPriority.Loaded);
    }

    private void OnTabsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Sync();

    private void OnTabChanged(object? sender, LogViewModel log) => Tabs.FirstOrDefault(tab => ReferenceEquals(tab.Log, log))?.Update();

    /// <summary>Makes the strip show the open logs in order, keeping the tabs that stay.</summary>
    private void Sync()
    {
        var logs = _viewModel!.Tabs;
        Quietly(() =>
        {
            foreach (var closed in Tabs.Where(tab => !logs.Contains(tab.Log)).ToList())
            {
                Strip.Items.Remove(closed);
            }

            for (var i = 0; i < logs.Count; i++)
            {
                if (i < Strip.Items.Count && ReferenceEquals(((LogTab)Strip.Items[i]!).Log, logs[i]))
                {
                    continue;
                }

                var tab = Tabs.FirstOrDefault(t => ReferenceEquals(t.Log, logs[i])) ?? CreateTab(logs[i]);
                Strip.Items.Remove(tab);
                Strip.Items.Insert(i, tab);
            }
        });
        IsVisible = logs.Count > 0;
        SyncSelected();
    }

    /// <summary>Changes the tabs without the strip's own choice of a selected tab reaching the view-model.</summary>
    private void Quietly(Action change)
    {
        var before = _syncing;
        _syncing = true;
        try
        {
            change();
        }
        finally
        {
            _syncing = before;
        }
    }

    private LogTab CreateTab(LogViewModel log)
    {
        var tab = new LogTab(log);
        tab.CloseRequested += (_, _) => _viewModel!.CloseTab(log);
        var close = new MenuItem { Header = "Close tab", InputGesture = Shortcuts.Current.CloseTab };
        close.Click += (_, _) => _viewModel!.CloseTab(log);
        var closeOthers = new MenuItem { Header = "Close other tabs" };
        closeOthers.Click += (_, _) => _viewModel!.CloseOthers(log);
        var menu = new MenuFlyout { Items = { close, closeOthers } };
        menu.Opening += (_, _) => closeOthers.IsEnabled = _viewModel!.Tabs.Count > 1;
        tab.ContextFlyout = menu;
        return tab;
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && Strip.SelectedItem is LogTab tab)
        {
            _viewModel!.CurrentLog = tab.Log;
        }
    }

    private void OnAddClick(object? sender, RoutedEventArgs e) => AddRequested?.Invoke(this, EventArgs.Empty);

    // ------------------------------------------------------------------ more tabs than fit

    private void OnScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        // With the scroll buttons there is less room: they go again when the tabs would fit without them.
        var hidden = Scroller.Extent.Width - Scroller.Viewport.Width;
        ScrollLeftButton.IsVisible = ScrollRightButton.IsVisible = hidden > (ScrollLeftButton.IsVisible ? ScrollLeftButton.Width + ScrollRightButton.Width : 0) + 1;
        ScrollLeftButton.IsEnabled = Scroller.Offset.X > 0.5;
        ScrollRightButton.IsEnabled = Scroller.Offset.X < hidden - 0.5;
        if (e.ViewportDelta.X < 0)
        {
            (Strip.SelectedItem as LogTab)?.BringIntoView(); // the window became narrower
        }
    }

    private void OnWheel(object? sender, PointerWheelEventArgs e)
    {
        ScrollBy(-(e.Delta.Y + e.Delta.X) * WheelStep);
        e.Handled = true;
    }

    private void OnScrollLeftClick(object? sender, RoutedEventArgs e) => ScrollBy(-WheelStep);

    private void OnScrollRightClick(object? sender, RoutedEventArgs e) => ScrollBy(WheelStep);

    private void ScrollBy(double distance)
        => Scroller.Offset = new Vector(Math.Clamp(Scroller.Offset.X + distance, 0, Math.Max(0, Scroller.Extent.Width - Scroller.Viewport.Width)), 0);

    // ------------------------------------------------------------------ moving a tab

    private void OnStripPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(Strip).Properties.IsLeftButtonPressed && e.Source is Visual source && source.FindAncestorOfType<Button>(includeSelf: true) is null)
        {
            _pressed = source.FindAncestorOfType<LogTab>(includeSelf: true);
            _pressedAt = e.GetPosition(Strip);
        }
    }

    private void OnStripMoved(object? sender, PointerEventArgs e)
    {
        if (_pressed is not { } tab || _viewModel!.Tabs.IndexOf(tab.Log) is not (>= 0 and var from))
        {
            return;
        }

        var at = e.GetPosition(Strip);
        if (!e.GetCurrentPoint(Strip).Properties.IsLeftButtonPressed)
        {
            EndDrag(); // released where the strip didn't see it
            return;
        }

        if (!_dragging)
        {
            if (Math.Abs(at.X - _pressedAt.X) < DragThreshold)
            {
                return;
            }

            // The strip keeps the pointer: the tab itself is taken out and put back when it moves.
            _dragging = true;
            e.Pointer.Capture(Strip);
        }

        var to = TabDrag.Target([.. Tabs.Select(t => t.Bounds.Width)], from, at.X);
        if (to != from)
        {
            _viewModel.MoveTab(from, to);
            Strip.UpdateLayout(); // the next move is measured against the new order
        }
    }

    private void OnStripReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_dragging)
        {
            e.Pointer.Capture(null);
        }

        EndDrag();
    }

    private void OnStripCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (ReferenceEquals(e.Source, Strip))
        {
            EndDrag(); // not the tab's own capture, which goes when the drag starts
        }
    }

    private void EndDrag()
    {
        _pressed = null;
        _dragging = false;
    }
}
