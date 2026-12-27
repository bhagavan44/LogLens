using System.Diagnostics;
using LogLens.Core.Formats;
using LogLens.Core.Models;
using LogLens.Core.Settings;

namespace LogLens.ViewModels.Tests;

/// <summary>Editing the settings (FR-P1 … FR-P7).</summary>
public sealed class SettingsViewModelTests
{
    private static AppSettings Everything() => new()
    {
        Theme = ThemePreference.Dark,
        FontFamily = "Consolas",
        FontSize = 14.5,
        RowDensity = RowDensity.Compact,
        TimestampZone = TimestampZone.Utc,
        TimestampFormat = "HH:mm:ss.fff",
        RestoreSession = false,
        TailByDefault = true,
        NewestFirst = true,
        HideRules = [new HideRule { Name = "Health", Query = "@m startswith 'Health'", Enabled = false }],
        SavedFilters = [new SavedFilter { Name = "Errors", Query = "@l = 'Error'" }],
        CustomTemplates = [new CustomTemplate("Shop", "%date %message", TemplateKind.Log4Net)],
        Columns = new ColumnLayout { TimeWidth = 99, SourceWidth = 200 },
        HintsSeen = true,
    };

    [Fact]
    public void Saving_without_an_edit_changes_nothing()
    {
        var settings = Everything().Normalised();
        Assert.Equal(settings, new SettingsViewModel(settings, offerOpenWith: true).ApplyTo(settings));
    }

    [Fact]
    public void Blank_fields_get_the_defaults_and_blank_rows_are_dropped()
    {
        var vm = new SettingsViewModel(Everything(), false) { FontFamily = " ", FontSize = null, TimestampFormat = "" };
        vm.AddRule();
        var format = vm.AddFormat();
        format.Template = null;

        Assert.Null(vm.Check());
        var saved = vm.ApplyTo(Everything());
        Assert.Equal((AppSettings.DefaultFontFamily, AppSettings.DefaultFontSize, TimeDisplay.DefaultFormat), (saved.FontFamily, saved.FontSize, saved.TimestampFormat));
        Assert.Single(saved.HideRules);
        Assert.Single(saved.CustomTemplates);
        Assert.Null(saved.Columns.TimeWidth); // fits the new size
        Assert.Equal(200, saved.Columns.SourceWidth);
    }

    [Fact]
    public void What_changed_meanwhile_is_kept()
    {
        var vm = new SettingsViewModel(new AppSettings(), false) { Theme = ThemePreference.Dark };
        var saved = vm.ApplyTo(new AppSettings { WrapMessages = true, HintsSeen = true }.WithSavedFilter(new SavedFilter { Name = "New" }));

        Assert.Equal((ThemePreference.Dark, true, true), (saved.Theme, saved.WrapMessages, saved.HintsSeen));
        Assert.Equal("New", Assert.Single(saved.SavedFilters).Name);
    }

    [Fact]
    public void An_import_brings_everything_but_what_belongs_to_this_computer()
    {
        var current = new AppSettings { Columns = new ColumnLayout { SourceWidth = 321 }, DetailPaneHidden = true };
        var vm = new SettingsViewModel(current, false) { Theme = ThemePreference.Light };
        vm.Import(Everything());
        Assert.StartsWith("Errors.", vm.SavedFiltersText, StringComparison.Ordinal);
        vm.TailByDefault = false; // edited after the import

        var saved = vm.ApplyTo(current);
        Assert.Equal((Everything() with { TailByDefault = false, Columns = current.Columns, DetailPaneHidden = true, HintsSeen = false }).Normalised(), saved);
    }

    [Fact]
    public void A_problem_leads_to_its_section_until_it_is_fixed()
    {
        var vm = new SettingsViewModel(new AppSettings(), false);
        vm.AddRule().Query = "@l = 'Debug'";
        var rule = vm.AddRule();
        rule.Query = "@l ==";
        Assert.NotNull(rule.Error);

        Assert.Equal(new SettingsProblem(SettingsSection.HideRules, SettingsField.RuleQuery, 1), vm.Check());
        Assert.Equal(SettingsSection.HideRules, vm.Section);
        Assert.NotNull(vm.Problem);

        rule.Enabled = false;
        Assert.Null(rule.Error);
        Assert.Null(vm.Check());
        Assert.Null(vm.Problem);
    }

    [Fact]
    public void Open_with_is_listed_only_where_it_can_be_used()
    {
        Assert.Equal(Enum.GetValues<SettingsSection>(), new SettingsViewModel(new AppSettings(), true).Sections.Select(s => s.Section));
        Assert.DoesNotContain(new SettingsViewModel(new AppSettings(), false).Sections, s => s.Section == SettingsSection.OpenWith);
    }

    [Fact]
    public Task Names_that_clash_are_marked_until_one_is_gone() => UiThread.Run(async () =>
    {
        var vm = new SettingsViewModel(new AppSettings(), false);
        var (a, b) = (vm.AddFormat(), vm.AddFormat());
        (a.Name, b.Name) = ("Shop", "shop");
        await vm.WhenDescribedAsync();
        Assert.True(a.HasError && b.HasError);

        a.RemoveCommand.Execute(null);
        await vm.WhenDescribedAsync();
        Assert.False(b.HasError, b.Status);
    });

    [Fact]
    public void Another_kind_brings_its_example_but_never_replaces_what_was_written()
    {
        var row = new SettingsViewModel(new AppSettings(), false).AddFormat();
        row.Kind = TemplateKind.NLog;
        Assert.Equal(FormatCatalog.DefaultTemplate(TemplateKind.NLog), row.Template);

        row.Template = "${message}";
        row.Kind = TemplateKind.Regex;
        Assert.Equal("${message}", row.Template);
    }

    [Fact]
    public Task A_slow_expression_is_tried_off_the_UI_thread_and_the_last_text_counts() => UiThread.Run(async () =>
    {
        var vm = new SettingsViewModel(new AppSettings(), false);
        var row = vm.AddFormat();
        row.Name = "Slow";
        row.Kind = TemplateKind.Regex;
        row.Template = @"(?=.)(?<timestamp>(\w+\s?)+)!(?<message>.*)$"; // only the backtracking engine runs it, and it times out
        await vm.WhenDescribedAsync();

        var clock = Stopwatch.StartNew();
        row.TestLine = string.Join(" ", Enumerable.Repeat("words", 30));
        Assert.True(clock.ElapsedMilliseconds < 200, $"typing waited {clock.ElapsedMilliseconds} ms");
        row.Template = "x(";
        await vm.WhenDescribedAsync();
        Assert.StartsWith("Not a valid regular expression", row.Status, StringComparison.Ordinal);
        Assert.True(row.HasError);
    });
}
