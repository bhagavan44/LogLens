using Avalonia;
using Avalonia.Media;

namespace LogLens.Desktop.Services;

/// <summary>
/// The fonts of the app. Inter comes from the app itself, so text looks the same on every PC and needs no installed font; characters Inter
/// doesn't have (Chinese, Japanese, emoji …) come from whichever installed font has them.
/// </summary>
internal static class AppFonts
{
    /// <summary>The Inter that comes with the app; the plain name would be the installed one.</summary>
    public const string Inter = "fonts:Inter#Inter";

    public static AppBuilder WithAppFonts(this AppBuilder builder)
        => builder.WithInterFont().With(new FontManagerOptions { DefaultFamilyName = Inter });
}
