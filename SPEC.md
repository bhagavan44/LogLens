# LogLens — Product & Technical Spec

**Status:** Living spec; current release v1.2.0 (see the [changelog](CHANGELOG.md)) · **Platform:** Windows 10 (1809+) / Windows 11, Linux and macOS desktop, Avalonia · **Date:** 2026-12-28

## 1. Overview

LogLens is a desktop application for Windows, Linux and macOS for opening, searching, filtering and live-tailing log
files. It turns raw text logs into a fast, structured, filterable grid so developers and support
engineers can diagnose problems without grepping through text in Notepad.

LogLens is built to support many log formats through pluggable parsers. The first stable round (v1.0)
read one format, Serilog's default plain-text template; the v1.x rounds added Serilog's structured
formats and custom templates, NLog, log4net and custom regular expressions, and remote hosts (§2, §8).

One app, built on Avalonia, runs on all three (§6.2). The requirements in §3 and §4 are written with the keys
and folders of Windows; §4.3 says where Linux and macOS differ.

### 1.1 Goals

- Open log files of several formats, with automatic format detection once more than one exists.
- Stay responsive on large files (hundreds of MB, hundreds of thousands of events).
- Make the common questions cheap to answer: *what errors happened, when, and what led up to them?*
- Show exceptions and (for structured formats) properties clearly, not as an unreadable text blob.
- Follow logs live while an app is still writing to them.
- Work fully offline with no telemetry, no services to install and no admin rights (the only network use
  is reading logs from remote hosts the user connects to, FR-O7).

### 1.2 Non-goals (v1)

- Not a log aggregation server (no Seq / Elasticsearch / Splunk replacement, no network ingestion).
- No editing, rewriting or deleting of log files — the viewer is strictly read-only.
- No alerting or dashboards.
- No masking / redaction of log content.
- No on-disk index or multi-GB file support in v1 (§6.3).

### 1.3 Target users

| User | Need |
|---|---|
| Developer | Debug a failing run locally; follow a request across log lines; inspect exceptions |
| Support / QA engineer | Open a log sent by a customer, find errors in a time window, export evidence |
| Ops engineer | Tail a rolling log on a server (via RDP or a mapped share) |

### 1.4 Constraints for v1.0

| Topic | Decision | Consequence |
|---|---|---|
| File size | Typically **1 MB – 30 MB** per file (≈ 10 k – 250 k events) | Whole file is parsed into memory; ~100 MB is the stress target (§5, §6.3). |
| Format | **Serilog plain text, default template** only | One built-in parser behind the format interface; no template editor in v1.0 (other formats and custom templates came in v1.x, §2). |
| Distribution | Portable single-file exe | No installer and no signing certificate. MSIX + winget later. |
| Data sensitivity | No masking | Exports include content verbatim. |

> **What the default template contains.** It writes only the timestamp, level, rendered message
> and exception — no `SourceContext`, structured properties or message template. Features that
> need those fields arrive with the structured formats (§2, §8).

## 2. Log formats

Every format is a parser behind one interface in `LogLens.Core` (§6.2). The grid, filters, search,
statistics and export work on the common `LogEvent` model and never special-case a format.

| # | Format | Example | Release |
|---|---|---|---|
| F1 | **Serilog plain text** (default output template) | `2026-11-13 10:15:32.123 +05:30 [INF] Order 42 shipped` | **v1.0** |
| F2 | Serilog compact JSON / CLEF | `{"@t":"2026-11-13T04:45:32.123Z","@mt":"Order {Id} shipped","@l":"Information","Id":42}` | v1.x structured formats |
| F3 | Serilog classic JSON | `{"Timestamp":"…","Level":"Information","MessageTemplate":"…","Properties":{…}}` | v1.x structured formats |
| F4 | Custom Serilog output templates | `{Timestamp:HH:mm:ss} {Level:u3} {SourceContext} {Message}` | v1.x structured formats |
| F5 | NLog text (default layout, or a custom layout) | `2026-11-13 08:00:04.8884\|WARN\|Shop.Payments\|Retry 2/3` | v1.x other loggers |
| F6 | log4net text (the usual conversion pattern, or a custom one) and XML (`XmlLayout`, `XmlLayoutSchemaLog4J`) | `2026-11-13 08:00:04,888 [12] WARN  Shop.Payments - Retry 2/3` | v1.x other loggers |
| F7 | Custom regular expression with named groups | `(?<timestamp>…) (?<level>\w+) (?<message>.*)` | v1.x other loggers |
| F8 | Microsoft.Extensions.Logging console (simple and JSON formatter) | `info: Shop.Orders[0]`, message on the lines below | v1.x .NET console logs |
| F9 | JSON lines of other loggers (pino, bunyan, winston, Logstash, ECS), or with named fields | `{"level":50,"time":1794542400000,"msg":"Order 42 failed"}` | v1.x JSON logs |
| F10 | Other loggers | — | Later |

### 2.1 Detection and parsing

- **FR-F1** Each file is read by one format, detected per file from its first ~50 non-empty lines
  (the format recognising the most lines wins; on a tie the JSON of .NET loggers, then log4net XML, then custom formats, then other
  JSON, then NLog, then log4net, then the .NET console, then the default Serilog template; the default template when nothing matches). The user can
  override it per tab
  (*View ▸ Format*); the choice is remembered with the tab. A live log that starts empty is detected
  from its first complete line; the next file of a rolling log keeps the detected format.
