using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using LogLens.Core.Settings;

namespace LogLens.Desktop.Services;

/// <summary>Applies the theme the user picked (FR-P1) to every window, menu and dialog, with more contrast where the system asks for it (UX-6).</summary>
internal static class ThemeService
{
    /// <summary>Light with high contrast. What has no value of its own in Themes/Colors.axaml has the one of the light theme.</summary>
    public static ThemeVariant HighContrastLight { get; } = new(nameof(HighContrastLight), ThemeVariant.Light);

    /// <summary>Dark with high contrast.</summary>
    public static ThemeVariant HighContrastDark { get; } = new(nameof(HighContrastDark), ThemeVariant.Dark);

    public static bool IsHighContrast(ThemeVariant theme) => theme == HighContrastLight || theme == HighContrastDark;

    /// <param name="preference">What the user picked.</param>
    /// <param name="system">The colours the system reports.</param>
    public static ThemeVariant ToVariant(ThemePreference preference, PlatformColorValues? system)
    {
        var high = system is { ContrastPreference: ColorContrastPreference.High };
        return preference switch
        {
            ThemePreference.Light => high ? HighContrastLight : ThemeVariant.Light,
            ThemePreference.Dark => high ? HighContrastDark : ThemeVariant.Dark,
            _ when high => system!.ThemeVariant == PlatformThemeVariant.Dark ? HighContrastDark : HighContrastLight,
            _ => ThemeVariant.Default, // follow the system
        };
    }

    /// <summary>Black or white, whichever is easier to read on <paramref name="surface"/>. One of them always has more than 4.5:1.</summary>
    public static Color TextOn(Color surface)
    {
        var luminance = (0.2126 * Linear(surface.R)) + (0.7152 * Linear(surface.G)) + (0.0722 * Linear(surface.B));
        return luminance > 0.179 ? Colors.Black : Colors.White;

        static double Linear(byte channel)
        {
            var s = channel / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
    }

    public static void Apply(ThemePreference preference)
    {
        if (Application.Current is { } app)
        {
            app.RequestedThemeVariant = ToVariant(preference, app.PlatformSettings?.GetColorValues());
        }
    }
}
