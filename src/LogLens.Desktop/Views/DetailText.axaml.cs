using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using LogLens.Core.Models;

namespace LogLens.Desktop.Views;

/// <summary>
/// A text of the active event, to read and select from: the message, the exception or the raw text. Of a very long one only the start shows
/// until the user asks for the rest, because laying out a megabyte holds up the window.
/// </summary>
public sealed partial class DetailText : UserControl
{
    /// <summary>Longer than nearly every stack trace, and short enough to lay out while the arrow keys run through the list.</summary>
    internal const int MaxStartLength = 50_000;

    public static readonly StyledProperty<string> TextProperty = AvaloniaProperty.Register<DetailText, string>(nameof(Text), string.Empty);

    /// <summary>What a screen reader calls the text box.</summary>
    public static readonly StyledProperty<string> LabelProperty = AvaloniaProperty.Register<DetailText, string>(nameof(Label), string.Empty);

    public DetailText()
    {
        InitializeComponent();
        Box.AddHandler(RequestBringIntoViewEvent, OnBoxBringIntoView);
        Box.PropertyChanged += (_, e) =>
        {
            if ((e.Property == TextBox.SelectionStartProperty || e.Property == TextBox.SelectionEndProperty) && Box.SelectionStart != Box.SelectionEnd)
            {
                Selected?.Invoke(this, EventArgs.Empty);
            }
        };
    }

    public string Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    /// <summary>Text was selected here.</summary>
    public event EventHandler? Selected;

    public string SelectedText => IsEffectivelyVisible ? Box.SelectedText : string.Empty;

    public void ClearSelection() => Box.ClearSelection();

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TextProperty)
        {
            ShowStart();
        }
        else if (change.Property == LabelProperty)
        {
            AutomationProperties.SetName(Box, Label);
        }
    }

    private void ShowStart()
    {
        var start = LogText.Start(Text, MaxStartLength);
        Box.Text = start;
        ShowAllButton.IsVisible = start.Length < Text.Length;
        ShowAllButton.Content = string.Create(CultureInfo.InvariantCulture, $"Show all {Text.Length:N0} characters");
    }

    private void OnShowAllClick(object? sender, RoutedEventArgs e)
    {
        Box.Text = Text;
        Box.Focus(); // the button goes away
        ShowAllButton.IsVisible = false;
    }

    // Clicking into a tall text box must not scroll the view to the box's top: the text being picked would move away under the pointer.
    // Only that request is dropped; following the caret, and tabbing to a box, scroll as usual.
    private void OnBoxBringIntoView(object? sender, RequestBringIntoViewEventArgs e)
    {
        if (ReferenceEquals(e.TargetObject, Box) && !Box.Classes.Contains(":focus-visible"))
        {
            e.Handled = true;
        }
    }
}