- **FR-F2** Plain-text parsing is template-driven: a Serilog output template, an NLog layout or a
  log4net conversion pattern is compiled to a regular expression for the first line of an event, or the
  user gives that expression directly (named groups `timestamp` or `date` + `time`, `message`, optional
  `level` and `exception`). Serilog's default template, NLog's default layout and log4net's usual pattern
  are built in; users add their own formats of any of these kinds in Settings, with a test line that shows
  what a format reads. Any property token (`{SourceContext}`, `${threadid}`, `%property{RequestId}`, a
  named group …) becomes a property of the event; the logger (`${logger}`, `%logger`, group `logger`) is
  the `SourceContext` property. Serilog's `{Properties}` is not supported.
- **FR-F3** **Multi-line events** (messages with newlines, stack traces) attach to the preceding
  event: any line that doesn't match the start-of-event pattern is a continuation line. An XML event runs
  from its `event` start tag to its end tag; one that is cut off or isn't well-formed is *Unparsed*.
- **FR-F4** Level mapping accepts full names (`Information`) and abbreviations (`INF`, `I`),
  case-insensitive, and other loggers' names (`TRACE`, `INFO`, `WARN`, `NOTICE`, `SEVERE`, `CRITICAL`,
  `trce`, `fail` …). Unknown levels are kept verbatim and shown with a neutral colour.
- **FR-F5** Lines that fail to parse are never dropped silently: they are shown as an *Unparsed*
  event carrying the raw text, which can be hidden.
- **FR-F6** Encoding: UTF-8 (with or without BOM) by default; UTF-16 detected by its BOM or, without one,
  by its zero bytes. A log that starts empty is detected from the first bytes written. The user can choose
  UTF-8, UTF-16 LE / BE, Windows-1252 or the system's code page (*View ▸ Encoding*); the choice is
  remembered with the tab and holds for the next files of a rolling log. Code pages are not guessed: bytes
  that aren't valid UTF-8 show as U+FFFD and a notice points at the choice.
- **FR-F7** **.NET console** (F8). *Simple:* an event starts with `level: category[eventid]`, after a
  timestamp if the app writes one; the scopes, message and exception are on the lines below, indented six
  spaces, or on the same line. *JSON:* `Timestamp`, `EventId`, `LogLevel`, `Category`, `Message`,
  `Exception`, `State` and `Scopes`. The category is `SourceContext`; the event id and the scopes' text are
  the `EventId` and `Scope` properties; the values of `State` and of the scopes are properties.
- **FR-F8** **Events without a timestamp** (the .NET console writes none by default) get no made-up one:
  the Time column shows "—", the timeline, *Go to time* and the statistics' time span leave them out, a
  time filter and `@t` comparisons don't match them, and a merged view keeps them after the event they
  follow in their file (at the start when there is none).
- **FR-F9** **Other JSON logs** (F9): one object per line. Time (`time`, `timestamp`, `ts`,
  `@timestamp`), level (`level`, `severity`, `log.level`), message (`msg`, `message`), exception and logger
  are read from the usual names, or from the names a custom *JSON* format gives; every other field is a
  property. A time is ISO 8601 or Unix seconds or milliseconds; a level is a name or a pino / bunyan number.
  A time or level that can't be read stays a property and is not guessed. Detected when a line has two of
  time, level and message.

## 3. Functional requirements

> **Plain-text applicability.** For F1 files the grid shows Time, Level, Message and Source (file);
> the query bar supports `@l`, `@t`, `@m`, `@x` and text operators; statistics group by a
> *normalised message* (numbers, GUIDs and quoted values replaced by placeholders). Property-based
> features (properties pane, property filters, a *Source Context* column) need a format that writes
> properties: JSON, or a template, layout, pattern or expression that names some.

### 3.1 Opening files

- **FR-O1** Open via File ▸ Open, drag-and-drop, command-line argument / *Open with*, and a recent
  files list.
- **FR-O2** Open several files at once, each in its own tab.
- **FR-O3** **Open folder**: list matching files (default `*.txt;*.log;*.json;*.clef`) and pick one
  or many.
- **FR-O4** **Merge view**: combine several files into one chronologically ordered stream with a
  *Source* column.
- **FR-O5** Files being written by another process open without error (`FileShare.ReadWrite |
  Delete`). The viewer never takes an exclusive lock, and on Linux and macOS no lock at all: .NET would
  lock every file it opens there, so logs are opened without it.
- **FR-O6** `--merge` on the command line opens the files given as one merged view (FR-O4).
- **FR-O7** **Remote hosts**: *File ▸ Open from remote host* (Ctrl+Shift+R) lists saved hosts — SSH hosts,
  read over SFTP, and Windows shares (only on Windows; elsewhere saved ones are listed as not available and
  the share is mounted and opened as a folder) — plus the hosts in `~/.ssh/config`, with a filter on name, address,
  user and port, and *Duplicate* to add a host from another's details; after connecting, the user browses
  the host's folders and ticks files to open in tabs or merge. A remote file is identified by
  `sftp://user@host[:port]/path` wherever a local path goes (tabs, recent files, the session, bookmarks, the
  command line) and tails, refreshes and bookmarks like a local one; it is polled every second, and a host
  that stops answering shows *Reconnecting…* until reading resumes where it stopped. Connections are shared
  per login and re-established quietly with the credentials of the first connect. SSH host keys are checked
  against `~/.ssh/known_hosts` (read only) and keys accepted in LogLens: an unknown key is shown with its
  fingerprint and must be accepted, a changed or revoked key is refused before any password is sent.
  Passwords and key passphrases are kept in memory only and never written. ssh-agent / Pageant, `ProxyJump`
  and host certificates are not supported.

