using Avalonia.Controls;
using Avalonia.Controls.Documents;
using LogLens.Desktop.Services;
using LogLens.ViewModels;

namespace LogLens.Desktop.Views;

/// <summary>Asks what "Find all events containing" (FR-N4) looks for, and with how much context.</summary>
public sealed partial class FindAllDialog : AppDialog
{
    public FindAllDialog(string text, int contextEvents, bool merged)
    {
        InitializeComponent();
        TextElement.SetFontFeatures(InputBox, AppFonts.Verbatim); // text of the log as written
        InputBox.Text = text;
        InputBox.SelectAll();
        IsPrimaryEnabled = !string.IsNullOrWhiteSpace(text);
        ContextBox.Maximum = LogViewModel.MaxContextEvents;
        ContextBox.Value = contextEvents;
        HintText.Text = merged
            ? "This view merges several files, so the search covers all of them. Text is matched in any case, in messages and exceptions."
            : "Text is matched in any case, in messages and exceptions. Tip: select text in the detail pane first and it is filled in here.";
    }

    public string Text => InputBox.Text ?? string.Empty;

    public int ContextEvents => (int)(ContextBox.Value ?? 0);

    public bool ClearOtherFilters => ClearBox.IsChecked == true;

    private void OnInputChanged(object? sender, TextChangedEventArgs e) => IsPrimaryEnabled = !string.IsNullOrWhiteSpace(InputBox.Text);
}
