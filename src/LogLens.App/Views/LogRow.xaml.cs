using LogLens.Core.Collections;
using LogLens.Core.Models;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace LogLens.App.Views;

/// <summary>One visible row of the <see cref="LogGrid"/>. Rows are pooled and re-bound while scrolling.</summary>
public sealed partial class LogRow : UserControl
{
    // Find-bar matches: black on yellow is 17:1 and reads the same in light and dark themes.
    private static readonly Brush HighlightBackground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0xFF, 0xD6, 0x0A));
    private static readonly Brush HighlightForeground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x14, 0x14, 0x14));

    private bool _selected;
    private bool _onHighlight;
    private GridMetrics? _metrics;
    private FontFamily? _font;

    public LogRow()
    {
        InitializeComponent();

        // Inter is proportional: tabular numerals keep the timestamps lined up in a column.
        Typography.SetNumeralAlignment(TimeText, FontNumeralAlignment.Tabular);

        // The text of an event is evidence: Inter's contextual alternates would draw "1920x1080" as "1920×1080" and "->" as "→". The time cell
        // keeps them, because all it has is digits and colons, and the colon sits better between digits.
        foreach (var text in new[] { ContextText, MessageText, SourceText })
        {
            Typography.SetContextualAlternates(text, false);
        }

        SetFont(LogFormat.DefaultTextFont);
        Apply(GridMetrics.Default);
    }

    /// <summary>The font of the log text (FR-P2).</summary>
    public void SetFont(FontFamily font)
    {
        if (ReferenceEquals(_font, font))
        {
            return;
        }

        _font = font;
        foreach (var text in new[] { TimeText, ContextText, MessageText, SourceText })
        {
            text.FontFamily = font;
        }
    }

    /// <summary>
    /// Takes the row height, the column widths (a hidden column is 0 wide, FR-G1) and the number of message lines (FR-G6) from
    /// <paramref name="metrics"/>. They must match the header in LogView.xaml.
    /// </summary>
    public void Apply(GridMetrics metrics)
    {
        if (_metrics == metrics)
        {
            return;
        }

        _metrics = metrics;
        RowRoot.Height = metrics.RowHeight;
        foreach (var text in new[] { TimeText, ContextText, MessageText, SourceText })
        {
            text.FontSize = metrics.FontSize;
        }

        // The badge grows with the text but always fits a compact row.
        LevelText.FontSize = Math.Max(8, metrics.FontSize - 1);
        LevelBadge.Height = Math.Min(Math.Round(metrics.FontSize * 1.5), metrics.RowHeight - 2);
        ExceptionIcon.Width = ExceptionIcon.Height = Math.Min(metrics.FontSize, 16); // the marker's column is 16 wide
        TimeColumn.Width = new GridLength(metrics.TimeColumnWidth);
        LevelColumn.Width = new GridLength(metrics.LevelColumnWidth);
        SourceColumn.Width = new GridLength(metrics.SourceColumnWidth);
        ContextColumn.Width = new GridLength(metrics.ContextColumnWidth);

        // A zero-width cell can still show a glyph or two through the column spacing, so hidden cells are collapsed too.
        TimeText.Visibility = metrics.TimeColumnWidth > 0 ? Visibility.Visible : Visibility.Collapsed;
        LevelBadge.Visibility = metrics.LevelColumnWidth > 0 ? Visibility.Visible : Visibility.Collapsed;
        SourceText.Visibility = metrics.SourceColumnWidth > 0 ? Visibility.Visible : Visibility.Collapsed;
        ContextText.Visibility = metrics.ContextColumnWidth > 0 ? Visibility.Visible : Visibility.Collapsed;

        // With wrapping on, a message may use several lines (the row is that much taller) and ends in an ellipsis after them.
        MessageText.TextWrapping = metrics.MessageLines > 1 ? TextWrapping.Wrap : TextWrapping.NoWrap;
        MessageText.MaxLines = metrics.MessageLines;
    }

    /// <summary>The grid this row belongs to (for UI Automation).</summary>
    internal LogGrid? Owner { get; set; }

    /// <summary>Which row of the list this visual currently shows; -1 when unused.</summary>
    internal int Index { get; set; } = -1;

    protected override AutomationPeer OnCreateAutomationPeer() => new LogRowAutomationPeer(this);

    public void Bind(
        LogEvent e,
        bool selected,
        bool active,
        Func<string, IReadOnlyList<(int Start, int Length)>>? highlighter,
        bool bookmarked,
        LogEvent? timeReference,
        TimeColumnMode timeMode,
        TimeDisplay timeDisplay,
        TimeDisplay cellTimeDisplay)
    {
        var time = timeDisplay.Time(e); // screen readers always get the whole timestamp
        var message = LogText.FirstLine(e.Message);

        // FR-G5: the cell shows the timestamp in the chosen zone and format, or the time since the row before it in time or the selected event.
        TimeText.Text = cellTimeDisplay.TimeCell(e, timeReference, timeMode);
        LevelText.Text = LogText.LevelAbbreviation(e.Level);
        if (LogFormat.IsHighContrast)
        {
            LevelBadge.Background = null;
            LevelBadge.BorderThickness = new Thickness(e.Level == LogLevel.Unparsed ? 0 : 1);
            LevelText.ClearValue(TextBlock.ForegroundProperty); // the system text colour
        }
        else
        {
            LevelBadge.Background = LogFormat.BadgeBackground(e.Level);
            LevelBadge.BorderThickness = default;
            LevelText.Foreground = LogFormat.BadgeForeground(e.Level);
        }

        MessageText.Text = message;
        ApplyHighlights(message, highlighter);
        ExceptionIcon.Visibility = e.Exception is null ? Visibility.Collapsed : Visibility.Visible;
        BookmarkMark.Visibility = bookmarked ? Visibility.Visible : Visibility.Collapsed;

        var source = _metrics is { SourceColumnWidth: > 0 } && e.SourceFile is { } file ? Path.GetFileName(file) : null;
        SourceText.Text = source ?? string.Empty;
        var context = _metrics is { ContextColumnWidth: > 0 } ? e.SourceContext : null;
        ContextText.Text = context ?? string.Empty;

        _selected = selected;
        WarningTint.Visibility = !selected && e.Level == LogLevel.Warning ? Visibility.Visible : Visibility.Collapsed;
        ErrorTint.Visibility = !selected && e.Level == LogLevel.Error ? Visibility.Visible : Visibility.Collapsed;
        FatalTint.Visibility = !selected && e.Level == LogLevel.Fatal ? Visibility.Visible : Visibility.Collapsed;
        var onHighlight = selected && LogFormat.IsHighContrast;
        SelectedBg.Visibility = selected && !onHighlight ? Visibility.Visible : Visibility.Collapsed;
        ShowHighContrastSelection(onHighlight);
        HoverBg.Visibility = Visibility.Collapsed;
        FocusRect.Visibility = active ? Visibility.Visible : Visibility.Collapsed;

        // Screen readers get the level spelled out (UX-5: never colour alone, and "ERR" reads poorly).
        AutomationProperties.SetName(
            this,
            $"{(bookmarked ? "Bookmarked, " : string.Empty)}{LogText.LevelName(e.Level)}, {time}, {message}{(e.Exception is null ? string.Empty : ", has exception")}{(context is null ? string.Empty : ", in " + context)}{(source is null ? string.Empty : ", from " + source)}");
    }

    /// <summary>
    /// High contrast (UX-6): a selected row is the system Highlight colour, opaque, with HighlightText on everything in it. That is the pair
    /// Windows keeps readable in every high-contrast theme; the accent wash used in the light and dark themes is not, and an accent mark
    /// (the bookmark bar) would vanish on a Highlight fill. Rows are pooled, so the cells are put back when the row is bound to something else.
    /// </summary>
    private void ShowHighContrastSelection(bool on)
    {
        SelectedHighContrastBg.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (on)
        {
            var text = HighlightTextSwatch.Background;
            TimeText.Foreground = text;
            ContextText.Foreground = text;
            MessageText.Foreground = text;
            SourceText.Foreground = text;
            LevelText.Foreground = text;
            ExceptionMark.Stroke = text;
            LevelBadge.BorderBrush = text;
            BookmarkMark.Background = text;
            FocusRect.BorderBrush = text;
            _onHighlight = true;
        }
        else if (_onHighlight)
        {
            // Back to the styles' theme brushes. The level text is not touched: Bind sets it for every row, in both modes.
            TimeText.ClearValue(TextBlock.ForegroundProperty);
            ContextText.ClearValue(TextBlock.ForegroundProperty);
            MessageText.ClearValue(TextBlock.ForegroundProperty);
            SourceText.ClearValue(TextBlock.ForegroundProperty);
            ExceptionMark.ClearValue(Microsoft.UI.Xaml.Shapes.Shape.StrokeProperty);
            LevelBadge.ClearValue(Border.BorderBrushProperty);
            BookmarkMark.ClearValue(Border.BackgroundProperty);
            FocusRect.ClearValue(Border.BorderBrushProperty);
            _onHighlight = false;
        }
    }

    private void ApplyHighlights(string text, Func<string, IReadOnlyList<(int Start, int Length)>>? highlighter)
    {
        MessageText.TextHighlighters.Clear();
        var ranges = highlighter?.Invoke(text);
        if (ranges is null || ranges.Count == 0)
        {
            return;
        }

        var highlight = new TextHighlighter { Background = HighlightBackground, Foreground = HighlightForeground };
        foreach (var (start, length) in ranges)
        {
            highlight.Ranges.Add(new TextRange { StartIndex = start, Length = length });
        }

        MessageText.TextHighlighters.Add(highlight);
    }

    private void OnPointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (!_selected)
        {
            HoverBg.Visibility = Visibility.Visible;
        }
    }

    private void OnPointerExited(object sender, PointerRoutedEventArgs e) => HoverBg.Visibility = Visibility.Collapsed;
}