### 3.2 Event list

- **FR-G1** Virtualised grid, one row per event, columns *Time, Level, Message, Source*. Columns
  can be hidden and resized; the layout is remembered.
- **FR-G2** Level shown as a coloured badge with text: Verbose, Debug, Information, Warning, Error,
  Fatal. Colours meet WCAG AA in light and dark themes.
- **FR-G3** Oldest first by default; *Newest first* as an option.
- **FR-G4** Multi-select; Ctrl+C copies rows as tab-separated text, Ctrl+Shift+C as raw lines.
- **FR-G5** Timestamps shown *as logged*, *local* or *UTC*, with a selectable format; relative
  times (since the previous / selected event) as a toggle. In the default format, a log whose events
  all fall on one day (in the zone shown) lists the time only, with the date in the column header.
  Copy, export and screen reader names keep the full timestamp.
- **FR-G6** *Wrap long messages* toggle. Every row keeps the same height.
- **FR-G7** *Go to event #* and *Go to time*.

### 3.3 Event detail pane

The pane has three views: **Event**, **Statistics** (§3.7) and **Bookmarks** (FR-N1). The Event view is
one scrolling page holding FR-D1 … FR-D5, so a stack trace needs no extra click. Picking a row (click,
movement key or screen reader) shows the Event view; a selection moved by Find, Go to or bookmarks keeps
the view, and a hidden pane stays hidden.

- **FR-D1** Full message (selectable, copyable).
- **FR-D2** The exception with its stack trace, when the event has one; *Copy exception*.
- **FR-D3** The original line(s) exactly as in the file, in a collapsible *Raw text* section.
- **FR-D4** Metadata: file name, line / byte offset, event number.
- **FR-D5** *(structured formats)* Message template and a properties table with *Filter to this
  value* / *Exclude this value*.
- **FR-D6** The pane can be resized (drag or arrow keys) and hidden (*Hide details* / *Show
  details* beside the level buttons, *View ▸ Details pane*, Ctrl+D); both are remembered per PC, not
  exported. Statistics and Bookmarks show a hidden pane.

### 3.4 Filtering and search

- **FR-S1** **Level filter**: per-level toggles with live counts, and a *minimum level* pick. The
  toggles are neutral so their severity stripes stand out; an off toggle is faded, struck through and
  has no stripe.
- **FR-S2** **Time filter**: last N minutes, ± N seconds around the selected event, custom range.
- **FR-S3** **Find**: case, whole word, regex, include exception text; matches highlighted; F3 /
  Shift+F3; *only matches* with ± context events.
- **FR-S4** **Query bar** with a small expression language: `= != < <= > >=`, `and or not`, `in`,
  `like`, `contains`, `startswith`, `exists()`, fields `@l @t @m @x @mt`, and properties by name
  (`RequestId`, a dotted path such as `Http.Status`, or `@p['Any name']`). Plain text (`payment failed`)
  finds the events whose message or exception contains it, ignoring case; in quotes it is a term that
  combines with others (`'payment failed' and @l >= 'Error'`). Text that may be meant as an expression
  (a comparison, parenthesis, field, quote, `and` / `or`, a leading `not`, or a word operator after the
  first word) is never searched for: it shows its error and says to use quotes. Errors shown inline with
  their position; an invalid query keeps the last valid one applied, except text that turns out to be
  the start of an expression. While typing, a list suggests
  fields (built-in ones and the property names seen in the log), operators, common values and
  `and` / `or`. Up and Down move, Enter or Tab accepts, Esc closes the list before it clears the query,
  and Enter with no line highlighted applies the query. Names and values are read off the UI thread and
  capped (200 names, 50 values each, 100 characters a value).
- **FR-S5** **Quick filters** from the context menu: show / hide events like this one, show only /
  hide this level, ±30 s around this event.
- **FR-S6** **Hide rules**: saved queries whose matches are left out of every log, with a one-click
  bypass.
- **FR-S7** **Saved filters**: name and recall a query and level choice.
- **FR-S8** Filtering and search run off the UI thread, are cancellable and never block the UI.

### 3.5 Live tail

- **FR-T1** *Tail* toggle appends new events as they are written (file watcher plus polling).
- **FR-T2** Auto-scroll while at the newest event; scrolling away shows an *"N new events"* button.
- **FR-T3** **Rolling files**: follow the next file of a rolling log (`log20261113.txt` →
  `log20261114.txt`). Only the date, the size-roll number or the counter of the name may differ, so another log in
  the folder (`log-errors-20261113.txt`) is never taken for it; a short number joined to a word (`server1.log`) is part
  of the name. Every file that appears while following is read in its turn; of the later files that are there when
  following starts, only the latest is read. A truncated or replaced file is re-read from the start.
