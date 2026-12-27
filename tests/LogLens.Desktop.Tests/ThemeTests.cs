using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Styling;
using LogLens.Core.Models;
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
