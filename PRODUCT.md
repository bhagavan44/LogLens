# Product

<!-- impeccable:product-schema 1 -->

## Platform

web

Native desktop app. Windows 10 (1809+) / Windows 11: WinUI 3 on the Windows App SDK, Fluent controls, unpackaged single-file exe. Linux and macOS: Avalonia with its Fluent theme. Not web, not mobile.

## Users

- **Developers** debugging a failing run locally: follow a request across lines, inspect exceptions.
- **Support / QA engineers** opening a log a customer sent: find errors in a time window, export evidence.
- **Ops engineers** tailing a rolling log on a server, via RDP, a mapped share or SSH.

They work in a keyboard-heavy, multi-window desktop session, often under pressure, and want the answer to "what errors happened, when, and what led up to them?" without grepping in Notepad.

## Product Purpose

LogLens opens, searches, filters and live-tails log files, turning raw text logs into a fast, structured grid. Success is a user who finds the failing event quickly, understands its exception and context, and never worries that the viewer changed their file or sent it anywhere.

## Positioning

Offline and read-only. It opens, follows and filters logs from disk, Windows shares and SSH hosts without ever modifying the file, with no telemetry, no services and no installer: one portable exe or folder, no admin rights.

## Operating Context

- Desktop sessions on Windows, Linux and macOS, per-monitor DPI, light, dark and high-contrast themes (Mica on Windows 11, solid elsewhere).
- Files from 1 MB to about 100 MB (hundreds of thousands of events), some still being written by another program.
- Formats: Serilog text (default and custom template), CLEF, classic JSON, NLog, log4net, custom regular expressions. All feed one common event model, and the UI never special-cases a format.
- Sources: local disk, Windows shares, SSH/SFTP hosts the user connects to (read-only).

## Capabilities and Constraints

- Source of truth for scope and requirement IDs (FR- / NFR- / UX-) is SPEC.md; the user guide is README.md.
- Strictly read-only; never an exclusive lock on a log file.
- No telemetry; the only network use is SSH/SFTP to hosts the user chose (NFR-9). Passwords and passphrases are never stored.
- Malformed input never crashes the app; unparsable lines become Unparsed events.
- Not a log aggregation server, no alerting or dashboards, no editing, no redaction.
- Every grid row has the same height; the event list is a custom `LogGrid`, not `ListView`.

## Brand Commitments

- Name: LogLens. The existing app icon is fixed.
- Voice: plain and technical. Short, factual wording native to the desktop, as in the README and dialogs; no marketing tone, no emoji.

## Evidence on Hand

- Sample logs per format in `samples/`.
- CHANGELOG.md (release history) and SPEC.md §8 (roadmap).
- No customer testimonials, benchmarks beyond the SPEC.md targets, or press: do not invent any.

## Product Principles

1. **Never touch the file.** Reading is the only verb; safety of the user's evidence outranks any convenience feature.
2. **Answer the common questions cheaply.** Errors, timing and context are one gesture away, and the grid stays responsive on big files.
3. **Format-agnostic by design.** Everything downstream of a parser works on the common event model.
4. **Colour never carries meaning alone.** Level is always written out too, and high contrast follows the user's palette.
5. **Keyboard first, native feel.** Fluent conventions and full keyboard access over bespoke chrome.

## Accessibility & Inclusion

- UX-5: full keyboard navigation, accessible names, a screen-reader-friendly grid, 4.5:1 text contrast, level never conveyed by colour alone.
- UX-6: per-monitor DPI and the high-contrast setting of the system.
