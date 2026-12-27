using System.Globalization;
using Avalonia.Controls;
using LogLens.Core.Export;
using LogLens.Infrastructure;

namespace LogLens.Desktop.Views;

/// <summary>
/// Export (FR-E1): which format, and the events shown in the list or just the selected rows. Save asks for a file; the dialog stays open while
/// it is written, with the progress, and Cancel stops that.
/// </summary>
public sealed partial class ExportDialog : AppDialog
{
    private static readonly ExportFormat[] Formats = [ExportFormat.Csv, ExportFormat.Json, ExportFormat.Html, ExportFormat.Text, ExportFormat.Markdown];

    private readonly CancellationTokenSource _closed = new();
    private readonly Func<ExportDialog, Task<string?>> _pickFile;
    private readonly Func<ExportDialog, string, IProgress<double>, CancellationToken, Task> _write;

    /// <param name="listedCount">How many events the list shows.</param>
    /// <param name="selectedCount">How many of them are selected.</param>
    /// <param name="initial">The format to offer first.</param>
    /// <param name="pickFile">Asks for the file to write; null when the user changed their mind. An <see cref="IOException"/> says why it can't.</param>
    /// <param name="write">Writes the file. An <see cref="OpenLogException"/> leaves the dialog open for another name.</param>
    public ExportDialog(
        int listedCount,
        int selectedCount,
        ExportFormat initial,
        Func<ExportDialog, Task<string?>> pickFile,
        Func<ExportDialog, string, IProgress<double>, CancellationToken, Task> write)
    {
        _pickFile = pickFile;
        _write = write;
        InitializeComponent();
        FormatBox.ItemsSource = Formats.Select(LogExporter.DisplayName).ToList();
        FormatBox.SelectedIndex = Math.Max(0, Array.IndexOf(Formats, initial));
        ListedRadio.Content = string.Create(CultureInfo.InvariantCulture, $"All events in the list ({listedCount:N0})");
        SelectedRadio.Content = string.Create(CultureInfo.InvariantCulture, $"Only the selected rows ({selectedCount:N0})");
        SelectedRadio.IsEnabled = selectedCount >= 1;
        IsPrimaryEnabled = listedCount > 0;
    }

    public ExportFormat Format => Formats[Math.Max(0, FormatBox.SelectedIndex)];

    public bool SelectionOnly => SelectedRadio.IsChecked == true;

    protected override async Task<bool> OnAcceptAsync(DialogResult result)
    {
        Options.IsEnabled = false;
        try
        {
            if (await _pickFile(this) is not { } path || _closed.IsCancellationRequested)
            {
                return false;
            }

            ProgressText.Text = $"Writing {Path.GetFileName(path)}…";
            Progress.Value = 0;
            ProgressPanel.IsVisible = true;
            await _write(this, path, new Progress<double>(done => Progress.Value = done), _closed.Token);
            return true;
        }
        catch (OperationCanceledException) when (_closed.IsCancellationRequested)
        {
            return false;
        }
        catch (IOException ex)
        {
            Error = ex.Message;
            return false;
        }
        finally
        {
            Options.IsEnabled = true;
            ProgressPanel.IsVisible = false;
        }
    }

    protected internal override void OnClosed() => _closed.Cancel();

    private void OnFormatChanged(object? sender, SelectionChangedEventArgs e) => FormatHint.Text = Format switch
    {
        ExportFormat.Csv => "Opens in Excel. Text that starts with = + - or @ gets a leading ' so a spreadsheet never runs it as a formula.",
        ExportFormat.Json => "One JSON object per line with @t (time), @l (level), @m (message) and @x (exception).",
        ExportFormat.Html => "A single self-contained page with coloured levels. Nothing is loaded from the internet.",
        ExportFormat.Text => "The original lines exactly as they are in the log file.",
        _ => "A table you can paste into a ticket or chat.",
    };
}
