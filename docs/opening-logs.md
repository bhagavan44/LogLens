# Open and inspect logs

[User guide](../README.md#using-loglens) · [Linux and macOS shortcuts and paths](platforms.md)

**Open logs** with *File ▸ Open* (Ctrl+O, several files at once if you like), by dropping files on the
window, from *File ▸ Recent files* or the list on the start screen, or from the command line
(`LogLens.exe C:\logs\app.txt`). Each file opens in a **tab** of its own; opening a file
that is already open brings its tab to the front. Ctrl+Tab / Ctrl+Shift+Tab switch tabs, Ctrl+W closes
one, drag a tab to reorder, and right-click a tab for *Close other tabs*. Files that another program is
still writing open without blocking it. Large files load in the background: the first rows show at
once, the status bar shows the progress, and *Stop* ends the load and keeps what was read.

**Open folder** (Ctrl+Shift+O, or drop a folder on the window) lists the log files in a folder
(`*.txt;*.log;*.json;*.clef` by default; change the pattern, or include subfolders) so you can pick
the ones you want and open them in tabs, or merge them.

A **merged view** (*Open folder ▸ Merge into one view*, or *File ▸ Merge files into one view*) puts the
events of several files into one list ordered by time, with a *Source* column naming each event's
file: the logs of several services, or the files of a rolling log, side by side. Files logged in
different time zones interleave correctly. A merged view is a snapshot: it does not follow the files.

## Remote hosts

**Logs on other machines.** *File ▸ Open from remote host* (Ctrl+Shift+R, or *Remote host…* on the start
screen) lists your hosts: **SSH hosts**, such as Ubuntu servers, read over SFTP, and **Windows shares**
(`\\server\share\logs`). The hosts in your `~/.ssh/config` are listed too. Choose one and *Connect*, browse its
folders (click a part of the path to go back to that folder, the arrow after it to jump into one of its
sub-folders, or the empty space or Ctrl+L to type a path), filter and order the files, tick the logs you want
and open them in tabs or merge them. They tail, refresh, bookmark and reopen like local files; the status
shows *Reconnecting…* when a host stops answering, and the tail carries on where it was when it is back.
*Add host…* saves a host: for SSH the host name, port, user, optionally a private key file (OpenSSH, PEM or
PuTTY `.ppk`) and a folder to start in. *Duplicate…* starts a new host from the selected one's details, for
example another server with the same user and key. Type in the box above the list to show only the hosts whose
name, address, user or port contain every word typed.

- **Signing in:** LogLens tries the host's key file, otherwise `id_ed25519`, `id_ecdsa` or `id_rsa` in your
  `.ssh` folder, and asks for a key's passphrase or a password when it needs one. Passwords and passphrases
  are kept in memory only, so a dropped connection can be re-established, and are never saved. ssh-agent and
  Pageant keys are not used.
- **Host keys:** the first time you connect to a host that isn't in your `~/.ssh/known_hosts`, LogLens shows
  its fingerprint (`SHA256:…`). Compare it with `ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub` on the
  server before choosing *Trust and connect*. If a host's key changes, LogLens refuses to connect; after a
  server was reinstalled, use *Forget host key* in the host's settings (or fix `known_hosts`).
- **Paths:** a remote file is written `sftp://user@host[:port]/path/to/app.log`. You can pass that on the
  command line, and it is what the recent files and reopened tabs use; opening one from there connects first.
- **Windows shares** are read by Windows with your account. If a share needs other credentials, open it once
  in File Explorer first.

## Opening files while LogLens is running

LogLens runs once per user: opening another file from Explorer or the command line while it runs
opens the file in a new tab of the running window and brings it to the front. When you start LogLens
without a file, it reopens the tabs that were open last time, merged views included (with tail on
where it was on); *Settings* can switch that off. To open logs straight from Explorer, add LogLens to
the *Open with* menu in *Settings*.

## Event list and formats

The **event list** shows one row per event: time (as logged, or in your time zone or UTC, see
[Settings](settings.md)), level and the first line of the message.
A small stack-trace icon (three lines) marks events that carry an exception. Lines that don't match the format are shown as *unparsed*
rows instead of being dropped.

**Formats.** LogLens recognises each file's format from its first lines: Serilog text with the default
template, Serilog compact JSON (CLEF, as written by `CompactJsonFormatter`) and classic JSON
(`JsonFormatter`), NLog text with its default layout
(`${longdate}|${level:uppercase=true}|${logger}|${message:withexception=true}`), log4net text with the
usual pattern (`%date [%thread] %-5level %logger - %message%newline`), log4net XML, the simple and JSON console formatters of
Microsoft.Extensions.Logging, other JSON-lines logs, plus any custom formats you add in
[Settings](settings.md). The status bar names the format. If a file is read wrongly, pick its format under
*View ▸ Format*; the tab is read again with it, and the choice is remembered with the tab. *Detect
automatically* goes back to detection. Logs that name the logging class (JSON, NLog's `${logger}`,
log4net's `%logger`, or a template with `{SourceContext}`) get a **Context** column showing it; for every
format it is the `SourceContext` property. Level names such as `TRACE`, `INFO`, `WARN`, `NOTICE` or
`CRITICAL` are understood, also in the query bar (`@l >= 'WARN'`).

**log4net XML.** LogLens reads what `XmlLayout` and `XmlLayoutSchemaLog4J` write, and so NLog's
`${log4jxmlevent}`. The logger is the **Context**; the thread, the domain, the user name, the event's own
properties and the location are properties. *Raw text* shows the event's XML. Two options of `XmlLayout`
are not read: with `Base64EncodeMessage` the text stays encoded, and with another `Prefix` the file is not
recognised.

**.NET console logs.** ASP.NET Core and worker services log to the console like this by default, and
the output often ends up in a file:

```text
info: Shop.Orders.OrderHandler[0]
      => RequestPath:/orders/42
      Order 42 shipped
```

The category is the **Context**, and the event id and the scopes are the `EventId` and `Scope` properties.
With the JSON formatter, the values of the message and of the scopes are properties too.

The logger writes no time unless the app sets `TimestampFormat`, preferably an ISO 8601 form such as
`yyyy-MM-dd HH:mm:ss.fff zzz`. Events without one show "—" as their time. They are not on the timeline, a
time filter hides them, and a merged view can't place them by time. On one line (`SingleLine`), scopes and
an exception stay part of the message.

**Other JSON logs.** A log with one JSON object per line, as pino, bunyan, winston, Logstash or ECS write
it, is read when its lines have two of these:

| | Field names |
|---|---|
| Time | `time`, `timestamp`, `ts`, `@timestamp` |
| Level | `level`, `severity`, `log.level` |
| Message | `msg`, `message` |

The exception is taken from `exception`, `err`, `error.stack_trace`, `error.stack`, `stack_trace`,
`exc_info` or `stack`, and the **Context** from `SourceContext`, `logger`, `logger_name`, `log.logger`,
`category` or `context`. Names are matched ignoring case, a name with dots also reaches into objects, and
every other field is a property.

A time is ISO 8601 text, or Unix seconds or milliseconds, which are shown in local time. A level is a name,
or a number as pino and bunyan write it (`50` is an error). A time or level that can't be read stays a
property. If your log uses other names, [add a JSON format](settings.md).

The default [Serilog](https://serilog.net) text template is
`{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj}{NewLine}{Exception}`.

## Detail pane

The **detail pane** on the right has three views: *Event*, *Statistics* and *Bookmarks*. *Event* shows
the selected event in one scrolling page: the file name, line and event number, the full message, the
exception with its stack trace (*Copy exception*) and, under *Raw text*, the event exactly as in the
file. For structured logs it also shows the message template and every property; the buttons next to a
value (or right-click it) filter the list to that value or exclude it, and *Copy value* copies it. Picking
another row in the list brings *Event* back if you were looking at *Statistics* or *Bookmarks*.

Drag the pane's left edge to size it, or Tab to the edge and use the left and right arrows (Home, or a
double-click, goes back to the automatic width). *Hide details* at the right of the level buttons,
*View ▸ Details pane* and Ctrl+D hide and show it; opening *Statistics* or *Bookmarks* brings it back.
The width and whether it is hidden are remembered on this PC and, like the column layout, are not part of
exported settings.
