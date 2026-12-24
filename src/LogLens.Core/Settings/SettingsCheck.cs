using LogLens.Core.Filtering;
using LogLens.Core.Formats;
using LogLens.Core.Models;

namespace LogLens.Core.Settings;

/// <summary>The sections of the Settings dialog, in the order it lists them.</summary>
public enum SettingsSection
{
    Appearance,
    Timestamps,
    OpeningAndFollowing,
    Formats,
    HideRules,
    SavedFilters,
    OpenWith,
    FileAndFolders,
}

/// <summary>A field of the dialog that can be wrong.</summary>
public enum SettingsField
{
    TimestampFormat,
    FormatName,
    FormatTemplate,
    RuleQuery,
}

/// <summary>Where Save should take the user.</summary>
/// <param name="Row">Which custom format or hide rule, counted as the dialog lists them.</param>
public readonly record struct SettingsProblem(SettingsSection Section, SettingsField Field, int Row = 0);

/// <summary>What keeps the settings being edited from being saved.</summary>
public static class SettingsCheck
{
    /// <summary>Why <paramref name="format"/> can't be used for timestamps; null when it can, or when it is blank (the default is used).</summary>
    public static string? TimestampFormatError(string? format)
    {
        if (string.IsNullOrWhiteSpace(format))
        {
            return null;
        }

        if (format.Length > TimeDisplay.MaxFormatLength)
        {
            return "That format is too long.";
        }

        return TimeDisplay.IsUsableFormat(format) ? null : "That isn't a date and time format. Example: yyyy-MM-dd HH:mm:ss.fff";
    }

    /// <summary>
    /// The first problem, in the order of the sections; null when everything can be saved. A custom format left blank is dropped and a hide
    /// rule that is blank or switched off is kept as it is, so neither is a problem.
    /// </summary>
    public static SettingsProblem? First(string? timestampFormat, IReadOnlyList<CustomTemplate> formats, IReadOnlyList<HideRule> rules)
    {
        ArgumentNullException.ThrowIfNull(formats);
        ArgumentNullException.ThrowIfNull(rules);

        if (TimestampFormatError(timestampFormat) is not null)
        {
            return new SettingsProblem(SettingsSection.Timestamps, SettingsField.TimestampFormat);
        }

        for (var i = 0; i < formats.Count; i++)
        {
            var format = formats[i];
            if (IsBlank(format))
            {
                continue;
            }

            var others = formats.Where((f, j) => j != i && !IsBlank(f)).Select(f => f.Name).ToArray();
            if (FormatCatalog.CheckCustomTemplate(format.Name, format.Template, others, format.Kind) is not null)
            {
                // With a template that is known to be good, only the name can still be wrong.
                var name = FormatCatalog.CheckCustomTemplate(format.Name, FormatCatalog.DefaultTemplate(format.Kind), others, format.Kind);
                return new SettingsProblem(SettingsSection.Formats, name is null ? SettingsField.FormatTemplate : SettingsField.FormatName, i);
            }
        }

        for (var i = 0; i < rules.Count; i++)
        {
            var rule = rules[i];
            if (rule.Enabled && !string.IsNullOrWhiteSpace(rule.Query) && !QueryParser.TryParse(rule.Query, out _, out _))
            {
                return new SettingsProblem(SettingsSection.HideRules, SettingsField.RuleQuery, i);
            }
        }

        return null;
    }

    private static bool IsBlank(CustomTemplate format) => string.IsNullOrWhiteSpace(format.Name) && string.IsNullOrWhiteSpace(format.Template);
}
