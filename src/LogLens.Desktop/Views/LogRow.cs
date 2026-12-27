using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;
using LogLens.Core.Collections;
using LogLens.Core.Models;
using LogLens.Desktop.Services;

namespace LogLens.Desktop.Views;

/// <summary>
/// One visible row of the <see cref="LogGrid"/>. Rows are pooled and re-bound while scrolling, and each draws itself: with no control per
/// cell a step of the wheel costs the layout of the new texts and nothing else.
/// </summary>
internal sealed class LogRow : Control
{
    // A stack trace: lines, the later ones indented. Drawn on a 16 by 16 grid.
    private static readonly Geometry ExceptionMark = Geometry.Parse("M2.5,4 H13.5 M5,8 H13.5 M5,12 H11");

    private readonly Cell _time = new();
    private readonly Cell _context = new();
    private readonly Cell _message = new();
    private readonly Cell _source = new();
    private LogRowLook? _look;
    private bool _selected;
    private bool _active;

    public LogRow(LogGrid owner)
    {
        Owner = owner;
        IsHitTestVisible = false; // the grid works out which row the pointer is on
    }

    /// <summary>The grid this row belongs to.</summary>
    internal LogGrid Owner { get; }

    /// <summary>Which row of the list this visual currently shows; -1 when unused.</summary>
    internal int Index { get; private set; } = -1;

    /// <summary>The event in the row; null when unused.</summary>
    internal LogEvent? Event { get; private set; }

    internal bool IsBookmarked { get; private set; }

    internal string? SourceText { get; private set; }

    internal string? ContextText { get; private set; }

    /// <summary>What the Time cell shows.</summary>
    internal string TimeText => _time.Text;

    /// <summary>What the Message cell shows, before it is trimmed to the width.</summary>
    internal string MessageText => _message.Text;

    /// <summary>The row has no event to show: the list is shorter than the grid is high.</summary>
    internal void Clear()
    {
        Index = -1;
        Event = null;
        IsHovered = false;
        IsVisible = false;
        foreach (var cell in (ReadOnlySpan<Cell>)[_time, _context, _message, _source])
        {
            cell.Reset();
        }
    }

    internal void Bind(
        int index,
        LogEvent e,
        LogRowLook look,
        string time,
        bool selected,
        bool active,
        bool bookmarked,
        Func<string, IReadOnlyList<(int Start, int Length)>>? highlighter)
    {
        var otherEvent = !ReferenceEquals(Event, e) || Index != index;
        Index = index;
        Event = e;
        IsVisible = true;
        IsBookmarked = bookmarked;
        _look = look;
        _selected = selected;
        _active = active;

        // More text than the narrowest letters can fit in the row is not laid out.
        var metrics = look.Metrics;
        var most = 64 + (int)(Math.Max(0, Owner.RowsWidth) * metrics.MessageLines / (metrics.FontSize * 0.2));
        var message = LogText.FirstLine(e.Message, most);
        SourceText = metrics.SourceColumnWidth > 0 && e.SourceFile is { } file ? Path.GetFileName(file) : null;
        ContextText = metrics.ContextColumnWidth > 0 ? e.SourceContext : null;
        _time.Set(time);
        _message.Set(LogText.Printable(message), highlighter?.Invoke(message));
        _source.Set(OneLine(SourceText));
        _context.Set(OneLine(ContextText));
        InvalidateVisual();

        if (otherEvent && ControlAutomationPeer.FromElement(this) is { } peer)
        {
            peer.RaisePropertyChangedEvent(AutomationElementIdentifiers.NameProperty, null, peer.GetName());
        }

        string OneLine(string? text) => text is null ? string.Empty : LogText.Printable(LogText.FirstLine(text, most));
    }

