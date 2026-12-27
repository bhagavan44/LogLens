using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using Avalonia.Styling;
using LogLens.Core.Collections;
using LogLens.Core.Models;

namespace LogLens.Desktop.Views;

/// <summary>
/// What the rows of the <see cref="LogGrid"/> are drawn with: the brushes of one theme, the log font and the metrics. The grid makes a new
/// one when any of them changes, so a row only compares references to know that it looks different.
/// </summary>
internal sealed class LogRowLook : IDisposable
{
    private readonly (IBrush? Fill, IBrush Text)[] _badges;
    private readonly IBrush?[] _tints;
    private readonly TextLayout?[] _badgeTexts;

    /// <param name="theme">Which values of the brushes in Themes/Colors.axaml: light or dark.</param>
    public LogRowLook(ThemeVariant theme, FontFamily font, GridMetrics metrics)
    {
        Metrics = metrics;
        Text = Brush("TextFillColorPrimaryBrush");
        SecondaryText = Brush("TextFillColorSecondaryBrush");
        Accent = Brush("AccentFillColorDefaultBrush");
        Hover = Wash(Text, 0.06);
        Selected = Wash(Accent, 0.30);
        HighlightFill = Brush("FindHighlightBrush");
        HighlightText = Brush("FindHighlightTextBrush");
        FocusPen = new ImmutablePen(Brush("ControlStrongStrokeColorDefaultBrush").ToImmutable());
        MarkPen = new ImmutablePen(SecondaryText.ToImmutable(), 1.5, lineCap: PenLineCap.Round);
        TextFace = new Typeface(font);

        var levels = Enum.GetValues<LogLevel>();
        _badges = new (IBrush?, IBrush)[levels.Length];
        _tints = new IBrush?[levels.Length];
        _badgeTexts = new TextLayout?[levels.Length];
        foreach (var level in levels)
        {
            // Unparsed lines have no badge, only a dash.
            _badges[(int)level] = level == LogLevel.Unparsed
                ? (null, Brush("LevelMarkUnknownBrush"))
                : (Brush($"LevelBadge{level}Brush"), Brush($"LevelBadge{level}TextBrush"));
            _tints[(int)level] = level is LogLevel.Warning or LogLevel.Error or LogLevel.Fatal ? Brush($"LogRow{level}TintBrush") : null;
        }

        // A copy, so that a row drawn with this look never changes under it; the grid listens for new resources.
        IBrush Brush(string key)
            => Application.Current!.TryGetResource(key, theme, out var value) && value is IBrush brush
                ? (IBrush)brush.ToImmutable()
                : throw new KeyNotFoundException($"There is no brush {key}.");

        static IBrush Wash(IBrush brush, double opacity)
            => new ImmutableSolidColorBrush(((ISolidColorBrush)brush).Color, brush.Opacity * opacity);
    }

    public GridMetrics Metrics { get; }

    public IBrush Text { get; }

    public IBrush SecondaryText { get; }

    public IBrush Accent { get; }

    public IBrush Hover { get; }

    public IBrush Selected { get; }

    public IBrush HighlightFill { get; }

    public IBrush HighlightText { get; }

    public IPen FocusPen { get; }

    public IPen MarkPen { get; }

    public Typeface TextFace { get; }

    /// <summary>The badge grows with the text but always fits a compact row.</summary>
    public double BadgeHeight => Math.Min(Math.Round(Metrics.FontSize * 1.5), Metrics.RowHeight - 2);

    /// <summary>The wash of a row that needs a second look (FR-G2); null for the other levels.</summary>
    public IBrush? Tint(LogLevel level) => _tints[(int)level];

    /// <summary>The fill of a level's badge; null when it has none.</summary>
    public IBrush? BadgeFill(LogLevel level) => _badges[(int)level].Fill;

    /// <summary>The text of a level's badge. There are only a few, so every row draws the same ones.</summary>
    public TextLayout BadgeText(LogLevel level)
    {
        var size = Math.Max(8, Metrics.FontSize - 1);
        return _badgeTexts[(int)level] ??= new TextLayout(
            LogText.LevelAbbreviation(level),
            new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold),
            size,
            _badges[(int)level].Text,
            letterSpacing: size * 0.04);
    }

    public void Dispose()
    {
        foreach (var text in _badgeTexts)
        {
            text?.Dispose();
        }

        Array.Clear(_badgeTexts);
    }
}
