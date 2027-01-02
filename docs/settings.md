# Settings

[User guide](../README.md#using-loglens) · [Linux and macOS shortcuts and paths](platforms.md)

*File ▸ Settings…* (Ctrl+,) holds everything that is not a View option. Its sections are listed on the
left and shown one at a time. Nothing changes until you press *Save*, which saves every section; if
something is wrong, it opens that section and puts you in the field to fix.

- **Appearance**: light or dark theme, or follow Windows; the font and size of the log text (Inter comes
  with LogLens; type the name of any installed font); comfortable or compact rows.
- **Timestamps**: show times as logged, in this PC's time zone or in UTC, in any .NET date and time
  format (for example `HH:mm:ss.fff`; a preview shows the result). The time filter, the query bar's
  `@t`, the timeline and *Go to* read times in the zone shown, so what you type matches what you see.
  The detail pane always adds the offset.
- **Opening and following**: reopen last time's tabs at start-up (on by default), and start every file
  you open with tail on.
- **Formats**: add the format your app writes its logs in, under a name, and say what it is written
  as. Paste a line from the log to check what the format reads from it. Custom formats are tried when a
  file opens and offered under *View ▸ Format*.
  - A **Serilog output template**, for example
    `{Timestamp:HH:mm:ss} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}`. Any property token
    (`{SourceContext}`, `{ThreadId}`, `{RequestId}` …) becomes a property you can filter on; `{Properties}` is
    not supported.
  - An **NLog layout**, copied from `NLog.config`, for example
    `${longdate} [${threadid}] ${level:uppercase=true} ${logger}: ${message} ${exception:format=tostring}`.
    `${longdate}`, `${date}`, `${shortdate}` and `${time}` are the time (with `format=` and `universalTime=true`),
    `${logger}` is `SourceContext`, and other renderers become properties (`${event-properties:item=RequestId}`
    is `RequestId`, `${threadid}` is `ThreadId`).
  - A **log4net conversion pattern**, for example `%date{ABSOLUTE} [%thread] %-5level %logger - %message%newline`.
    `%date` / `%utcdate` (`{ISO8601}`, `{ABSOLUTE}`, `{DATE}` or a .NET format) are the time, `%logger` is
    `SourceContext`, and other conversions become properties (`%thread` is `Thread`, `%property{RequestId}` is
    `RequestId`).
  - A **regular expression** for the first line of an event, with named groups: `timestamp` (or `date` and
    `time`) and `message` are required, `level` and `exception` are optional, `logger` is `SourceContext`, and
    any other group becomes a property, for example
    `^\[(?<timestamp>[^\]]+)\] (?<level>\w+)\s+(?<logger>\S+) :: (?<message>.*)$`. The time can be written in
    any common way.
  - **JSON field names**, for a log with one JSON object per line and other names than the usual ones, for
    example `time=when, level=lvl, message=event.text, exception=trace, context=module`. Name only what
    differs: the rest keep the [usual names](opening-logs.md#event-list-and-formats). A dot reaches into an
    object. Such a format is detected when a line has two of the time, the level and the message; otherwise
    pick it under *View ▸ Format*.

  In every text format, lines that don't start an event (stack traces, wrapped messages) belong to the event
  above them.
- **Hide rules**: add, name, switch off or delete them. A rule with a mistake is marked and has to be
  fixed (or switched off) before saving.
- **Open with**: *Register* adds LogLens to Explorer's *Open with* menu for `.log` and `.clef` (and, if you
  tick them, `.txt` and `.json`) for your Windows user only: no administrator rights, and your default
  programs stay as they are. *Remove* takes it out again. After moving or updating the exe, register
  again.
- **Settings file**: *Export…* saves your settings to a file and *Import…* loads one, to set up another
  PC the same way. The column layout stays with each PC.

*Help ▸ Keyboard shortcuts* (F1) lists every shortcut, and *Help ▸ Show the first-run hints again*
brings back the two tips shown the first time a log is open.

| Shortcut | Action |
|---|---|
| Ctrl+, | Settings |
| F1 | Keyboard shortcuts |
