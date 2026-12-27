using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace LogLens.Desktop.Views;

/// <summary>Asks for the name to save the current filter under (FR-S7).</summary>
public sealed partial class SaveFilterForm : UserControl
{
    public SaveFilterForm() => InitializeComponent();

    /// <summary>Save was chosen; carries the name.</summary>
    public event EventHandler<string>? Saved;

    public event EventHandler? Canceled;

    public void Reset() => NameBox.Clear();

    public void FocusName() => NameBox.Focus();

    private void OnNameChanged(object? sender, TextChangedEventArgs e) => SaveButton.IsEnabled = !string.IsNullOrWhiteSpace(NameBox.Text);

    private void OnNameKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Save();
            e.Handled = true;
        }
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e) => Save();

    private void Save()
    {
        if (!string.IsNullOrWhiteSpace(NameBox.Text))
        {
            Saved?.Invoke(this, NameBox.Text);
        }
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Canceled?.Invoke(this, EventArgs.Empty);
}
