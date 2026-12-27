using Avalonia;
using Avalonia.Media;
using LogLens.Core.Settings;

namespace LogLens.Desktop.Services;

/// <summary>
/// The fonts of the app. Inter comes from the app itself, so text looks the same on every PC and needs no installed font; characters Inter
/// doesn't have (Chinese, Japanese, emoji …) come from whichever installed font has them.
/// </summary>
internal static class AppFonts
{
    /// <summary>The Inter that comes with the app; the plain name would be the installed one.</summary>
    public const string Inter = "fonts:Inter#Inter";

    /// <summary>
    /// Log text is shown as written (DESIGN.md, the verbatim rule): with contextual alternates Inter draws <c>1920x1080</c> as 1920×1080 and
    /// <c>-></c> as →.
    /// </summary>
    public static FontFeatureCollection Verbatim { get; } = FontFeatureCollection.Parse("-calt");

    /// <summary>Digits of one width, so timestamps line up. They keep the alternates: those set the colons better, and there is nothing else to alter.</summary>
    public static FontFeatureCollection Tabular { get; } = FontFeatureCollection.Parse("+tnum");

    /// <summary>
    /// The log font the user picked (FR-P2): Inter comes from the app itself, any other name from the fonts installed on this computer, with
    /// Inter standing in when it is not installed.
    /// </summary>
    public static FontFamily TextFont(string? family)
    {
        var name = family?.Trim();
        var isName = !string.IsNullOrEmpty(name) && name.IndexOfAny(['#', '/', ':', '\\']) < 0; // anything else would be read as the address of a font file
        return isName && !string.Equals(name, AppSettings.DefaultFontFamily, StringComparison.OrdinalIgnoreCase)
            ? new FontFamily($"{name}, {Inter}")
            : FontFamily.Default;
    }

    /// <summary>The fonts to pick from: Inter first, then what is installed.</summary>
    public static IReadOnlyList<string> Installed()
        => [AppSettings.DefaultFontFamily, .. FontManager.Current.SystemFonts.Select(f => f.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name) && !string.Equals(name, AppSettings.DefaultFontFamily, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.CurrentCultureIgnoreCase)];

    /// <summary>Whether log text can be shown in <paramref name="family"/>; blank means the default font.</summary>
    public static bool IsAvailable(string? family)
        => string.IsNullOrWhiteSpace(family) || string.Equals(family.Trim(), AppSettings.DefaultFontFamily, StringComparison.OrdinalIgnoreCase)
            || FontManager.Current.SystemFonts.Any(f => string.Equals(f.Name, family.Trim(), StringComparison.OrdinalIgnoreCase));

    public static AppBuilder WithAppFonts(this AppBuilder builder)
        => builder.WithInterFont().With(new FontManagerOptions { DefaultFamilyName = Inter });
}
