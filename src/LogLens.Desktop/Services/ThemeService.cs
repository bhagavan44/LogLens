using Avalonia;
using Avalonia.Styling;
using LogLens.Core.Settings;

namespace LogLens.Desktop.Services;

/// <summary>Applies the theme the user picked (FR-P1) to every window, menu and dialog.</summary>
internal static class ThemeService
{
    public static ThemeVariant ToVariant(ThemePreference preference) => preference switch
    {
        ThemePreference.Light => ThemeVariant.Light,
        ThemePreference.Dark => ThemeVariant.Dark,
        _ => ThemeVariant.Default, // follow the system
    };

    public static void Apply(ThemePreference preference)
    {
        if (Application.Current is { } app)
        {
            app.RequestedThemeVariant = ToVariant(preference);
        }
    }
}
