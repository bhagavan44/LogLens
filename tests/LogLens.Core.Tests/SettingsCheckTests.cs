using LogLens.Core.Formats;
using LogLens.Core.Settings;

namespace LogLens.Core.Tests;

public class SettingsCheckTests
{
    private static CustomTemplate Format(string name, string template, TemplateKind kind = TemplateKind.Serilog) => new(name, template, kind);

    private static HideRule Rule(string query, bool enabled = true) => new() { Query = query, Enabled = enabled };

    private static CustomTemplate Good(string name) => Format(name, FormatCatalog.DefaultTemplate(TemplateKind.Serilog));

    [Fact]
    public void Nothing_is_wrong_with_blank_and_switched_off_entries()
        => Assert.Null(SettingsCheck.First("", [Format("", ""), Good("Shop")], [Rule(""), Rule("@l =", enabled: false), Rule("@l = 'Error'")]));

    [Fact]
    public void A_bad_timestamp_format_comes_first()
    {
        Assert.Equal(
            new SettingsProblem(SettingsSection.Timestamps, SettingsField.TimestampFormat),
            SettingsCheck.First(new string('y', 100), [Format("", "x")], [Rule("@l =")]));
        Assert.NotNull(SettingsCheck.TimestampFormatError("%"));
        Assert.Null(SettingsCheck.TimestampFormatError("HH:mm"));
    }

    [Theory]
    [InlineData(TemplateKind.Serilog)]
    [InlineData(TemplateKind.NLog)]
    [InlineData(TemplateKind.Log4Net)]
    [InlineData(TemplateKind.Regex)]
    public void A_custom_format_is_wrong_in_its_name_or_its_template(TemplateKind kind)
    {
        var good = FormatCatalog.DefaultTemplate(kind);
        Assert.Null(SettingsCheck.First("", [Format("Mine", good, kind)], []));
        Assert.Equal(
            new SettingsProblem(SettingsSection.Formats, SettingsField.FormatName),
            SettingsCheck.First("", [Format(" ", good, kind)], []));
        Assert.Equal(
            new SettingsProblem(SettingsSection.Formats, SettingsField.FormatTemplate),
            SettingsCheck.First("", [Format("Mine", "(", kind)], []));
    }

    [Fact]
    public void The_row_is_counted_as_listed_and_formats_come_before_rules()
    {
        Assert.Equal(
            new SettingsProblem(SettingsSection.Formats, SettingsField.FormatName, 1),
            SettingsCheck.First("", [Format("", ""), Good("Shop"), Good("shop")], [Rule("@l =")]));
        Assert.Equal(
            new SettingsProblem(SettingsSection.HideRules, SettingsField.RuleQuery, 2),
            SettingsCheck.First("", [Good("Shop")], [Rule(""), Rule("@l = 'Error'"), Rule("@l =")]));
    }
}
