using Avalonia;
using Avalonia.Controls;
using LogLens.Core.Models;

namespace LogLens.Desktop.Views;

/// <summary>
/// The slim mark in the colour of a level (DESIGN.md, Level Stripe). Decorative: the level is always written beside it too (UX-5). Unparsed
/// lines have no colour.
/// </summary>
public sealed class LevelStripe : Border
{
    public static readonly StyledProperty<LogLevel> LevelProperty = AvaloniaProperty.Register<LevelStripe, LogLevel>(nameof(Level));

    private IDisposable? _colour;

    public LevelStripe()
    {
        CornerRadius = new CornerRadius(2);
        Width = 4;
        ApplyColour();
    }

    public LogLevel Level
    {
        get => GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LevelProperty)
        {
            ApplyColour();
        }
    }

    // Bound to the resource, so it follows the theme.
    private void ApplyColour()
    {
        _colour?.Dispose();
        _colour = Level == LogLevel.Unparsed ? null : Bind(BackgroundProperty, this.GetResourceObservable($"LevelMark{Level}Brush"));
    }
}