- **FR-T4** Active filters apply to incoming events.
- **FR-T5** Pause / resume; events keep buffering while paused.
- **FR-T6** A partial last line is held back until its newline arrives.
- **FR-T7** With tail off, *Refresh* (F5) reads what was written since the file was opened.
- **FR-T8** A log that is rotated by renaming or copying it (`app.log` → `app.log.1`) keeps its events: the old file is
  recognised in the same folder by its content, the rest of it is read, and the new file continues the list. When it is
  not found there (truncated in place, moved to another folder, compressed), FR-T3 applies and the file is read again.

### 3.6 Navigation

- **FR-N1** **Bookmarks** (Ctrl+F2, F2 / Shift+F2), listed in the detail pane's Bookmarks view, remembered per file.
- **FR-N2** **Timeline** above the grid: event counts over time by level, and under the bars a mark
  for the worst level (Warning, Error or Fatal) of each slice, longer for worse levels; drag to filter
  a range. Shown by default; *View ▸ Timeline* hides it.
- **FR-N3** Next / previous warning or error (Ctrl+E / Ctrl+Shift+E).
- **FR-N4** **Find all events containing** a text, across every file of a merged view.

### 3.7 Statistics

- **FR-X1** A view of the detail pane for the filtered set: totals, per-level counts, time span, most frequent messages
  and exceptions (grouped by normalised message).
- **FR-X2** Clicking a row filters to it.

### 3.8 Export

- **FR-E1** Export the filtered events (or the selection) to CSV, JSON lines, self-contained HTML,
  the original lines, or a Markdown table.

### 3.9 Settings

- **FR-P1** Theme: Light, Dark, Follow system.
- **FR-P2** Font family and size for log text (Inter bundled by default), row density.
- **FR-P3** Timestamp zone and format, tail by default, reopen last session's tabs.
- **FR-P4** Hide rules, saved filters, export / import settings for another PC.
- **FR-P5** Per-user *Open with* registration for `.log`, `.clef` (optionally `.txt`, `.json`). On Linux
  it writes `applications/loglens.desktop`, an icon and, for `.clef`, a MIME type to `$XDG_DATA_HOME`, and
  *Remove* deletes them. `mimeapps.list` is not touched, so a default program that is set for a type stays;
  for a type without one the desktop may choose LogLens. On macOS the app bundle declares the file types.
- **FR-P6** `--data-dir <folder>` keeps all settings and state in that folder (portable use).
- **FR-P7** The Settings dialog lists its sections and shows one at a time, with one Save and Cancel
  for all of them; nothing is applied until Save. If any section has an error, Save opens that section
  and moves the focus to the field.

## 4. User interface

### 4.1 Layout

```
┌──────────────────────────────────────────────────────────────────────────────┐
│ [orders-20261113.txt ×] [api-20261113.txt ×] [+]                     ─ □ ×   │
├──────────────────────────────────────────────────────────────────────────────┤
│ File  View  Filter  Tools  Help                                               │
│ Query: [ @l >= 'Warning' and @m like '%payment%'      ]  [?]  [Tail ▶] [⟳]    │
│ Levels: [V] [D] [I 18,402] [W 311] [E 27] [F 1]   Time: [All ▾]  [Saved ▾]    │
│ [Only: Payment failed for order # ×]  Clear filters      (only while filtering)│
├──────────────────────────────────────────────────────────────────────────────┤
│ ▁▁▂▁▁▃▁▁▁▁▇▂▁▁▁▁▁▁▁▂▅▁▁▁▁▁▁▁   (timeline, drag to select a range)            │
├───────────────────────────────────────────────────────────┬──────────────────┤
│ Time          Lvl  Message                                │ Event Stats Marks│
│ 10:15:32.123  INF  Order 42 shipped                       │ ERR 10:15:33.002 │
│ 10:15:32.410  WRN  Retry 2/3 for payment gateway          │ Payment failed … │
│▌10:15:33.002  ERR  Payment failed for order 42            │ Exception  [Copy]│
│ 10:15:33.100  INF  Order 43 shipped                       │ ▸ Raw text       │
├───────────────────────────────────────────────────────────┴──────────────────┤
│ 18,741 of 18,741 events · 27 errors · Serilog text · UTF-8 · ● Live           │
└──────────────────────────────────────────────────────────────────────────────┘
```

The query row keeps Tail and Pause / Refresh in view at any width; the level row wraps rather than
scrolls; the line of quick-filter chips and *Clear filters* is there only while something filters.

### 4.2 UX requirements

- **UX-1** Keyboard-first: Ctrl+O open, Ctrl+F find, F3 / Shift+F3, Ctrl+G go to, Ctrl+L query bar,
  Ctrl+T tail, Ctrl+D details pane, Ctrl+W close tab, Esc clears, F1 shortcut list. On Linux and macOS the keys the
  desktop needs itself are left to it, see §6.6.
- **UX-2** Empty state on launch: drop zone, recent files and an *Open* button.
- **UX-3** Useful error states: file not found, access denied, "0 events parsed — check the format",
  query errors with their position. When the filters leave nothing, list each filter in force with a
  button to remove just that one, *Clear filters*, and how many events each hides on its own (counted
  off the UI thread, and left out if that would take longer than the NFR-4 target).
