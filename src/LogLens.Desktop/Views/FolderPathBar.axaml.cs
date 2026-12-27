using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using LogLens.Core.Layout;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>
/// The path of the folder being browsed on a remote host (FR-O7), as in a file manager: one button per part, each followed by an arrow that
/// lists that folder's sub-folders. Parts that don't fit go behind "…", and the path can be typed instead.
/// </summary>
public sealed partial class FolderPathBar : UserControl
{
    /// <summary>Kept free after the last part, to click for typing a path.</summary>
    private const double SpaceToClick = 32;

    /// <summary>A menu builds every item at once, so a folder with thousands of sub-folders would hold up the window.</summary>
    private const int MostMenuItems = 200;

    private readonly List<(Button Part, Button Arrow, double Width)> _parts = [];
    private RemoteBrowserViewModel? _browser;
    private Button? _more;
    private double _moreWidth;
    private int _hidden;
    private CancellationTokenSource? _subFolders;

    public FolderPathBar()
    {
        InitializeComponent();
        ToolTip.SetTip(Bar, $"Click to type a folder ({Services.Shortcuts.Current.Text(Services.Shortcuts.Current.FocusQuery)})");
    }

    /// <summary>Whose folder is shown; null for none.</summary>
    public RemoteBrowserViewModel? Browser
    {
        get => _browser;
        set
        {
            if (ReferenceEquals(_browser, value))
            {
                return;
            }

            if (_browser is not null)
            {
                _browser.PropertyChanged -= OnBrowserChanged;
            }

            _browser = value;
            if (value is not null)
            {
                value.PropertyChanged += OnBrowserChanged;
            }

            EndTyping();
            Rebuild();
        }
    }

    /// <summary>Lets the user type a path, starting from the current one.</summary>
    public void BeginTyping()
    {
        if (_browser is not { } browser)
        {
            return;
        }

        PathBox.Text = browser.Folder;
        Bar.IsVisible = false;
        PathBox.IsVisible = true;
        PathBox.Focus();
        PathBox.SelectAll();
    }

