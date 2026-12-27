using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace LogLens.Desktop.Views;

/// <summary>
/// The menu bar of the window as the menu bar of macOS. It is made from the items of the window's own menu and follows them, so there is one
/// menu to maintain. An item runs what the item it stands for does.
/// </summary>
internal sealed class NativeMenuBar
{
    private readonly Func<bool> _canRun;

    /// <param name="menu">The menu of the window.</param>
    /// <param name="inApplicationMenu">The items macOS has in the menu with the name of the app.</param>
    /// <param name="fromSystem">The items macOS adds itself.</param>
    /// <param name="canRun">Whether commands can be used now; <see cref="Refresh"/> asks again.</param>
    public NativeMenuBar(Menu menu, IReadOnlyCollection<MenuItem> inApplicationMenu, IReadOnlyCollection<MenuItem> fromSystem, Func<bool> canRun)
    {
        _canRun = canRun;
        HashSet<MenuItem> leftOut = [.. inApplicationMenu, .. fromSystem];
        Fill(Window, menu.Items, leftOut);
        foreach (var item in inApplicationMenu)
        {
            if (Application.Items.Count > 0)
            {
                Application.Items.Add(new NativeMenuItemSeparator());
            }

            Application.Items.Add(Mirror(item, leftOut));
        }
    }

    /// <summary>The menus next to the application menu.</summary>
    public NativeMenu Window { get; } = [];

    /// <summary>The start of the application menu; the system's items, Hide and Quit among them, come after these.</summary>
    public NativeMenu Application { get; } = [];

    /// <summary>
    /// Whether the menu bar of macOS handles <paramref name="gesture"/> itself: every one with Cmd. The window must not listen for those too, or
    /// they could run twice.
    /// </summary>
    public static bool Handles(KeyGesture gesture) => gesture.KeyModifiers.HasFlag(KeyModifiers.Meta);

    /// <summary>Turns the items on or off after what <c>canRun</c> says has changed.</summary>
    public void Refresh()
    {
        Sync(Application);
        Sync(Window);

        static void Sync(NativeMenu menu)
        {
            foreach (var item in menu.Items.OfType<Mirrored>())
            {
                item.Sync();
                if (item.Menu is { } submenu)
                {
                    Sync(submenu);
                }
            }
        }
    }

    private void Fill(NativeMenu target, IEnumerable<object?> source, IReadOnlyCollection<MenuItem> leftOut)
    {
        target.Items.Clear();
        var separate = false; // a line only between two items: what was next to it may be left out
        foreach (var entry in source)
        {
            if (entry is Separator)
            {
                separate = target.Items.Count > 0;
            }
            else if (entry is MenuItem item && !leftOut.Contains(item))
            {
                if (separate)
                {
                    target.Items.Add(new NativeMenuItemSeparator());
                    separate = false;
                }

                target.Items.Add(Mirror(item, leftOut));
            }
        }
    }

    private Mirrored Mirror(MenuItem source, IReadOnlyCollection<MenuItem> leftOut)
    {
        var item = new Mirrored(source, _canRun);
        FillSubmenu();

        // A menu that is filled in code is emptied and filled again, so wait until that is done.
        var queued = false;
        source.Items.CollectionChanged += (_, _) =>
        {
            if (!queued)
            {
                queued = true;
                Dispatcher.UIThread.Post(() =>
                {
                    queued = false;
                    FillSubmenu();
                });
            }
        };
        return item;

        void FillSubmenu()
        {
            if (source.Items.Count > 0)
            {
                Fill(item.Menu ??= [], source.Items, leftOut);
            }
            else
            {
                item.Menu = null;
            }
        }
    }

    /// <summary>One item, kept like the one it stands for.</summary>
    private sealed class Mirrored : NativeMenuItem
    {
        private readonly MenuItem _source;
        private readonly Func<bool> _canRun;

        public Mirrored(MenuItem source, Func<bool> canRun)
        {
            _source = source;
            _canRun = canRun;
            ToggleType = source.ToggleType;
            Click += (_, _) =>
            {
                if (_source.IsEnabled && _canRun())
                {
                    _source.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                    Sync();
                }
            };
            source.PropertyChanged += (_, e) =>
            {
                if (e.Property == InputElement.IsEnabledProperty || e.Property == MenuItem.IsCheckedProperty)
                {
                    Sync();
                }
            };
            Sync();
        }

        public void Sync()
        {
            Header = Text(_source.Header);
            IsEnabled = _source.IsEnabled && _canRun();
            IsChecked = _source.IsChecked;
            Gesture = _source.InputGesture is { } gesture && Handles(gesture) ? gesture : null;
        }

        /// <summary>macOS has no access keys: the underscore that marks one goes. A header that is a text block has none.</summary>
        private static string? Text(object? header) => header is TextBlock block ? block.Text : (header as string)?.Replace("_", string.Empty);
    }
}