- **UX-4** Large files load in the background with progress and cancel; the grid is usable as soon
  as the first rows are parsed.
- **UX-5** Accessibility: full keyboard navigation, UI Automation names, a screen-reader-friendly
  grid, 4.5:1 text contrast, level never conveyed by colour alone.
- **UX-6** Per-monitor DPI and high-contrast mode. The Avalonia app follows the contrast setting of macOS
  and Windows; Avalonia does not report the one of Linux desktops.
- **UX-7** Fluent look: Fluent controls, a tab strip below the menu (on macOS the menu is the system's menu
  bar), a notice bar for non-blocking errors.
- **UX-8** Small windows and touch: the window opens at 1280 × 800 DIPs (not pixels), within the monitor's
  work area, and cannot be made smaller than 640 × 420 DIPs; Tail, Pause and Refresh keep one place at the
  right of the filter bar; dialogs shrink with the window instead of running out of sight; a finger or pen
  drags the event list, and a tap selects a row.

### 4.3 Differences on Linux and macOS

*Met* means the requirement holds as written, with the keys and folders of the platform (§6.5, §6.6). It was
checked on Linux with the automated tests and on a virtual X display; nothing was tried on a real Mac (§7).

| Requirements | State | Differences and reasons |
|---|---|---|
| FR-F1 … FR-F6 | Met | The parsers are shared. |
| FR-O1 … FR-O6 | Met | Files and folders dropped together open the files, then offer the first folder's logs. |
| FR-O7 | Met, except Windows shares | Shares are a Windows feature: saved ones are listed as not available. Mount the share and open the folder. |
| FR-G1 … FR-G7 | Met | In a narrow list the Context and Source columns give way to the message. |
| FR-D1 … FR-D6 | Met | |
| FR-S1 … FR-S8 | Met | |
| FR-T1 … FR-T7 | Met | File watching does not see changes made by other machines on a network mount; polling does. |
| FR-N1 … FR-N4, FR-X1, FR-X2, FR-E1 | Met | |
| FR-P1 … FR-P4, FR-P6, FR-P7 | Met | |
| FR-P5 | Met | Linux registers with the desktop; on macOS the app bundle declares the file types, so there is no *Register*. |
| UX-1 | Met | Keys as in §6.6. |
| UX-2 … UX-4 | Met | |
| UX-5 | Met, screen readers untried | Names and 4.5:1 contrast are tested. Screen readers get the names over AT-SPI (Linux) and VoiceOver (macOS), which nobody has listened to yet. |
| UX-6 | Partly | Scaling is the desktop's. High contrast follows macOS and Windows; Avalonia does not report the setting of Linux desktops. |
| UX-7 | Met | |
| UX-8 | Met, touch untried | |
| NFR-1 … NFR-7 | See §5.1 | NFR-5 is missed. |
| NFR-8 … NFR-10, NFR-12 | Met | |
| NFR-11 | Met, with libraries beside the executable | A folder with the executable and the native libraries of Skia and HarfBuzz (§6.1). |

## 5. Non-functional requirements

| ID | Requirement | Target |
|---|---|---|
| NFR-1 | Cold start to interactive window | < 2 s on a mid-range laptop |
| NFR-2 | Open a 30 MB file (≈ 250 k events) | Fully parsed and browsable < 1 s |
| NFR-3 | Stress: 100 MB file | Fully parsed < 5 s; UI responsive while loading |
| NFR-4 | Level / text filter over 250 k events | < 300 ms |
| NFR-5 | Memory for a 30 MB file | < 250 MB working set |
| NFR-6 | Scrolling | Smooth with up to 1 M rows |
| NFR-7 | Live tail latency | New event visible ≤ 1 s after being flushed |
| NFR-8 | Robustness | Never crash on malformed input; parse errors contained per line |
| NFR-9 | Privacy | No telemetry, and no network calls except the read-only SSH/SFTP connections the user starts to hosts they chose (FR-O7); logs are never sent anywhere |
| NFR-10 | Security | Read-only access; regex timeouts; JSON depth / size limits; no code execution from log content |
| NFR-11 | Installation | Portable self-contained single-file exe, no admin rights |
| NFR-12 | Diagnostics | The viewer's own log and crash reports in the `logs` folder of §6.5 |

### 5.1 Measured on Linux

`build/measure-perf-desktop.py` on the published `linux-x64` package, 2026-12-28: a virtual machine with 4
processor cores and Xvfb, which draws on the processor. The synthetic logs hold more events than the targets
assume (30 MB = 336 k events, 100 MB = 1.12 M). Times of the list are from the input to the first changed pixel.

| ID | Target | 30 MB | 100 MB |
|---|---|---|---|
| NFR-1, start to a shown window | < 2 s | 0.45 – 0.6 s (warm file cache) | |
| NFR-2 / NFR-3, log read | < 1 s / < 5 s | 0.9 s (1.4 s after the start) | 2.6 s (3.1 s after the start) |
| NFR-4, text filter | < 300 ms | 20 ms | 20 ms |
| NFR-5, resident memory 3 s after loading | < 250 MB | **310 MB** (peak while reading 480 MB) | 550 MB (peak 890 MB) |
| NFR-6, page down / jump to the end (median) | smooth | 21 ms / 12 ms | 21 ms / 12 ms |
| NFR-7, appended line to drawn event (median, worst) | ≤ 1 s | 14 ms, 18 ms | 0.1 – 0.6 s, up to **1.9 s** in one run |

