using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using LogLens.Core.Models;
using LogLens.Core.Settings;
using LogLens.Desktop.Services;

namespace LogLens.Desktop.Tests;

/// <summary>The colours and fonts of DESIGN.md.</summary>
public sealed class ThemeTests
{
    [AvaloniaFact]
    public void Every_colour_has_a_value_in_light_and_dark()
    {
        var themes = ColorsFile().ThemeDictionaries;
        var light = ((ResourceDictionary)themes[ThemeVariant.Light]).Keys.Cast<string>().Order();
        var dark = ((ResourceDictionary)themes[ThemeVariant.Dark]).Keys.Cast<string>().Order();

        Assert.NotEmpty(light);
        Assert.Equal(light, dark);
    }

    [AvaloniaFact]
    public void High_contrast_replaces_the_same_colours_in_light_and_dark()
    {
        var themes = ColorsFile().ThemeDictionaries;
        var light = (ResourceDictionary)themes[ThemeService.HighContrastLight];
        Assert.Equal(light.Keys.Cast<string>().Order(), ((ResourceDictionary)themes[ThemeService.HighContrastDark]).Keys.Cast<string>().Order());

        foreach (var theme in new[] { ThemeService.HighContrastLight, ThemeService.HighContrastDark })
        {
            var surface = ColorOf("SolidBackgroundFillColorBaseBrush", theme);
            Assert.Equal(21, Contrast(ColorOf("TextFillColorSecondaryBrush", theme), surface), 1);
            Assert.Equal(21, Contrast(ColorOf("LevelMarkWarningBrush", theme), surface), 1);
            Assert.Equal(ColorOf("SmokeFillColorDefaultBrush", theme.InheritVariant!), ColorOf("SmokeFillColorDefaultBrush", theme));
        }
    }

    [Theory]
    [InlineData(ThemePreference.System, false, false, "Default")]
    [InlineData(ThemePreference.System, true, false, "HighContrastLight")]
    [InlineData(ThemePreference.System, true, true, "HighContrastDark")]
    [InlineData(ThemePreference.Light, true, true, "HighContrastLight")]
    [InlineData(ThemePreference.Dark, true, false, "HighContrastDark")]
    [InlineData(ThemePreference.Dark, false, false, "Dark")]
    public void The_contrast_of_the_system_goes_with_the_chosen_theme(ThemePreference preference, bool highContrast, bool dark, string expected)
    {
        var system = new PlatformColorValues
        {
            ThemeVariant = dark ? PlatformThemeVariant.Dark : PlatformThemeVariant.Light,
            ContrastPreference = highContrast ? ColorContrastPreference.High : ColorContrastPreference.NoPreference,
        };
        Assert.Equal(expected, ThemeService.ToVariant(preference, system).Key);
    }

    [Fact]
    public void Text_on_any_accent_colour_can_be_read()
    {
        for (var i = 0; i < 4096; i++)
        {
            var surface = Color.FromRgb((byte)((i & 15) * 17), (byte)(((i >> 4) & 15) * 17), (byte)((i >> 8) * 17));
            Assert.True(Contrast(ThemeService.TextOn(surface), surface) >= 4.5, surface.ToString());
        }
    }