    /// <summary>The mouse is over the row.</summary>
    internal bool IsHovered
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                InvalidateVisual();
            }
        }
    }

    /// <summary>What a screen reader says for the row.</summary>
    internal string AccessibleName => Event is { } e ? LogText.RowName(e, Owner.TimeDisplay, IsBookmarked, ContextText, SourceText) : string.Empty;

    protected override AutomationPeer OnCreateAutomationPeer() => new LogRowAutomationPeer(this);

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        foreach (var cell in (ReadOnlySpan<Cell>)[_time, _context, _message, _source])
        {
            cell.DisposeLayout(); // laid out again if the row comes back
        }
    }

    public override void Render(DrawingContext context)
    {
        if (Event is not { } e || _look is not { } look)
        {
            return;
        }

        var bounds = new Rect(Bounds.Size);
        var columns = GridColumns.For(look.Metrics, bounds.Width);
        var ink = look.Ink(_selected);

        // One wash at most says what level a row has; a selected row has the selection's instead.
        if (_selected)
        {
            context.FillRectangle(look.Selected, bounds);
        }
        else
        {
            if (look.Tint(e.Level) is { } tint)
            {
                context.FillRectangle(tint, bounds);
            }

            if (IsHovered)
            {
                context.FillRectangle(look.Hover, bounds);
            }
        }

        // The time is the key to the row, not its content: secondary text lets the message lead.
        _time.Draw(context, look, columns.Time, bounds.Height, ink.SecondaryText, AppFonts.Tabular);
        DrawBadge(context, look, _selected, e.Level, columns.Level, bounds.Height);
        if (e.Exception is not null)
        {
            DrawExceptionMark(context, look, ink, columns.Mark, bounds.Height);
        }

        _context.Draw(context, look, columns.Context, bounds.Height, ink.SecondaryText, AppFonts.Verbatim);
        _message.Draw(context, look, columns.Message, bounds.Height, ink.Text, AppFonts.Verbatim, look.Metrics.MessageLines);
        _source.Draw(context, look, columns.Source, bounds.Height, ink.SecondaryText, AppFonts.Verbatim);

        // FR-N1: a bookmarked event; also said in the row's accessible name.
        if (IsBookmarked)
        {
            context.FillRectangle(ink.Bookmark, new Rect(0, 0, 4, bounds.Height));
        }

        if (_active)
        {
            context.DrawRectangle(null, ink.Focus, bounds.Deflate(0.5), 3, 3);
        }
    }

    private static void DrawBadge(DrawingContext context, LogRowLook look, bool selected, LogLevel level, GridCell cell, double height)
    {
        if (!cell.IsVisible)
        {
            return;
        }

        var badge = new Rect(cell.X, (height - look.BadgeHeight) / 2, cell.Width, look.BadgeHeight);
        if (look.BadgeFill(level) is { } fill)
        {
            context.DrawRectangle(fill, null, badge, 3, 3);
        }
        else if (level != LogLevel.Unparsed && look.Ink(selected).BadgeOutline is { } outline)
        {
            context.DrawRectangle(null, outline, badge.Deflate(0.5), 3, 3);
        }

        var text = look.BadgeText(level, selected);
        using (context.PushClip(badge))
        {
            text.Draw(context, new Point(badge.X + ((badge.Width - text.Width) / 2), (height - text.Height) / 2));
        }
    }

    // Neutral: severity is the badge's job, so no colour.
    private static void DrawExceptionMark(DrawingContext context, LogRowLook look, LogRowInk ink, GridCell cell, double height)
    {
        var size = Math.Min(look.Metrics.FontSize, cell.Width);
        var place = Matrix.CreateScale(size / 16, size / 16) * Matrix.CreateTranslation(cell.X + ((cell.Width - size) / 2), (height - size) / 2);
        using (context.PushTransform(place))
        {
            context.DrawGeometry(null, ink.ExceptionMark, ExceptionMark);
        }
    }

    /// <summary>The text of one column. It is laid out when it is first drawn and kept until the text, the width or the look changes.</summary>
    private sealed class Cell
    {
        private IReadOnlyList<(int Start, int Length)>? _highlights;
        private TextLayout? _layout;
        private LogRowLook? _look;
        private IBrush? _brush;
        private double _width;

        public string Text { get; private set; } = string.Empty;

        public void Set(string text, IReadOnlyList<(int Start, int Length)>? highlights = null)
        {
            highlights = highlights is { Count: > 0 } ? highlights : null;
            if (Text == text && (_highlights ?? []).SequenceEqual(highlights ?? []))
            {
                return;
            }

            DisposeLayout();
            Text = text;
            _highlights = highlights;
        }

        public void Reset() => Set(string.Empty);

        public void DisposeLayout()
        {
            _layout?.Dispose();
            _layout = null;
        }

        public void Draw(DrawingContext context, LogRowLook look, GridCell cell, double height, IBrush brush, FontFeatureCollection features, int lines = 1)
        {
            if (cell.Width < 1 || Text.Length == 0)
            {
                return;
            }

            if (_layout is null || !ReferenceEquals(_look, look) || !ReferenceEquals(_brush, brush) || !_width.Equals(cell.Width))
            {
                DisposeLayout();
                _look = look;
                _brush = brush;
                _width = cell.Width;
                _layout = new TextLayout(
                    Text,
                    look.TextFace,
                    look.Metrics.FontSize,
                    brush,
                    textWrapping: lines > 1 ? TextWrapping.Wrap : TextWrapping.NoWrap,
                    textTrimming: TextTrimming.CharacterEllipsis,
                    maxWidth: cell.Width,
                    lineHeight: look.Metrics.TextLineHeight,
                    maxLines: lines,
                    fontFeatures: features,
                    textStyleOverrides: Highlights(look, features));
            }

            // Italics and letters of other scripts may reach a little outside their box; never into the next column or row.
            using (context.PushClip(new Rect(cell.X, 0, cell.Width, height)))
            {
                _layout.Draw(context, new Point(cell.X, (height - _layout.Height) / 2));
            }
        }

        private List<ValueSpan<TextRunProperties>>? Highlights(LogRowLook look, FontFeatureCollection features)
        {
            if (_highlights is null)
            {
                return null;
            }

            var style = new GenericTextRunProperties(
                look.TextFace,
                look.Metrics.FontSize,
                foregroundBrush: look.HighlightText,
                backgroundBrush: look.HighlightFill,
                fontFeatures: features);
            return _highlights.Select(h => new ValueSpan<TextRunProperties>(h.Start, h.Length, style)).ToList();
        }
    }
}