- **NFR-5 is missed.** An empty window already takes about 190 MB (the .NET runtime, Avalonia and Skia), and a
  30 MB log is 60 MB of text once decoded, plus its events. Meeting the target needs another way of holding a log.
  LogLens collects what reading left behind a second after a large log has loaded, which saves about 150 MB.
- **NFR-7 at 100 MB** varies from run to run: a new line waits while the timeline is recounted over a million events.

### 5.2 Measured on Windows

`build/measure-perf.ps1` on the published `win-x64` exe, 2026-12-28, on a Windows 11 desktop.

| ID | Target | 30 MB | 100 MB |
|---|---|---|---|
| NFR-1, start to a shown window | < 2 s | 0.9 s | 0.9 s |
| NFR-2 / NFR-3, log read | < 1 s / < 5 s | 0.5 s | 1.4 s |
| NFR-5, working set after loading | < 250 MB | **356 MB** | **605 MB** |
| NFR-6, one page down (p95) | smooth | 4 ms | 3 ms |
| NFR-7, appended line to listed event (p95) | ≤ 1 s | 0.5 s | 0.45 s |

## 6. Technical design

### 6.1 Stack

| Concern | Choice |
|---|---|
| Language / runtime | C# on .NET 10 (LTS); SDK pinned in `global.json` |
| UI | Avalonia 12 with its Fluent theme; on Linux X11, or Wayland through XWayland |
| Event list | Custom `LogGrid`: a pool of row visuals plus a `ScrollBar`; scroll and selection maths in Core (`GridViewport`, `SelectionModel`). Not `ListView`, whose scroll extent overflows above ~127 k rows at 150 % scaling |
| Pattern | MVVM with `CommunityToolkit.Mvvm`, DI with `Microsoft.Extensions.DependencyInjection` |
| Query language | Hand-written lexer / parser compiled to a predicate |
| Self-diagnostics | Serilog with the file sink |
| Remote hosts | SSH.NET for SSH/SFTP (FR-O7); Windows shares through the file system |
| Tests | xUnit with plain `Assert`; the Avalonia UI also with `Avalonia.Headless` |
| Packaging (Windows) | Unpackaged, self-contained, single-file exe (x64 and Arm64) with the native libraries inside it, not compressed (NFR-1); winget, and MSIX for the Microsoft Store |
| Packaging (Linux) | `.tar.gz` and `.deb` for x64 and Arm64: one self-contained executable with the native libraries of Skia and HarfBuzz beside it, nothing unpacked at run time; the desktop entry, MIME type and icon in `share`. glibc 2.27 or later |
| Packaging (macOS) | `.dmg` for Apple silicon and Intel with `LogLens.app`, built the same way; signed ad hoc, or with a Developer ID and notarised when the release has the certificate. macOS 14 or later |

### 6.2 Architecture

```
┌──────────────────────── LogLens.Desktop (Avalonia) ───────────────────┐
│ MainWindow · tabs · LogGrid · detail pane · query bar · timeline      │
└───────────────▲───────────────────────────────────────────────────────┘
┌───────────────┴──────────── LogLens.ViewModels ───────────────────────┐
│ LogViewModel (filtering, search, tail, bookmarks, analysis, export)    │
└───────────────▲───────────────────────────────────────▲───────────────┘
┌───────────────┴──────────────┐   ┌────────────────────┴───────────────┐
│ LogLens.Core (no UI / OS)    │   │ LogLens.Infrastructure              │
│ LogEvent model · format      │   │ File loading and tailing · folder   │
│ parsers · query engine ·     │   │ scan · settings / state stores ·    │
│ filtering · analysis ·       │   │ diagnostics · single instance ·     │
│ export writers               │   │ Open with registration · SSH/SFTP   │
│                              │   │ remote hosts                        │
└──────────────────────────────┘   └─────────────────────────────────────┘
```

Solution layout: `src/LogLens.Core`, `src/LogLens.Infrastructure`, `src/LogLens.ViewModels` and
`src/LogLens.Desktop`, with test projects under `tests/` and sample logs under `samples/`.

**Views.** Logic stays out of code-behind: what can be written below the UI is, with unit tests, and
headless tests cover the views.

**Formats.** A format is a parser in Core that turns chunks of text into `LogEvent`s, can be
re-fed incrementally while tailing, and declares which fields it fills (properties, template,
source context). Loading, filtering and the UI only see the common model, so adding a format is
adding a parser and its tests.

### 6.3 File-size strategy

1. **Background load**: open with `FileShare.ReadWrite | Delete`, read in chunks on a worker, split
   into events and publish them to the UI in batches.
2. **Filtering and search** run over the in-memory list and produce an index array; the grid binds
   to a view over that array, so filtering never copies events.
3. **Tail** remembers the last byte offset, reads only new bytes, holds back an incomplete last
   line, and appends in coalesced batches.
4. Long work takes a `CancellationToken`; a new filter replaces the previous pass.
5. Designed for ~100 MB (NFR-3). An on-disk index is not built in v1.

### 6.4 Core data model

