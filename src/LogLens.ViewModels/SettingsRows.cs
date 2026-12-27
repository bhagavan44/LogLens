using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LogLens.Core.Diagnostics;
using LogLens.Core.Filtering;
using LogLens.Core.Formats;
using LogLens.Core.Settings;

namespace LogLens.ViewModels;

/// <summary>A hide rule while it is edited (FR-S6).</summary>
public sealed partial class HideRuleRow : ObservableObject
{
    private readonly SettingsViewModel _owner;

    internal HideRuleRow(SettingsViewModel owner, HideRule rule)
    {
        _owner = owner;
        Name = rule.Name;
        Query = rule.Query;
        Enabled = rule.Enabled;
    }

    [ObservableProperty]
    public partial string? Name { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Error))]
    public partial string? Query { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Error))]
    public partial bool Enabled { get; set; }

    /// <summary>Why a switched-on rule can't be read; an empty one is dropped on Save and a switched-off one is kept as it is.</summary>
    public string? Error => Enabled && !string.IsNullOrWhiteSpace(Query) && !QueryParser.TryParse(Query, out _, out var error)
        ? string.Create(CultureInfo.InvariantCulture, $"{error.Message}  (at position {error.Position + 1})")
        : null;

    internal HideRule ToRule() => new() { Name = Name?.Trim() ?? string.Empty, Query = Query?.Trim() ?? string.Empty, Enabled = Enabled };

    [RelayCommand]
    private void Remove() => _owner.Remove(this);
}

/// <summary>A custom format while it is edited (FR-F2), with a line to test it on.</summary>
public sealed partial class CustomFormatRow : ObservableObject
{
    private readonly SettingsViewModel _owner;
    private readonly bool _watching; // false while the constructor fills the fields
    private int _version;

    internal CustomFormatRow(SettingsViewModel owner, CustomTemplate template)
    {
        _owner = owner;
        Name = template.Name;
        Template = template.Template;
        Kind = template.Kind;
        _watching = true;
    }

    /// <summary>What a format can be written in.</summary>
    public static IReadOnlyList<SettingOption<TemplateKind>> Kinds { get; } =
        [.. Enum.GetValues<TemplateKind>().Select(kind => new SettingOption<TemplateKind>(kind, FormatCatalog.KindName(kind)))];

    [ObservableProperty]
    public partial string? Name { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KindName), nameof(Example))]
    public partial TemplateKind Kind { get; set; }

    [ObservableProperty]
    public partial string? Template { get; set; }

    /// <summary>A line of a log to try the format on; not saved.</summary>
    [ObservableProperty]
    public partial string? TestLine { get; set; }

    public string KindName => FormatCatalog.KindName(Kind);

    /// <summary>What a format of this kind looks like.</summary>
    public string Example => FormatCatalog.DefaultTemplate(Kind);

    /// <summary>What is wrong with the format, or what it reads from <see cref="TestLine"/>.</summary>
    [ObservableProperty]
    public partial string Status { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasError { get; private set; }

    /// <summary>Completes when <see cref="Status"/> is up to date.</summary>
    internal Task Described { get; private set; } = Task.CompletedTask;

    private bool IsBlank => string.IsNullOrWhiteSpace(Name) && string.IsNullOrWhiteSpace(Template);

    internal CustomTemplate ToTemplate() => new(Name?.Trim() ?? string.Empty, Template?.Trim() ?? string.Empty, Kind);

    /// <summary>
    /// Brings <see cref="Status"/> up to date. The format is tried on a worker thread, one try at a time, since a regular expression can take
    /// long on a line (NFR-10); what was typed meanwhile is looked at after that.
    /// </summary>
    internal void Describe()
    {
        _version++;
        if (Described.IsCompleted)
        {
            Described = DescribeAsync();
        }
    }

    [RelayCommand]
    private void Remove() => _owner.Remove(this);

    partial void OnNameChanged(string? value)
    {
        if (_watching)
        {
            _owner.DescribeFormats();
        }
    }

    partial void OnTemplateChanged(string? value) => DescribeEdited();

    partial void OnTestLineChanged(string? value) => DescribeEdited();

    partial void OnKindChanged(TemplateKind oldValue, TemplateKind newValue)
    {
        // A template still at the old kind's starting text (or empty) switches to the new kind's; one the user wrote is kept.
        if (_watching && (string.IsNullOrWhiteSpace(Template) || Template.Trim() == FormatCatalog.DefaultTemplate(oldValue)))
        {
            Template = FormatCatalog.DefaultTemplate(newValue);
        }

        DescribeEdited();
    }

    private void DescribeEdited()
    {
        if (_watching)
        {
            Describe();
        }
    }

    private async Task DescribeAsync()
    {
        int version;
        do
        {
            version = _version;
            if (IsBlank)
            {
                (Status, HasError) = ("Empty: dropped when the settings are saved.", false);
                continue;
            }

            var (name, template, kind, line) = (Name, Template, Kind, TestLine);
            var others = _owner.Formats.Where(f => f != this && !f.IsBlank).Select(f => f.Name ?? string.Empty).ToArray();
            var (status, hasError) = await Task.Run(() => Try(name, template, kind, line, others));
            if (version == _version)
            {
                (Status, HasError) = (status, hasError);
            }
        }
        while (version != _version);
    }

    private static (string Status, bool HasError) Try(string? name, string? template, TemplateKind kind, string? line, string[] others)
    {
        try
        {
            return FormatCatalog.CheckCustomTemplate(name, template, others, kind) is { } error
                ? (error, true)
                : (FormatCatalog.TestLine(template, line, kind), false);
        }
        catch (Exception ex) when (!CrashPolicy.IsCorrupting(ex))
        {
            return ("The format can't be tested: " + ex.Message, true);
        }
    }
}
