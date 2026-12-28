using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using LogLens.Core.Collections;
using LogLens.Core.Formats;
using LogLens.Core.Models;
using LogLens.Core.Settings;
using LogLens.Desktop.Views;
using LogLens.Infrastructure.Shell;
using LogLens.Infrastructure.State;

namespace LogLens.Desktop.Tests;

/// <summary>The Settings dialog (FR-P1 … FR-P7).</summary>
public sealed class SettingsDialogTests : LogViewTest
{
    [AvaloniaTheory]
    [InlineData(ThemePreference.Light)]
    [InlineData(ThemePreference.Dark)]
    public void Every_section_shows_alone_and_fits_the_smallest_window(ThemePreference theme)
    {
        Settings.Update(Filled);
        var window = ShowMainWindow(theme);
        window.FileAssociations = new FakeAssociations();
        foreach (var (width, height, name) in new[] { (1000, 760, "large"), (640, 420, "small") })
        {
            (window.Width, window.Height) = (width, height);
            var dialog = OpenSettings(window);
            for (var i = 0; i < 8; i++)
            {
                Assert.Equal(i, SectionList(window).SelectedIndex);
                Render(window, $"settings-{name}-{i}-{theme}");
                Assert.Single(Sections(window), s => s.IsVisible);
                var scroller = Part<ScrollViewer>(window, "Scroller");
                Assert.True(scroller.Extent.Width <= scroller.Viewport.Width);
                Press(window, Key.Down);
            }

            var outer = Part<ScrollViewer>(window, "PART_Scroller"); // only the section scrolls
            Assert.True(outer.Extent.Height <= outer.Viewport.Height, $"{outer.Extent.Height} in {outer.Viewport.Height}");
            Press(window, Key.Escape);
            Assert.Null(dialog.GetVisualParent());
        }
    }

    [AvaloniaFact]
    public async Task Save_applies_every_section_to_the_open_log_at_once()
    {
        var (window, view) = await Open(WriteLog("a.log", events: 30));
        OpenSettings(window);

        Part<ComboBox>(window, "ThemeBox").SelectedIndex = 2;
        Click(window, Part<RadioButton>(window, "CompactRadio"));
        Part<ComboBox>(window, "FontBox").Text = "DejaVu Sans Mono";
        Part<NumericUpDown>(window, "FontSizeBox").Value = 16;
        Go(window, SettingsSection.Timestamps);
        Part<ComboBox>(window, "ZoneBox").SelectedIndex = 2;
        Part<TextBox>(window, "TimestampFormatBox").Text = "HH:mm:ss";
        Assert.Matches(@"^Now: \d\d:\d\d:\d\d$", Part<TextBlock>(window, "FormatPreview").Text);
        Go(window, SettingsSection.OpeningAndFollowing);
        Click(window, Part<ToggleSwitch>(window, "RestoreSessionSwitch"));
        Click(window, Part<ToggleSwitch>(window, "TailSwitch"));
        Go(window, SettingsSection.Formats);
        Click(window, Part<Button>(window, "AddFormatButton"));
        window.KeyTextInput("Shop");
        Go(window, SettingsSection.HideRules);
        Click(window, Part<Button>(window, "AddRuleButton"));
        window.KeyTextInput("@m contains 'Order 1'");
        Assert.Equal(new AppSettings { Theme = ThemePreference.Light, HintsSeen = true }, Settings.Current); // nothing before Save
        Press(window, Key.Enter);

        Assert.Null(window.Dialogs.Current);
        var saved = Settings.Current;
        Assert.Equal(
            (ThemePreference.Dark, RowDensity.Compact, "DejaVu Sans Mono", 16.0, TimestampZone.Utc, "HH:mm:ss", false, true),
            (saved.Theme, saved.RowDensity, saved.FontFamily, saved.FontSize, saved.TimestampZone, saved.TimestampFormat, saved.RestoreSession, saved.TailByDefault));
        Assert.Equal("Shop", Assert.Single(saved.CustomTemplates).Name);
        Assert.Equal("@m contains 'Order 1'", Assert.Single(saved.HideRules).Query);
        Assert.Equal(saved, Service<ISettingsStore>().Load());

        // The open log shows all of it.
        await WaitFor(() => Grid(view).RowCount == 19);
        Render(window, "settings-applied");
        Assert.Equal(ThemeVariant.Dark, window.ActualThemeVariant);
        Assert.Equal("HH:mm:ss", Grid(view).TimeDisplay.Format);
        Assert.Contains("DejaVu Sans Mono", Grid(view).TextFont.ToString(), StringComparison.Ordinal);
        Assert.Equal(GridMetrics.For(null, wrapMessages: false, hasSource: false, 16, RowDensity.Compact).RowHeight, Grid(view).Metrics.RowHeight);
        Assert.Equal(16, Grid(view).Metrics.FontSize);
        Assert.Contains("Shop", window.FindControl<MenuItem>("FormatMenu")!.Items.OfType<MenuItem>().Select(i => (i.Header as TextBlock)?.Text));
        // Measured in the font the rows are drawn in: the one asked for is not installed everywhere.
        var time = new FormattedText("00:00:00", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(Grid(view).TextFont), 16, null);
        Assert.True(Grid(view).Metrics.TimeColumnWidth >= time.Width, "The timestamps are cut off");
        Assert.True(Grid(view).IsFocused);
    }