```csharp
record LogEvent(
    long Id,                      // sequential within the document
    string SourceFile,
    long Offset, int Length,      // raw text lives in a shared text store
    DateTimeOffset Timestamp,
    LogLevel Level,               // Verbose..Fatal, Unknown, Unparsed
    string Message,
    string? Exception,
    string? MessageTemplate,      // structured formats only
    IReadOnlyDictionary<string, LogValue>? Properties);
```

### 6.5 Storage locations

| Data | Windows | Linux | macOS |
|---|---|---|---|
| Settings, saved filters, hide rules, column layout: `settings.json` | `%APPDATA%\LogLens` | `~/.config/LogLens` | `~/Library/Application Support/LogLens` |
| Recent files, bookmarks, open tabs: `state.json` | `%APPDATA%\LogLens` | `~/.config/LogLens` | `~/Library/Application Support/LogLens` |
| Diagnostics log and crash reports: `logs` | `%LOCALAPPDATA%\LogLens` | `~/.local/state/LogLens` | `~/Library/Application Support/LogLens` |

On Linux `XDG_CONFIG_HOME` and `XDG_STATE_HOME` replace `~/.config` and `~/.local/state`. On Linux and
macOS the folders and the settings are readable by the user only, and the settings folder also has the
lock file of the running instance. With `--data-dir <folder>` all of these live in `<folder>/LogLens`.

### 6.6 Linux and macOS desktops

**Shortcuts** are those of Windows, with these differences:

| Action | Linux | macOS | Why |
|---|---|---|---|
| All with Ctrl, except switching tabs | Ctrl | Cmd | The platform's modifier; Cmd+Tab switches between apps |
| Toggle bookmark | Ctrl+B | Cmd+D | KDE and Xfce switch workspaces with Ctrl+F2; browsers on macOS bookmark with Cmd+D |
| Next / previous bookmark | F2 / Shift+F2 | Cmd+B / Shift+Cmd+B | Function keys of a Mac keyboard change volume, brightness and the like |
| Next / previous match | F3 / Shift+F3 | Cmd+G / Shift+Cmd+G | As above, and what every Mac app uses |
| Go to | Ctrl+G | Cmd+J | Cmd+G finds the next match |
| Refresh | F5 | Cmd+R | Function key |
| Details pane | Ctrl+D | Cmd+I | Cmd+D bookmarks |
| Shortcut list | F1 | Cmd+/ | Function key; Shift+Cmd+/ belongs to the system |

An input method can take more keys while a text box has the focus: fcitx has Ctrl+Shift+F, older versions of
IBus have Ctrl+Shift+E. The menu has the same commands.

**macOS.** The menu of the window becomes the menu bar of the system (`NativeMenuBar`), with About, Settings
and Quit in the application menu. Files opened in the Finder arrive as events, also while LogLens runs.
Closing the window quits the app.

**A second launch** hands its files over and asks the window manager to bring the window to the front, with
the current time of the X server (`X11Focus`), as the request would otherwise look older than what the user
did last. On Wayland this goes through XWayland. The window manager may still only mark the window.

## 7. Testing & quality

- **Parser tests** against sample files: multi-line stack traces, abbreviated levels, timestamps with
  and without offset, Unicode, empty lines, an incomplete last line, very long messages.
- **Query tests**: grammar, precedence, type coercion, invalid queries.
- **Tail tests**: a concurrent writer, truncation, replacement, partial lines.
- **UI tests**: the Avalonia views on a headless platform, with rendered frames to look at.
- **Performance tests**: synthetic 30 MB and 100 MB logs checked against NFR-2 … NFR-5.
- **Manual checks** per release: keyboard-only walkthrough, Narrator, light / dark, the published
  exe started from an empty folder.

- **Package tests**: `build/test-package.ps1` checks the contents of the packages for Windows, Linux and macOS, starts LogLens
  from an empty folder and opens a log in it, in CI and before a package is attached to a release.
- **Manual checks on a Mac**, which nothing else covers:
  - A downloaded package: *Open Anyway* starts it, the Finder shows the icon, `.clef` files open in LogLens, and
    *Open With* offers it for `.log`, `.txt` and `.json` without making it their default.
  - The menu bar: File, Edit, View, Navigate, Window and Help; ticks and disabled items follow the log in
    front; *Recent files* and *Format* are filled; everything is off while a dialog is open.
  - The application menu: About LogLens, Settings (Cmd+,), Hide (Cmd+H), Quit (Cmd+Q). Quit with a dialog
    open. Cmd+M and Zoom.
  - Each shortcut of the shortcut list runs once, in particular Tail (Cmd+T), Cmd+/ and Ctrl+Tab. Cmd+C,
    Cmd+V, Cmd+X, Cmd+A and Cmd+Z work in text boxes. Option types its characters.
  - Files opened from the Finder and dropped on the Dock icon: while LogLens is closed, open, minimized and
    hidden. A click on the Dock icon brings a minimized window back.
  - *Increase contrast* in the system settings, in light and dark, switched while LogLens runs.
- **Manual checks on Linux** (GNOME and KDE, X11 and Wayland): *Register*, then open a `.log` and a `.clef`
  file from the file manager while LogLens is closed, open and minimized; the window has the icon and name
  of the entry in the dock; *Remove* takes LogLens out of the menu.