    /// <summary>Gives the focus to the current folder.</summary>
    public void FocusCurrent()
    {
        if (_parts.Count > 0)
        {
            _parts[^1].Part.Focus();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Rebuild(); // the widths need the styles of the window
    }

    private void OnBrowserChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RemoteBrowserViewModel.Crumbs))
        {
            Rebuild();
        }
    }

    // ---------------------------------------------------------------- the parts

    private void Rebuild()
    {
        var focused = Parts.IsKeyboardFocusWithin;
        _subFolders?.Cancel();
        Parts.Children.Clear();
        _parts.Clear();
        _hidden = 0;
        if (_browser is not { } browser || TopLevel.GetTopLevel(this) is null)
        {
            return;
        }

        var hiddenMenu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
        hiddenMenu.Opening += (_, _) => FillHiddenParts(hiddenMenu);
        _more = PartButton(new TextBlock { Text = "…" }, "Folders further up");
        _more.Flyout = hiddenMenu;
        Parts.Children.Add(_more);
        _moreWidth = WidthOf(_more);

        var crumbs = browser.Crumbs;
        for (var i = 0; i < crumbs.Count; i++)
        {
            var crumb = crumbs[i];
            var next = i + 1 < crumbs.Count ? crumbs[i + 1].Path : null;
            var part = PartButton(new TextBlock { Text = crumb.Name, MaxWidth = 220, TextTrimming = TextTrimming.CharacterEllipsis }, crumb.Name);
            ToolTip.SetTip(part, crumb.Path);
            AutomationProperties.SetHelpText(part, crumb.Path);
            part.Click += (_, _) => Open(crumb.Path);

            var arrow = PartButton(new PathIcon { Data = this.FindResource("ChevronRightIcon") as Geometry, Width = 9, Height = 9 }, $"Folders in {crumb.Name}");
            arrow.Padding = new Thickness(4, 3);
            var menu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedLeft };
            menu.Opening += (_, _) => FillSubFolders(menu, crumb.Path, next);
            menu.Closed += (_, _) => _subFolders?.Cancel();
            arrow.Flyout = menu;

            Parts.Children.Add(part);
            Parts.Children.Add(arrow);
            _parts.Add((part, arrow, WidthOf(part) + WidthOf(arrow)));
        }

        Fit();
        if (focused)
        {
            FocusCurrent();
        }
    }

    private static Button PartButton(Control content, string name)
    {
        var button = new Button { Content = content, Classes = { "subtle", "crumb" } };
        ToolTip.SetTip(button, name);
        AutomationProperties.SetName(button, name);
        return button;
    }

    private static double WidthOf(Control control)
    {
        control.Measure(Size.Infinity);
        return control.DesiredSize.Width;
    }

    /// <summary>Hides parts from the top down until the rest fits.</summary>
    private void Fit()
    {
        if (_more is null || Bar.Bounds.Width <= 0)
        {
            return;
        }

        _hidden = PathFit.HiddenParts([.. _parts.Select(p => p.Width)], _moreWidth, Bar.Bounds.Width - Bar.Padding.Left - Bar.Padding.Right - 2 - SpaceToClick);
        _more.IsVisible = _hidden > 0;
        for (var i = 0; i < _parts.Count; i++)
        {
            _parts[i].Part.IsVisible = _parts[i].Arrow.IsVisible = i >= _hidden;
        }
    }

    private void OnBarSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (e.WidthChanged)
        {
            Fit();
        }
    }

    private void Open(string folder) => _ = _browser?.OpenFolderAsync(folder);

    // ---------------------------------------------------------------- menus

    /// <summary>The parts behind "…", nearest first.</summary>
    private void FillHiddenParts(MenuFlyout menu)
    {
        menu.Items.Clear();
        for (var i = _hidden - 1; i >= 0; i--)
        {
            var crumb = _browser!.Crumbs[i];
            menu.Items.Add(FolderItem(crumb.Name, crumb.Path, current: false));
        }
    }

    /// <summary>Lists the sub-folders of <paramref name="folder"/>; <paramref name="next"/>, the part after it, is in bold.</summary>
    private async void FillSubFolders(MenuFlyout menu, string folder, string? next)
    {
        if (_browser is not { } browser)
        {
            return;
        }

        _subFolders?.Cancel();
        var cancellation = _subFolders = new CancellationTokenSource();
        Say("Reading the folder…");
        RemoteSubFolders result;
        try
        {
            result = await browser.ListSubFoldersAsync(folder, cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            return; // the menu closed, or another one opened
        }

        if (cancellation.IsCancellationRequested || !ReferenceEquals(_browser, browser))
        {
            return;
        }

        if (result.Error is not null || result.Folders.Count == 0)
        {
            Say(result.Error ?? "No sub-folders");
            return;
        }

        menu.Items.Clear();
        foreach (var entry in result.Folders.Take(MostMenuItems))
        {
            menu.Items.Add(FolderItem(entry.Name, entry.Path, entry.Path == next));
        }

        if (result.Folders.Count > MostMenuItems)
        {
            menu.Items.Add(Message(string.Create(CultureInfo.InvariantCulture, $"{result.Folders.Count - MostMenuItems:N0} more: open the folder to see them")));
        }

        void Say(string text)
        {
            menu.Items.Clear();
            menu.Items.Add(Message(text));
        }

        static MenuItem Message(string text) => new() { Header = new TextBlock { Text = text }, IsEnabled = false };
    }

    private MenuItem FolderItem(string name, string path, bool current)
    {
        // The name is a text block: in a plain header an underscore would mark an access key.
        var item = new MenuItem
        {
            Header = new TextBlock { Text = name, FontWeight = current ? FontWeight.SemiBold : FontWeight.Normal },
            Icon = new PathIcon { Data = this.FindResource("FolderIcon") as Geometry },
        };
        item.Click += (_, _) => Open(path);
        return item;
    }

    // ---------------------------------------------------------------- typing a path

    private void OnBarTapped(object? sender, TappedEventArgs e)
    {
        if (ReferenceEquals(e.Source, Bar) || ReferenceEquals(e.Source, Parts))
        {
            e.Handled = true;
            BeginTyping();
        }
    }

    private void EndTyping()
    {
        PathBox.IsVisible = false;
        Bar.IsVisible = true;
    }

    private void OnPathBoxLostFocus(object? sender, RoutedEventArgs e) => EndTyping();

    private void OnPathBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Escape))
        {
            return;
        }

        e.Handled = true; // neither the first button of the dialog nor out of it
        var typed = PathBox.Text;
        EndTyping();
        if (e.Key == Key.Enter && !string.IsNullOrWhiteSpace(typed))
        {
            Open(typed);
        }

        FocusCurrent();
    }
}