    [AvaloniaFact]
    public void Cancel_changes_nothing()
    {
        var window = ShowMainWindow();
        var before = Settings.Current;
        OpenSettings(window);
        Part<ComboBox>(window, "ThemeBox").SelectedIndex = 2;

        Click(window, Part<Button>(window, "PART_Close"));

        Assert.Null(window.Dialogs.Current);
        Assert.Same(before, Settings.Current);
        Assert.Equal(ThemeVariant.Light, window.ActualThemeVariant);
    }

    [AvaloniaFact]
    public void A_problem_opens_its_section_and_focuses_the_field()
    {
        var window = ShowMainWindow();
        (window.Width, window.Height) = (640, 420);
        OpenSettings(window);
        Go(window, SettingsSection.HideRules);
        Click(window, Part<Button>(window, "AddRuleButton"));
        window.KeyTextInput("@l = 'Debug'");
        Click(window, Part<Button>(window, "AddRuleButton"));
        window.KeyTextInput("@l ==");
        Go(window, SettingsSection.Timestamps);
        Part<TextBox>(window, "TimestampFormatBox").Text = "%";
        Go(window, SettingsSection.Appearance);

        Click(window, Part<Button>(window, "PART_Primary"));
        Render(window, "settings-problem-format");
        Assert.Equal((SettingsSection.Timestamps, "TimestampFormatBox"), ((SettingsSection)SectionList(window).SelectedValue!, Focused(window).Name));
        Assert.True(Part<TextBlock>(window, "ProblemText").IsEffectivelyVisible);

        Part<TextBox>(window, "TimestampFormatBox").Text = "HH:mm";
        Press(window, Key.Enter);
        Render(window, "settings-problem-rule");
        Assert.Equal(SettingsSection.HideRules, SectionList(window).SelectedValue);
        var field = Assert.IsType<TextBox>(Focused(window));
        Assert.Equal(("RuleQuery", "@l =="), (field.Name, field.Text));
        var error = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t is { Name: "RuleError", IsVisible: true });
        var scroller = Part<ScrollViewer>(window, "Scroller");
        Assert.True(error.TranslatePoint(new Point(0, error.Bounds.Height), scroller)!.Value.Y <= scroller.Bounds.Height);

