# LogLens

A fast, offline log viewer for Windows, Linux and macOS. LogLens lets you search and filter events,
follow live logs and inspect exceptions without changing the files you open.

Open Serilog text (default or custom templates), CLEF, classic Serilog JSON, [NLog](https://nlog-project.org), [log4net](https://logging.apache.org/log4net/) (text and XML),
the console logger of ASP.NET Core and worker services, other JSON-lines logs, and custom regular-expression formats locally, on Windows shares or over SSH/SFTP.

## Install

Follow the [installation guide](docs/installation.md) for [Windows](docs/installation.md#windows),
[Linux](docs/installation.md#linux) or [macOS](docs/installation.md#macos).
It covers package selection, [download verification](docs/installation.md#check-a-download) and first launch.
All packages include .NET.

## Using LogLens

1. Drop a log file onto the window or choose *File ▸ Open*.
2. Select a row to inspect the full event. Use the level buttons to narrow the list or *Find* to locate text.
3. Turn on *Tail* to follow new events as the application writes them.

| Guide | Topics |
|---|---|
| [Open and inspect logs](docs/opening-logs.md) | Tabs, folders, merged views, SSH hosts, formats and event details |
| [Filter and search](docs/filtering.md) | Queries, hide rules, regular expressions, navigation and bookmarks |
| [Follow live logs](docs/live-logs.md) | Tail, rolling files, refresh and encodings |
| [Analyse and export](docs/analysis.md) | Timeline, statistics, export formats and view options |
| [Settings](docs/settings.md) | Appearance, custom formats and file associations |
| [Command line](docs/command-line.md) | Open files, merge logs and keep settings in a separate folder |
| [Linux and macOS](docs/platforms.md) | Shortcuts, paths and desktop integration |

## Privacy

LogLens sends no telemetry. Read about [network access, saved settings and diagnostics](docs/privacy.md).

See the [changelog](CHANGELOG.md) for release history and the [roadmap](SPEC.md#8-roadmap) for upcoming work.

## Contributing

Bug reports, format requests and pull requests are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md)
to get started, and [SPEC.md](SPEC.md) for the scope and roadmap.

## License

[GNU General Public License v3.0](LICENSE). The downloads contain software of others, see
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
