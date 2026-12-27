using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using LogLens.Core.Collections;
using LogLens.Core.Models;
using LogLens.Core.State;

namespace LogLens.ViewModels;

/// <summary>
/// One open log: its document, the filtered list the grid shows, the selected event and the text of the detail pane and status bar.
/// Filtering lives in the <c>.Filtering</c> partial, the find bar and navigation in <c>.Search</c>.
/// </summary>
public sealed partial class LogViewModel : ObservableObject
{
    /// <param name="document">The log to show.</param>
    /// <param name="bookmarks">Where bookmarks are kept (FR-N1); without one, bookmarks live only as long as this view-model.</param>
    public LogViewModel(LogDocument document, BookmarkService? bookmarks = null)
    {
        Document = document ?? throw new ArgumentNullException(nameof(document));
        View = new LogEventView(document.Events);
        _bookmarkService = bookmarks ?? new BookmarkService(new InMemoryStateStore());
        _bookmarkService.Changed += OnBookmarkServiceChanged;
        InitFilters();
        ResolveBookmarks(0);
        RefreshColumnDay(0);
    }

    public LogDocument Document { get; }

    /// <summary>The log is a merged view of several files (FR-O4): the grid shows each event's file.</summary>
    public bool IsMerged => Document.IsMerged;

    /// <summary>The events left by the filters, oldest first. Swapped by a filter pass (see <see cref="FilterApplied"/>).</summary>
    public LogEventView View { get; }

    /// <summary>What the grid shows: <see cref="View"/>.</summary>
    public IReadOnlyList<LogEvent> Events => View;

    /// <summary>
    /// List the newest event first (FR-G3). Only the row order changes: filters, bookmarks and event numbers are untouched, the selected event
    /// stays selected, and new events then arrive at the top of the list.
    /// </summary>
    public bool NewestFirst
    {
        get => View.NewestFirst;
        set
        {
            if (!View.SetNewestFirst(value))
            {
                return;
            }

            var keep = SelectedEvent;
            _matches = []; // row numbers: recounted below
            OnPropertyChanged();
            OnPropertyChanged(nameof(Events));
            FilterApplied?.Invoke(this, keep); // the grid reads the list again and keeps the selected event in sight
            _lastScheduledSearch = RecomputeMatchesAsync();
        }
    }

    /// <summary>The active row of the grid; the detail pane follows it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection), nameof(SelectedLevel), nameof(DetailHeader), nameof(MessageText), nameof(HasException), nameof(ExceptionText), nameof(RawText), nameof(MetadataText))]
    [NotifyPropertyChangedFor(nameof(HasMessageTemplate), nameof(MessageTemplateText), nameof(HasProperties), nameof(SelectedProperties), nameof(NoPropertiesText))]
    public partial LogEvent? SelectedEvent { get; set; }

    public bool HasSelection => SelectedEvent is not null;

    /// <summary>The level of the active row, for the level mark in the detail header; <see cref="LogLevel.Unknown"/> with no selection.</summary>
    public LogLevel SelectedLevel => SelectedEvent?.Level ?? LogLevel.Unknown;

    // ----- detail pane (FR-D1 … FR-D4) -----

    public string DetailHeader => SelectedEvent is { } e
        ? $"{LogText.LevelName(e.Level)}  ·  {TimeDisplay.FullTime(e)}"
        : "Select an event to see its details";

    /// <summary>FR-D1: the full message.</summary>
    public string MessageText => SelectedEvent?.Message ?? string.Empty;

    public bool HasException => SelectedEvent?.Exception is not null;

    /// <summary>FR-D2: the exception with its stack trace.</summary>
    public string ExceptionText => SelectedEvent?.Exception ?? string.Empty;

    /// <summary>FR-D3: the original line(s) exactly as in the file.</summary>
    public string RawText => SelectedEvent is { } e ? Document.GetRaw(e) : string.Empty;

    /// <summary>FR-D4: file name, line and event number.</summary>
    public string MetadataText => SelectedEvent is { } e
        ? string.Create(CultureInfo.InvariantCulture, $"{(e.SourceFile is { } file ? Path.GetFileName(file) : Document.FileName)}  ·  line {Document.LineNumberOf(e):N0}  ·  event {e.Id + 1:N0} of {Document.Events.Count:N0}")
        : string.Empty;

    // ----- status bar -----

    public string StatusText
    {
        get
        {
            var d = Document;
            var sb = new StringBuilder();
            if (View.IsFiltered)
            {
                sb.Append(CultureInfo.InvariantCulture, $"{View.Count:N0} of ");
            }

            sb.Append(CultureInfo.InvariantCulture, $"{d.Events.Count:N0} {(d.Events.Count == 1 ? "event" : "events")}");
            Append(sb, d.CountOf(LogLevel.Fatal), "fatal", "fatal");
            Append(sb, d.CountOf(LogLevel.Error), "error", "errors");
            Append(sb, d.CountOf(LogLevel.Warning), "warning", "warnings");
            Append(sb, d.UnparsedCount, "unparsed line", "unparsed lines");
            sb.Append("  ·  ").Append(d.Format.DisplayName);
            sb.Append("  ·  ").Append(d.EncodingName);
            sb.Append("  ·  ").Append(FormatSize(d.FileSizeBytes));
            if (d.LoadTime > TimeSpan.Zero)
            {
                sb.Append(CultureInfo.InvariantCulture, $"  ·  loaded in {d.LoadTime.TotalMilliseconds:N0} ms");
            }

            if (LastFilterMilliseconds is { } filtered)
            {
                sb.Append(CultureInfo.InvariantCulture, $"  ·  filtered in {filtered:N0} ms");
            }

            return sb.ToString();
        }
    }

    /// <summary>
    /// Text for the clipboard (FR-G4): rendered rows as tab-separated Time, Level, Message (exception included), or the original lines.
    /// The lines end as the platform writes them.
    /// </summary>
    public string BuildCopyText(IEnumerable<LogEvent> events, bool raw)
    {
        ArgumentNullException.ThrowIfNull(events);
        var sb = new StringBuilder();
        foreach (var e in events)
        {
            if (sb.Length > 0)
            {
                sb.AppendLine();
            }

            if (raw)
            {
                sb.Append(Document.GetRaw(e));
                continue;
            }

            sb.Append(TimeDisplay.Time(e)).Append('\t').Append(LogText.LevelAbbreviation(e.Level)).Append('\t').Append(e.Message);
            if (e.Exception is not null)
            {
                sb.AppendLine().Append(e.Exception);
            }
        }

        return sb.ToString();
    }

    /// <summary>Tells the user that nothing was copied: another program holds the clipboard, or the desktop has none.</summary>
    public void ReportCopyFailed(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        NoticeRaised?.Invoke(this, new Notice(NoticeSeverity.Warning, "Could not copy to the clipboard", exception.Message));
    }

    private static void Append(StringBuilder sb, int count, string singular, string plural)
    {
        if (count > 0)
        {
            sb.Append(CultureInfo.InvariantCulture, $"  ·  {count:N0} {(count == 1 ? singular : plural)}");
        }
    }

    /// <summary>"512 B", "3.4 KB", "12.0 MB".</summary>
    public static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => string.Create(CultureInfo.InvariantCulture, $"{bytes} B"),
        < 1024 * 1024 => string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024.0:F1} KB"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024.0 * 1024.0):F1} MB"),
    };
}
