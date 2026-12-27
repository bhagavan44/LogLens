using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using Avalonia.Styling;
using LogLens.Core.Collections;
using LogLens.Core.Models;
using LogLens.Desktop.Services;

namespace LogLens.Desktop.Views;

/// <summary>
/// The colours of what is in a row, which on the opaque selection of high contrast (UX-6) are all the one that reads there.
/// </summary>
/// <param name="BadgeOutline">Drawn around the level instead of a fill; null outside high contrast.</param>
internal sealed record LogRowInk(IBrush Text, IBrush SecondaryText, IBrush Bookmark, IPen Focus, IPen ExceptionMark, IPen? BadgeOutline);

/// <summary>
/// What the rows of the <see cref="LogGrid"/> are drawn with: the brushes of one theme, the log font and the metrics. The grid makes a new
/// one when any of them changes, so a row only compares references to know that it looks different.
/// </summary>
internal sealed class LogRowLook : IDisposable
{
    private readonly (IBrush? Fill, IBrush Text)[] _badges;
    private readonly IBrush?[] _tints;
    private readonly TextLayout?[] _badgeTexts;
    private readonly TextLayout?[] _selectedBadgeTexts;
    private readonly LogRowInk _ink;
    private readonly LogRowInk _selectedInk;

    /// <param name="theme">Which values of the brushes in Themes/Colors.axaml: light or dark.</param>
    public LogRowLook(ThemeVariant theme, FontFamily font, GridMetrics metrics)
    {
        Metrics = metrics;
        HighContrast = ThemeService.IsHighContrast(theme);
        var text = Brush("TextFillColorPrimaryBrush");
        var secondary = Brush("TextFillColorSecondaryBrush");
        var accent = Brush("AccentFillColorDefaultBrush");
        Hover = Wash(text, 0.06);
        Selected = Wash(accent, HighContrast ? 1 : 0.30);
        _ink = Ink(text, secondary, accent, Brush("ControlStrongStrokeColorDefaultBrush"));
        var onAccent = new ImmutableSolidColorBrush(ThemeService.TextOn(((ISolidColorBrush)accent).Color));
        _selectedInk = HighContrast ? Ink(onAccent, onAccent, onAccent, onAccent) : _ink;
        HighlightFill = Brush("FindHighlightBrush");
        HighlightText = Brush("FindHighlightTextBrush");
        TextFace = new Typeface(font);

        var levels = Enum.GetValues<LogLevel>();
        _badges = new (IBrush?, IBrush)[levels.Length];
        _tints = new IBrush?[levels.Length];
        _badgeTexts = new TextLayout?[levels.Length];
        _selectedBadgeTexts = new TextLayout?[levels.Length];
        foreach (var level in levels)
        {
            // Unparsed lines have no badge, only a dash.
            _badges[(int)level] = HighContrast ? (null, text)
                : level == LogLevel.Unparsed
                ? (null, Brush("LevelMarkUnknownBrush"))
                : (Brush($"LevelBadge{level}Brush"), Brush($"LevelBadge{level}TextBrush"));
            _tints[(int)level] = level is LogLevel.Warning or LogLevel.Error or LogLevel.Fatal ? Brush($"LogRow{level}TintBrush") : null;
        }

        // A copy, so that a row drawn with this look never changes under it; the grid listens for new resources.
        IBrush Brush(string key)
            => Application.Current!.TryGetResource(key, theme, out var value) && value is IBrush brush
                ? (IBrush)brush.ToImmutable()
                : throw new KeyNotFoundException($"There is no brush {key}.");

        LogRowInk Ink(IBrush text, IBrush secondary, IBrush bookmark, IBrush focus) => new(
            text,
            secondary,
            bookmark,
            new ImmutablePen(focus.ToImmutable()),
            new ImmutablePen(secondary.ToImmutable(), 1.5, lineCap: PenLineCap.Round),
            HighContrast ? new ImmutablePen(text.ToImmutable()) : null);

        static IBrush Wash(IBrush brush, double opacity)
            => new ImmutableSolidColorBrush(((ISolidColorBrush)brush).Color, brush.Opacity * opacity);
    }

    public GridMetrics Metrics { get; }

    /// <summary>Badges are outlines, and a selected row is opaque.</summary>
    public bool HighContrast { get; }

    public IBrush Hover { get; }

    public IBrush Selected { get; }

    public IBrush HighlightFill { get; }

    public IBrush HighlightText { get; }

    public Typeface TextFace { get; }

    /// <summary>The badge grows with the text but always fits a compact row.</summary>
    public double BadgeHeight => Math.Min(Math.Round(Metrics.FontSize * 1.5), Metrics.RowHeight - 2);

    public LogRowInk Ink(bool selected) => selected ? _selectedInk : _ink;

    /// <summary>The wash of a row that needs a second look (FR-G2); null for the other levels.</summary>
    public IBrush? Tint(LogLevel level) => _tints[(int)level];

    /// <summary>The fill of a level's badge; null when it has none.</summary>
    public IBrush? BadgeFill(LogLevel level) => _badges[(int)level].Fill;

    /// <summary>The text of a level's badge. There are only a few, so every row draws the same ones.</summary>
    public TextLayout BadgeText(LogLevel level, bool selected)
    {
        var onSelection = HighContrast && selected;
        var texts = onSelection ? _selectedBadgeTexts : _badgeTexts;
        var size = Math.Max(8, Metrics.FontSize - 1);
        return texts[(int)level] ??= new TextLayout(
            LogText.LevelAbbreviation(level),
            new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold),
            size,
            onSelection ? _selectedInk.Text : _badges[(int)level].Text,
            letterSpacing: size * 0.04);
    }

    public void Dispose()
    {
        foreach (var texts in (ReadOnlySpan<TextLayout?[]>)[_badgeTexts, _selectedBadgeTexts])
        {
            foreach (var text in texts)
            {
                text?.Dispose();
            }

            Array.Clear(texts);
        }
    }
}
