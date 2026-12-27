using Avalonia.Controls;

namespace LogLens.Desktop.Views;

internal static class TextBoxSelection
{
    /// <summary>
    /// Selects the text with the cursor at its end. <see cref="TextBox.SelectAll"/> leaves the cursor where it was, and End then goes to the
    /// start of the text when it was at the end already.
    /// </summary>
    public static void SelectToStart(this TextBox box)
    {
        var length = box.Text?.Length ?? 0;
        box.CaretIndex = length;
        box.SelectionStart = length;
        box.SelectionEnd = 0;
    }
}