        // Deleting it with the keyboard leaves the focus in the list.
        Press(window, Key.Tab);
        Press(window, Key.Space);
        Assert.Equal("RuleDelete", Focused(window).Name);
        Press(window, Key.Escape);
        Assert.Empty(Settings.Current.HideRules);
    }

    [AvaloniaFact]
    public async Task What_changes_elsewhere_while_the_dialog_is_open_is_kept()
    {
        var (window, _) = await Open(WriteLog("a.log"));
        OpenSettings(window);
        Settings.Update(s => s.WithSavedFilter(new SavedFilter { Name = "Errors" }) with { Columns = s.Columns with { SourceWidth = 200 }, WrapMessages = true });
        Click(window, Part<RadioButton>(window, "CompactRadio"));
        InitialFocus(window).Focus();
        Press(window, Key.Enter);
        Assert.Null(window.Dialogs.Current);

        var saved = Settings.Current;
        Assert.Equal((RowDensity.Compact, 200.0, true), (saved.RowDensity, saved.Columns.SourceWidth, saved.WrapMessages));
        Assert.Equal("Errors", Assert.Single(saved.SavedFilters).Name);
    }

    [AvaloniaFact]
    public async Task An_unknown_font_is_named_and_may_be_saved()
    {
        var (window, _) = await Open(WriteLog("a.log"));
        OpenSettings(window);
        var hint = Part<TextBlock>(window, "FontHint");
        Assert.False(hint.IsVisible);

        Part<ComboBox>(window, "FontBox").Text = " , Nowhere Sans, ,";
        Render(window, "settings-font");
        Assert.True(hint.IsVisible);
        Assert.Contains("Nowhere Sans", hint.Text, StringComparison.Ordinal);

        Click(window, Part<Button>(window, "PART_Primary"));
        Assert.Null(window.Dialogs.Current);
        Assert.Equal(", Nowhere Sans, ,", Settings.Current.FontFamily);
        Render(window, "settings-font-applied");
    }

    [AvaloniaFact]
    public async Task Settings_go_to_a_file_and_come_back()
    {
        Settings.Update(Filled);
        var (window, _) = await Open(WriteLog("a.log"));
        var file = Path.Combine(Folder, "mine.json");
        window.SavePicker = _ => SaveTarget(window, file);
        window.FilePicker = async _ => [(await window.StorageProvider.TryGetFileFromPathAsync(file))!];
        OpenSettings(window);
        Part<ComboBox>(window, "ThemeBox").SelectedIndex = 2; // what is edited is exported
        Go(window, SettingsSection.FileAndFolders);
        Click(window, Part<Button>(window, "ExportButton"));
        await WaitFor(() => Status(window) == $"Saved to {file}.");
        Assert.Equal(ThemePreference.Dark, JsonSettingsStore.Import(file, new AppSettings()).Theme);
        Press(window, Key.Escape);

        Settings.Update(s => new AppSettings { HintsSeen = true, Columns = new ColumnLayout { SourceWidth = 123 } });
        OpenSettings(window);
        Go(window, SettingsSection.FileAndFolders);
        Click(window, Part<Button>(window, "ImportButton"));
        await WaitFor(() => Status(window) is { Length: > 0 });
        Assert.Equal("Loaded mine.json. Press Save to use these settings.", Status(window));
        Assert.Empty(Settings.Current.SavedFilters);
        Click(window, Part<Button>(window, "PART_Primary"));

        var saved = Settings.Current;
        Assert.Equal((ThemePreference.Dark, 123.0, true), (saved.Theme, saved.Columns.SourceWidth, saved.HintsSeen));
        Assert.Equal(Filled(new AppSettings()).SavedFilters, saved.SavedFilters);
        Assert.Equal(Filled(new AppSettings()).HideRules, saved.HideRules);
    }

    [AvaloniaFact]
    public async Task Files_that_cannot_be_used_are_explained_in_the_dialog()
    {
        var log = WriteLog("a.log");
        var (window, _) = await Open(log);
        OpenSettings(window);
        Go(window, SettingsSection.FileAndFolders);

        await Try("ImportButton", "{ \"version\": 1, \"theme\": ", "Couldn't import: This file is not a valid settings file");
        await Try("ImportButton", new string(' ', 2_000_000), "Couldn't import: This file is too large");
        await Try("ImportButton", "[]", "Couldn't import: This file is not a LogLens settings file.");

        window.FilePicker = _ => throw new PlatformNotSupportedException("No portal");
        await Say("ImportButton", "Couldn't import: This desktop has no file dialog");

        var before = File.ReadAllText(log);
        window.SavePicker = _ => SaveTarget(window, log);
        await Say("ExportButton", "Couldn't save: a.log is open in LogLens");
        Assert.Equal(before, File.ReadAllText(log));

        window.FolderOpener = folder => throw new IOException("This system has no file manager that LogLens can use.");
        await Say("DiagnosticsFolderButton", $"Couldn't open {Path.Combine(Folder, "LogLens", "logs")}: This system has no file manager");
        Render(window, "settings-file-problem");

        async Task Try(string button, string contents, string expected)
        {
            var file = Path.Combine(Folder, "import.json");
            File.WriteAllText(file, contents);
            window.FilePicker = async _ => [(await window.StorageProvider.TryGetFileFromPathAsync(file))!];
            await Say(button, expected);
        }

        async Task Say(string button, string expected)
        {
            Click(window, Part<Button>(window, button));
            await WaitFor(() => Status(window)?.StartsWith(expected, StringComparison.Ordinal) == true);
        }
    }

    [AvaloniaFact]
    public async Task Open_with_acts_at_once_and_is_left_out_where_nothing_supports_it()
    {
        var window = ShowMainWindow();
        window.FileAssociations = null;
        OpenSettings(window);
        Assert.DoesNotContain("Open with", SectionList(window).Items.Select(i => i!.ToString()));
        Press(window, Key.Escape);

        var associations = new FakeAssociations();
        window.FileAssociations = associations;
        OpenSettings(window);
        Go(window, SettingsSection.OpenWith);
        await WaitFor(() => Part<TextBlock>(window, "OpenWithText").Text == "Not registered.");
        Assert.False(Part<Button>(window, "UnregisterButton").IsEnabled);
        Click(window, window.GetVisualDescendants().OfType<CheckBox>().Single(c => c.Content as string == ".txt"));
        Click(window, Part<Button>(window, "RegisterButton"));
        await WaitFor(() => Part<TextBlock>(window, "OpenWithText").Text == "Registered for .log, .clef, .txt.");
        Assert.Equal([".log", ".clef", ".txt"], associations.Registered);

        // The keyboard goes on from the button that was pressed.
        Assert.True(Part<Button>(window, "RegisterButton").IsFocused);
        Press(window, Key.Tab);
        Press(window, Key.Space);
        await WaitFor(() => Part<TextBlock>(window, "OpenWithText").Text == "Not registered.");
        Assert.Empty(associations.Registered);
        Assert.True(Part<Button>(window, "RegisterButton").IsFocused);
    }

    [AvaloniaFact]
    public async Task Custom_formats_opens_from_the_format_menu()
    {
        var (window, _) = await Open(WriteLog("a.log"));
        Raise(window.FindControl<MenuItem>("FormatMenu")!.Items.OfType<MenuItem>().Single(i => i.Header as string == "Custom formats…"));
        Assert.Equal(SettingsSection.Formats, SectionList(window).SelectedValue);

        Click(window, Part<Button>(window, "AddFormatButton"));
        Assert.Equal("FormatName", Focused(window).Name);
        window.KeyTextInput("Shop API");
        Part<ComboBox>(window, "FormatKind").SelectedIndex = 1;
        Assert.Equal(FormatCatalog.DefaultTemplate(TemplateKind.NLog), Part<TextBox>(window, "FormatTemplate").Text);
        Part<TextBox>(window, "FormatTest").Text = "2026-11-13 10:15:01.0000|INFO|Shop.Orders|Order 1 shipped";
        await WaitFor(() => Part<SelectableTextBlock>(window, "FormatStatus").Text!.Contains("message \"Order 1 shipped\"", StringComparison.Ordinal));
        Render(window, "settings-format-test");
    }

    private static AppSettings Filled(AppSettings s) => s with
    {
        HideRules = [new HideRule { Name = "Health checks", Query = "@m startswith 'Health check'" }, new HideRule { Query = "@l = 'Verbose' and SourceContext like 'Shop.%'", Enabled = false }],
        SavedFilters = [new SavedFilter { Name = "Errors", Query = "@l = 'Error'" }, new SavedFilter { Name = "Slow orders", Query = "Elapsed > 500" }],
        CustomTemplates = [new CustomTemplate("Shop API", "{Timestamp:HH:mm:ss} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}"), new CustomTemplate("Legacy", RegexExample, TemplateKind.Regex)],
    };

    private static string RegexExample => FormatCatalog.DefaultTemplate(TemplateKind.Regex);

    private static SettingsDialog OpenSettings(MainWindow window)
    {
        Press(window, Key.OemComma, RawInputModifiers.Control);
        var dialog = Assert.IsType<SettingsDialog>(window.Dialogs.Current);
        Assert.IsType<ListBoxItem>(Focused(window));
        return dialog;
    }

    private static ListBox SectionList(MainWindow window) => Part<ListBox>(window, "SectionList");

    private static Control InitialFocus(MainWindow window) => window.Dialogs.Current!.InitialFocus!;

    private static void Go(MainWindow window, SettingsSection section)
    {
        SectionList(window).SelectedValue = section;
        Dispatcher.UIThread.RunJobs();
    }

    private static IEnumerable<StackPanel> Sections(MainWindow window)
        => ((Panel)Part<ScrollViewer>(window, "Scroller").Content!).Children.OfType<StackPanel>();

    private static string? Status(MainWindow window) => Part<TextBlock>(window, "FileStatus").Text;

    private static Control Focused(Window window) => Assert.IsAssignableFrom<Control>(window.FocusManager!.GetFocusedElement());

    private static void Raise(MenuItem item)
    {
        item.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private sealed class FakeAssociations : IFileAssociations
    {
        public IReadOnlyList<string> Registered { get; private set; } = [];

        public void Register(string exePath, IEnumerable<string> extensions) => Registered = [.. extensions];

        public void Unregister(string exePath) => Registered = [];

        public IReadOnlyList<string> RegisteredExtensions() => Registered;

        public AssociationStatus StatusFor(string exePath) => Registered.Count == 0 ? AssociationStatus.NotRegistered : AssociationStatus.Registered;

        public string? RegisteredExePath() => null;
    }
}
