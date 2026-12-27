using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>The active event in the detail pane (FR-D1 … FR-D5): header, message, exception, properties and raw text.</summary>
public sealed partial class EventDetails : UserControl
{
    private readonly MenuFlyout _propertyMenu = new();
    private PropertyRow? _menuRow;

    public EventDetails()
    {
        InitializeComponent();
        foreach (var text in Texts)
        {
            text.Selected += OnTextSelected;
        }

        AddPropertyItem("Filter to this value", "FilterIcon", row => ViewModel.FilterToProperty(row, exclude: false));
        AddPropertyItem("Exclude this value", "CloseIcon", row => ViewModel.FilterToProperty(row, exclude: true));
        _propertyMenu.Items.Add(new Separator());
        AddPropertyItem("Copy value", "CopyIcon", row => CopyRequested?.Invoke(this, row.ValueText));
    }

    /// <summary>Text for the clipboard: an exception or the value of a property.</summary>
    public event EventHandler<string>? CopyRequested;

    /// <summary>What is selected in the message, the exception or the raw text; only one of them has a selection at a time.</summary>
    public string SelectedText => Texts.Select(text => text.SelectedText).FirstOrDefault(selected => selected.Length > 0) ?? string.Empty;

    private DetailText[] Texts => [MessageText, ExceptionText, RawText];

    private LogViewModel ViewModel => (LogViewModel)DataContext!;

    /// <summary>The message is in the log font, the other texts in the code font, all in the size of the rows (FR-P2).</summary>
    public void SetTextFont(FontFamily family, double size)
    {
        MessageText.FontFamily = family;
        MessageText.FontSize = ExceptionText.FontSize = RawText.FontSize = size;
    }

    /// <summary>Another event is shown: back to the top, with nothing selected.</summary>
    public void Reset()
    {
        Scroller.Offset = default;
        foreach (var text in Texts)
        {
            text.ClearSelection();
        }
    }

    private void OnTextSelected(object? sender, EventArgs e)
    {
        foreach (var other in Texts.Where(text => !ReferenceEquals(text, sender)))
        {
            other.ClearSelection();
        }
    }

    private void AddPropertyItem(string text, string icon, Action<PropertyRow> action)
    {
        var item = new MenuItem { Header = text, Icon = new PathIcon { Data = (Geometry)Application.Current!.FindResource(icon)! } };
        item.Click += (_, _) =>
        {
            if (_menuRow is { } row)
            {
                action(row);
            }
        };
        _propertyMenu.Items.Add(item);
    }

    private void OnCopyExceptionClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedEvent?.Exception is { } exception)
        {
            CopyRequested?.Invoke(this, exception);
        }
    }

    private void OnFilterClick(object? sender, RoutedEventArgs e) => FilterTo(sender, exclude: false);

    private void OnExcludeClick(object? sender, RoutedEventArgs e) => FilterTo(sender, exclude: true);

    private void FilterTo(object? sender, bool exclude)
    {
        if (sender is Control { DataContext: PropertyRow row })
        {
            ViewModel.FilterToProperty(row, exclude);
        }
    }

    // At the pointer, or at the row that has the focus for the menu key.
    private void OnPropertyMenuRequested(object? sender, ContextRequestedEventArgs e)
    {
        if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not { DataContext: PropertyRow row } line)
        {
            return;
        }

        _menuRow = row;
        _propertyMenu.ShowAt(line, showAtPointer: e.TryGetPosition(line, out _));
        e.Handled = true;
    }
}