    [AvaloniaFact]
    public void Colours_have_enough_contrast()
    {
        foreach (var level in Enum.GetValues<LogLevel>().Where(l => l != LogLevel.Unparsed))
        {
            var badge = ColorOf($"LevelBadge{level}Brush", ThemeVariant.Light);
            Assert.True(Contrast(ColorOf($"LevelBadge{level}TextBrush", ThemeVariant.Light), badge) >= 4.5, $"{level} badge");
        }

        foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            var surface = ColorOf("SolidBackgroundFillColorBaseBrush", theme);
            var card = Over(ColorOf("CardBackgroundFillColorDefaultBrush", theme), surface);
            Assert.True(Contrast(ColorOf("HyperlinkButtonForeground", theme), card) >= 4.5, $"Recent file, {theme}");
            foreach (var level in new[] { LogLevel.Warning, LogLevel.Error, LogLevel.Fatal })
            {
                var row = Over(ColorOf($"LogRow{level}TintBrush", theme), surface);
                Assert.True(Contrast(Over(ColorOf("TextFillColorPrimaryBrush", theme), row), row) >= 7, $"{level} row, {theme}");
                Assert.True(Contrast(Over(ColorOf("TextFillColorSecondaryBrush", theme), row), row) >= 4.5, $"Time on a {level} row, {theme}");
            }
        }
    }

    [AvaloniaTheory]
    [InlineData(FontWeight.Normal)]
    [InlineData(FontWeight.SemiBold)]
    public void Text_is_set_in_the_Inter_that_comes_with_the_app(FontWeight weight)
    {
        Assert.True(FontManager.Current.TryGetGlyphTypeface(new Typeface(FontFamily.Default, FontStyle.Normal, weight), out var font));
        Assert.Equal(weight, font.Weight);
        Assert.Equal(FontSimulations.None, font.FontSimulations); // a real weight, not a thickened one
        Assert.Equal(AppFonts.Inter, FontManager.Current.DefaultFontFamily.ToString());
    }

    [AvaloniaFact]
    public void Font_samples_render()
    {
        var window = new Window
        {
            Width = 700,
            Height = 330,
            Content = new StackPanel
            {
                Margin = new Thickness(12),
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = "Regular 2026-11-13 10:15:32.123 Order 42 shipped -> 1920x1080" },
                    new TextBlock { Text = "SemiBold 2026-11-13 10:15:32.123 Order 42 shipped", FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = "Bold 2026-11-13 10:15:32.123 Order 42 shipped", FontWeight = FontWeight.Bold },
                    new TextBlock { Text = "12 px, tabular: 11:11:11.111", FontSize = 12, FontFeatures = FontFeatureCollection.Parse("tnum") },
                    new TextBlock { Text = "12 px, tabular: 20:48:36.904", FontSize = 12, FontFeatures = FontFeatureCollection.Parse("tnum") },
                    new TextBlock { Text = "Café naïve Łódź Ελληνικά Русский Tiếng Việt" },
                    new TextBlock { Text = "日本語のログ 中文日志 ไทย — ● ▸ ✓ ⚠ 🚀" },
                    new TextBlock { Text = "   at Shop.Payments.Charge(Order order) il1O0", FontFamily = (FontFamily)Application.Current!.FindResource("CodeFontFamily")! },
                    new TextBlock { Text = "iiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiiii|", FontFamily = (FontFamily)Application.Current!.FindResource("CodeFontFamily")! },
                },
            },
        };
        window.Show();
        UiTest.Render(window, "fonts");
        window.Close();
    }

    private static ResourceDictionary ColorsFile()
        => (ResourceDictionary)Avalonia.Markup.Xaml.AvaloniaXamlLoader.Load(new Uri("avares://LogLens/Themes/Colors.axaml"));

    private static Color ColorOf(string key, ThemeVariant theme)
        => Application.Current!.TryGetResource(key, theme, out var value) ? ((ISolidColorBrush)value!).Color : throw new KeyNotFoundException(key);

    private static Color Over(Color top, Color below)
    {
        var a = top.A / 255.0;
        return Color.FromRgb(Mix(top.R, below.R), Mix(top.G, below.G), Mix(top.B, below.B));

        byte Mix(byte t, byte b) => (byte)Math.Round((t * a) + (b * (1 - a)));
    }

    /// <summary>The WCAG contrast ratio of two opaque colours.</summary>
    private static double Contrast(Color a, Color b)
    {
        var (la, lb) = (Luminance(a), Luminance(b));
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);

        static double Luminance(Color c) => (0.2126 * Linear(c.R)) + (0.7152 * Linear(c.G)) + (0.0722 * Linear(c.B));

        static double Linear(byte channel)
        {
            var s = channel / 255.0;
            return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
    }
}