- **Manual checks on Windows**, which the package tests don't cover:
  - `build/publish.cake`, the published exe started from an empty folder, and `build/measure-perf.ps1`.
  - Narrator on the rows and the Time column header; Copy and Copy original lines; export, also of a selection
    while a log is tailed; bookmarks with notes; the Open folder dialog; *Open with* register and remove.
  - A second launch hands its file to the running one, which comes to the front; the session reopens, also with
    a host that can't be reached; rolling logs are followed; Windows shares and SSH hosts open.
- **Not yet checked on any machine**: screen readers (Narrator, Orca, VoiceOver), touch, fractional scaling, a network
  mount that disconnects while a log on it is tailed, and macOS performance.

## 8. Roadmap

Each release is usable on its own and is published on GitHub with a portable exe. The rounds below are
planning rounds; the version numbers of the published releases come from release-please, so *Shipped in* says
which release carried each round.

| Release | Scope | Outcome | Shipped in |
|---|---|---|---|
| **v0.1** – Read & show | Solution, DI, theming, format interface with the Serilog text parser (multi-line exceptions), file loading, virtual grid, detail pane (message, exception, raw), level colours, open by dialog / drag-and-drop / command line, single-file publish | Open any Serilog default-template log and browse it | 1.0.0 |
| **v0.2** – Find things | Level and time filters, find bar, query bar, quick filters, go to event / time, next / previous warning or error | Answer "what went wrong at 10:15?" | 1.1.0 |
| **v0.3** – Live logs | Background load with progress, tail, refresh, rolling files, single instance, recent files, reopen last session | Usable as a tail tool | 1.1.0 |
| **v0.4** – Many logs | Tabs in the title bar, open folder, merge view, bookmarks, find all containing | Follow a request across files | 1.1.0 |
| **v0.5** – Analyse & export | Timeline, statistics, export, relative time column, newest first, wrapped messages, column layout | Feature-complete for Serilog text | 1.1.0 |
| **v1.0** – Polish & ship | Settings dialog, saved filters, hide rules, settings export / import, Open with, `--data-dir`, crash reports, first-run hints, accessibility pass | First stable release | 1.1.0 |
| **v1.x** – Structured formats | CLEF and classic JSON with auto-detect and a per-tab override, properties pane and property filters, Context column, custom templates | Structured logs | 1.1.0 |
| **v1.x** – Other loggers | NLog, log4net, custom regex | Logs not written by Serilog | 1.2.0 |
| **v1.x** – Remote hosts | Open logs over SSH / SFTP and Windows shares; remote tail | Logs on servers without RDP | 1.2.0 |
| **v1.x** – Linux and macOS | A second front end on Avalonia beside the WinUI app, with the same features (§4.3); packages for `linux-x64`, `linux-arm64`, `osx-x64` and `osx-arm64` | LogLens on every desktop | Next release |
| **v1.x** – One app | The Avalonia app replaces the WinUI app on Windows too | One code base for the UI | Next release |
| **v1.x** – .NET console logs | Microsoft.Extensions.Logging console, simple and JSON; events without a timestamp | Logs of ASP.NET Core and worker services | Next release |
| **v1.x** – log4net XML | log4net's XML layouts, the log4j schema included | Logs written as XML | Next release |
| **v1.x** – JSON logs | JSON lines with the usual field names, and custom formats that name the fields | Logs of Node.js, Java and other JSON loggers | Next release |

## 9. Open items

- **Licences of bundled parts (to be decided before the next release).** The downloads for every platform contain
  the parts of two
  notices whose terms are doubtful beside GPL-3.0: `Avalonia-NOTICE.md` lists code of the Silverlight Toolkit under
  the Microsoft Public License, and `SkiaSharp-THIRD-PARTY-NOTICES.txt` lists the Adobe DNG SDK under Adobe's own
  agreement, which includes an indemnity clause for commercial distribution. Both facts are in the shipped notices;
  whether the parts are in the binaries and what follows has not been assessed. No licence exception has been added.
- NFR-5 on every platform (§5.1, §5.2).
- The Windows exe and the Store package come without the `licenses` folder that the Linux and macOS packages have.

## 10. Future ideas

- `.zip` / `.gz` archive support.
- Diff two time ranges or two files ("good run vs bad run").
- Pattern clustering of unstructured messages.
- *Open in Seq* link; copy an event as a GitHub issue.

## 11. v1 acceptance checklist

- [ ] Opens default-template Serilog files of 1–30 MB with zero dropped lines.
- [ ] Multi-line exceptions display as one event with a formatted stack trace.
- [ ] Filtering by level, time range and text (including regex) works and shows live counts.
- [ ] The query bar parses the documented grammar and reports errors inline.
- [ ] A 30 MB file is fully parsed in < 1 s; a 100 MB file stays responsive while loading.
- [ ] Tail follows a file written by another process, survives rotation, and never shows half lines.
- [ ] Merge view orders events from ≥ 3 files chronologically with a Source column.
- [ ] Export of the filtered set produces valid CSV / JSON / HTML.
- [ ] Light / dark themes, DPI scaling and keyboard-only operation verified.
- [ ] The portable exe runs on a clean Windows 10 1809+ and Windows 11 machine without admin rights.
- [ ] No network traffic (unless a remote host is opened, FR-O7) and no file modified.
