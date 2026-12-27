using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using LogLens.Core.Formats;
using LogLens.Core.Formats.SerilogText;
using LogLens.Core.Models;
using LogLens.Core.Settings;

namespace LogLens.ViewModels;

/// <summary>One of a few values to pick from a list, with the text the list shows for it.</summary>
public sealed record SettingOption<T>(T Value, string Label)
{
    public override string ToString() => Label;
}

/// <summary>A section of the Settings dialog, as its list shows it.</summary>
public sealed record SettingsSectionItem(SettingsSection Section, string Title)
{
    public override string ToString() => Title;
}

/// <summary>
/// The settings while they are edited (FR-P1 … FR-P7, FR-S6, FR-F2): the values of every section, what is wrong with them, and the section
/// shown. Nothing changes until <see cref="ApplyTo"/>.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private AppSettings? _imported;

    /// <param name="current">The settings in force.</param>
    /// <param name="offerOpenWith">Whether LogLens can be added to the Open with menu of this system; the section is left out where it can't.</param>
    public SettingsViewModel(AppSettings current, bool offerOpenWith)
    {
        ArgumentNullException.ThrowIfNull(current);
        SettingsSectionItem[] sections =
        [
            new(SettingsSection.Appearance, "Appearance"),
            new(SettingsSection.Timestamps, "Timestamps"),
            new(SettingsSection.OpeningAndFollowing, "Opening and following"),
            new(SettingsSection.Formats, "Formats"),
            new(SettingsSection.HideRules, "Hide rules"),
            new(SettingsSection.SavedFilters, "Saved filters"),
            new(SettingsSection.OpenWith, "Open with"),
            new(SettingsSection.FileAndFolders, "Settings file and folders"),
        ];
        Sections = [.. sections.Where(s => offerOpenWith || s.Section != SettingsSection.OpenWith)];
        HideRules.CollectionChanged += (_, _) => OnPropertyChanged(nameof(CanAddRule));
        Formats.CollectionChanged += (_, _) => OnPropertyChanged(nameof(CanAddFormat));
        Load(current);
    }

    // ---------------------------------------------------------------- sections (FR-P7)

    public IReadOnlyList<SettingsSectionItem> Sections { get; }

    /// <summary>The section shown.</summary>
    [ObservableProperty]
    public partial SettingsSection Section { get; set; }

    /// <summary>Why Save did nothing; null once everything can be saved.</summary>
    [ObservableProperty]
    public partial string? Problem { get; private set; }

    // ---------------------------------------------------------------- appearance (FR-P1, FR-P2)

    public static IReadOnlyList<SettingOption<ThemePreference>> Themes { get; } =
    [
        new(ThemePreference.System, "Use the system setting"),
        new(ThemePreference.Light, "Light"),
        new(ThemePreference.Dark, "Dark"),
    ];

    [ObservableProperty]
    public partial ThemePreference Theme { get; set; }

    [ObservableProperty]
    public partial bool IsCompact { get; set; }

    [ObservableProperty]
    public partial string? FontFamily { get; set; }

    /// <summary>Null while the box is empty: the default size is used.</summary>
    [ObservableProperty]
    public partial decimal? FontSize { get; set; }

    public static decimal MinFontSize => (decimal)AppSettings.MinFontSize;

    public static decimal MaxFontSize => (decimal)AppSettings.MaxFontSize;

    // ---------------------------------------------------------------- timestamps (FR-G5, FR-P3)

    public static IReadOnlyList<SettingOption<TimestampZone>> Zones { get; } =
    [
        new(TimestampZone.AsLogged, "As logged"),
        new(TimestampZone.Local, "In this computer's time zone"),
        new(TimestampZone.Utc, "In UTC"),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FormatPreview))]
    public partial TimestampZone Zone { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FormatPreview), nameof(HasFormatError))]
    public partial string? TimestampFormat { get; set; }

    public bool HasFormatError => SettingsCheck.TimestampFormatError(TimestampFormat) is not null;

    /// <summary>The time now in the chosen zone and format, or what is wrong with the format.</summary>
    public string FormatPreview => SettingsCheck.TimestampFormatError(TimestampFormat)
        ?? string.Create(CultureInfo.InvariantCulture, $"Now: {new TimeDisplay(Zone, TimestampFormat).Time(DateTimeOffset.Now)}");

    // ---------------------------------------------------------------- opening and following (FR-P3)

    [ObservableProperty]
    public partial bool RestoreSession { get; set; }

    [ObservableProperty]
    public partial bool TailByDefault { get; set; }

    // ---------------------------------------------------------------- custom formats (FR-F1, FR-F2)

    public ObservableCollection<CustomFormatRow> Formats { get; } = [];

    /// <summary>More are dropped when the settings are read (<see cref="AppSettings.MaxListLength"/>), so no more can be added.</summary>
    public bool CanAddFormat => Formats.Count < AppSettings.MaxListLength;

    /// <summary>Adds a format to fill in, starting from Serilog's default template.</summary>
    public CustomFormatRow AddFormat()
    {
        var row = new CustomFormatRow(this, new CustomTemplate(string.Empty, OutputTemplate.DefaultText));
        Formats.Add(row);
        DescribeFormats();
        return row;
    }

    internal void Remove(CustomFormatRow row)
    {
        Formats.Remove(row);
        DescribeFormats(); // its name is free again
    }

    /// <summary>A name can clash with that of another row, so all of them are looked at again.</summary>
    internal void DescribeFormats()
    {
        foreach (var row in Formats)
        {
            row.Describe();
        }
    }

    /// <summary>Completes when the status of every custom format is up to date.</summary>
    public Task WhenDescribedAsync() => Task.WhenAll(Formats.Select(f => f.Described));

    // ---------------------------------------------------------------- hide rules (FR-S6)

    public ObservableCollection<HideRuleRow> HideRules { get; } = [];

    /// <inheritdoc cref="CanAddFormat"/>
    public bool CanAddRule => HideRules.Count < AppSettings.MaxListLength;

    public HideRuleRow AddRule()
    {
        var row = new HideRuleRow(this, new HideRule());
        HideRules.Add(row);
        return row;
    }

    internal void Remove(HideRuleRow row) => HideRules.Remove(row);

    // ---------------------------------------------------------------- saved filters (FR-S7)

    /// <summary>The names of the saved filters; they are edited where they are used.</summary>
    [ObservableProperty]
    public partial string SavedFiltersText { get; private set; } = string.Empty;

    // ---------------------------------------------------------------- load and save

    /// <summary>
    /// Shows the settings of an imported file (FR-P4). The ones this dialog doesn't show, such as the saved filters, are taken over on Save too.
    /// </summary>
    public void Import(AppSettings imported)
    {
        ArgumentNullException.ThrowIfNull(imported);
        _imported = imported;
        Problem = null;
        Load(imported);
    }

    /// <summary>
    /// What keeps the settings from being saved, with <see cref="Section"/> and <see cref="Problem"/> set to lead the user to it; null when they
    /// can be saved.
    /// </summary>
    public SettingsProblem? Check()
    {
        var problem = SettingsCheck.First(TimestampFormat, [.. Formats.Select(f => f.ToTemplate())], [.. HideRules.Select(r => r.ToRule())]);
        Problem = problem is null ? null : "Fix the marked fields first (or switch the rule off, or delete the rule or format).";
        if (problem is { } found)
        {
            Section = found.Section;
        }

        return problem;
    }

    /// <summary>
    /// <paramref name="current"/> with what was edited. It is the settings at the time of saving, not those the dialog opened with: what changed
    /// elsewhere meanwhile, or belongs to this computer, stays.
    /// </summary>
    public AppSettings ApplyTo(AppSettings current)
    {
        ArgumentNullException.ThrowIfNull(current);
        var next = ((_imported?.WithMachineStateOf(current) ?? current) with
        {
            Theme = Theme,
            RowDensity = IsCompact ? RowDensity.Compact : RowDensity.Comfortable,
            FontFamily = string.IsNullOrWhiteSpace(FontFamily) ? AppSettings.DefaultFontFamily : FontFamily,
            FontSize = (double)(FontSize ?? (decimal)AppSettings.DefaultFontSize),
            TimestampZone = Zone,
            TimestampFormat = string.IsNullOrWhiteSpace(TimestampFormat) ? TimeDisplay.DefaultFormat : TimestampFormat,
            RestoreSession = RestoreSession,
            TailByDefault = TailByDefault,
            HideRules = [.. HideRules.Select(r => r.ToRule())],
            CustomTemplates = [.. Formats.Select(f => f.ToTemplate())],
        }).Normalised(); // also drops the rows left blank

        // A Time column dragged to fit the old font size or format goes back to fitting the new one, so it is not cut off.
        return next.FontSize.Equals(current.FontSize) && next.TimestampFormat == current.TimestampFormat
            ? next
            : next with { Columns = next.Columns with { TimeWidth = null } };
    }

    private void Load(AppSettings s)
    {
        Theme = s.Theme;
        IsCompact = s.RowDensity == RowDensity.Compact;
        FontFamily = s.FontFamily;
        FontSize = (decimal)s.FontSize;
        Zone = s.TimestampZone;
        TimestampFormat = s.TimestampFormat;
        RestoreSession = s.RestoreSession;
        TailByDefault = s.TailByDefault;

        HideRules.Clear();
        foreach (var rule in s.HideRules)
        {
            HideRules.Add(new HideRuleRow(this, rule));
        }

        Formats.Clear();
        foreach (var template in s.CustomTemplates)
        {
            Formats.Add(new CustomFormatRow(this, template));
        }

        DescribeFormats();
        SavedFiltersText = s.SavedFilters.Count == 0
            ? "None yet. Save the query and levels of a log from its Saved menu, then pick them again in any log."
            : $"{string.Join(", ", s.SavedFilters.Select(f => f.Name))}. Pick or delete them from the Saved menu of a log.";
    }
}
