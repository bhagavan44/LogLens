# AGENTS.md

Guidance for AI coding agents working in this repository.

## What this is

LogLens is an offline, read-only desktop log viewer: a WinUI 3 app for Windows and a second front end (Avalonia)
with the same features for Linux and macOS (SPEC.md §4.3). **Read [SPEC.md](SPEC.md) first** — it
is the source of truth for scope, requirement IDs (FR- / NFR- / UX-) and the release roadmap (§8).
[README.md](README.md) is the user guide and ships with releases. [CONTRIBUTING.md](CONTRIBUTING.md)
covers the contributor workflow.

LogLens reads Serilog text (default or custom template), CLEF and classic JSON, NLog, log4net and
custom regular-expression formats, locally, from Windows shares and over SSH/SFTP (see the
[changelog](CHANGELOG.md)). More formats are planned (SPEC.md §2, F8), so keep every format behind
the format interface (see *Formats* below).

## Stack

- .NET 10 (`global.json` pins the SDK), C#, nullable enabled. Shared properties and the version are
  in `Directory.Build.props`.
- UI: **WinUI 3** on the Windows App SDK 2 (Windows) and **Avalonia 12** (Linux and macOS), MVVM with `CommunityToolkit.Mvvm`, DI via
  `Microsoft.Extensions.DependencyInjection`.
- Windows, unpackaged + self-contained: `pwsh build/publish.ps1` produces **one single-file exe**
  (`artifacts/LogLens-<version>-<runtime>.exe`), no installer, no runtime to install.
- Linux and macOS: `build/publish-desktop.ps1` makes a `.tar.gz`, or a `.zip` with `LogLens.app`. The native libraries stay beside the
  executable (don't embed them: they would be unpacked into the home folder). A new package needs a line in `THIRD-PARTY-NOTICES.md`.
- Tests: xUnit with plain `Assert` (deliberately **not** FluentAssertions: v8+ is commercial). `LogLens.Desktop.Tests`
  uses xUnit v3, which `Avalonia.Headless.XUnit` needs; the others use v2.

## Layout

| Path | Purpose |
|---|---|
| `src/LogLens.Core` | UI-free models, format parsers, filtering and query language, analysis, export writers. No Windows or file-system dependencies. |
| `src/LogLens.Infrastructure` | File loading and tailing, settings / state stores, diagnostics, single instance, Open with registration, SSH/SFTP remote hosts (`Remote/`, SSH.NET). Depends on Core. |
| `src/LogLens.ViewModels` | UI-free view-models. No WinUI types, so they stay unit-testable. |
| `src/LogLens.App` | WinUI 3 app (Windows): views, services, composition root. Depends on all of the above. Builds only on Windows. |
| `src/LogLens.Desktop` | Avalonia app (Linux, macOS; Windows for development): `Views/`, `Services/`, and `Themes/` with the colours, type scale and icons. Depends on the same three. Its assembly is also named `LogLens`, so never reference both apps from one project. |
| `tests/*` | Unit tests for Core, Infrastructure and ViewModels, and headless UI tests for `LogLens.Desktop`. WinUI code has no unit tests. |
| `samples/` | Sample logs, one folder per format. |
| `build/` | Publish and asset scripts. |

## Commands

```bash
dotnet build LogLens.sln -c Release
dotnet test LogLens.sln -c Release
dotnet test LogLens.CrossPlatform.slnf -c Release   # Linux and macOS: everything but LogLens.App
dotnet run --project src/LogLens.Desktop -- --data-dir <scratch folder>
pwsh build/publish.ps1            # single-file exe in artifacts/
pwsh build/publish-desktop.ps1 -Runtime linux-x64   # or linux-arm64, osx-x64, osx-arm64; runs on Linux and macOS
xvfb-run -a pwsh build/test-package.ps1 -Package artifacts/LogLens-<version>-linux-x64.tar.gz
pwsh build/measure-perf.ps1       # load, scroll and tail timings of the published exe (SPEC §4)
pwsh build/publish-desktop.ps1 -Runtime linux-x64   # package for Linux or macOS
xvfb-run -a -s "-screen 0 1280x800x24" python3 build/measure-perf-desktop.py artifacts/publish-desktop-linux-x64/LogLens
```

Before calling a task done, run the build and the tests. Run the publish script too if packaging,
XAML or the Windows App SDK changed, and **start the published exe under its artifact name** from
an otherwise empty folder. Run `measure-perf.ps1` too if loading, scrolling, filtering or tailing changed (add `-SizeMb 100` for the
1 M-row case); it uses its own scratch folder and log, and drives the window through UI Automation, so it never touches your files or other windows.

For a change to `LogLens.Desktop`, also look at it: with `LOGLENS_FRAMES=<folder>` set, the headless tests save the frames they
render there as PNG files. Check light and dark against [DESIGN.md](DESIGN.md).

**Run a build with `--data-dir <scratch folder>`** so it does not touch the real profile
(SPEC.md §6.5).

## Conventions

- **Layers:** Core has no UI / Windows APIs; Infrastructure depends on Core; ViewModels has no
  WinUI or Avalonia types; the two apps depend on all three. Keep logic out of code-behind and test it where it lives.
- **Two front ends:** both show the same view-models. What both need goes down into ViewModels or Core with tests, not into
  a second copy. Reuse the texts of the WinUI app. A menu item or button appears in `LogLens.Desktop` with its feature, not before.
- **Dialogs in `LogLens.Desktop`** derive from `AppDialog` and are shown with `DialogHost.ShowAsync`, which handles the focus, Enter / Esc,
  small windows, errors and dialogs on top of each other. Check input and do the work in `OnAcceptAsync`; don't open a window of your own.
- **Shortcuts in `LogLens.Desktop`** are listed in `Shortcuts` only and assigned to a menu item in `MainWindow.Menus.cs`.
  A new one also gets a line in `Shortcuts.List`, which F1 shows, and must be free on every desktop (SPEC.md §6.6; `PlatformTests`).
  The menu bar of macOS is made from the menu in `MainWindow.axaml` by `NativeMenuBar`: don't write a second one.
- **Settings in `LogLens.Desktop`** are edited in `SettingsViewModel`; its `ApplyTo` changes the settings as they are on Save, so nothing
  that changed meanwhile is lost.
- **Avalonia:** colours come from `Themes/Colors.axaml` through `{DynamicResource …}`, each with a light and a dark value
  (and one in both high-contrast dictionaries, if it has to stand out more there); text
  is in the Inter that comes with the app (`AppFonts`), and shortcuts are in `Shortcuts`, which uses Cmd on macOS. Bindings are
  compiled. New UI gets a headless test derived from `UiTest`.
- **No telemetry while building either:** `Directory.Build.targets` replaces the target with which Avalonia's build tasks report
  usage. Check it after updating Avalonia.
- **Formats:** every format is a parser behind the format interface in Core, producing the common
  `LogEvent` model. Don't special-case a format in the grid, filters, statistics or export. Each
  parser gets its own tests and a `samples/<format>/` folder. Don't add a new format before its
  release in SPEC.md §8.
- **Don't use `ListView` for the event list.** Its scroll extent overflows at ~127 k rows (150 %
  scale). Use `LogGrid` and keep scroll / selection maths in Core (`GridViewport`, `SelectionModel`).
- **Every row has the same height**, also with wrapped messages. The viewport counts rows, not
  pixels; don't add per-row heights.
- Long work (parsing, filtering, tailing) runs off the UI thread with `CancellationToken`s and
  reaches the UI in batches. **Never do file I/O or parsing inside an `async IAsyncEnumerable`
  body that the UI thread iterates** — after each `yield` it resumes on the caller's thread.
- A filter pass must never be cancelled without applying a replacement: an invalid query keeps the
  last valid one.
- Never take an exclusive lock on a log file: open with `FileShare.ReadWrite | FileShare.Delete`.
  The viewer is read-only. On Linux and macOS .NET locks what it opens, so logs are read through `LocalLogFileSystem` (`UnlockedFile`)
  only; don't set `System.IO.DisableFileLocking`, the single-instance lock needs it.
- A file the user asks for (an export) is written with `OutputFile` in Infrastructure, which refuses an open log and leaves
  nothing half-written.
- No telemetry, and no network calls except SSH/SFTP to hosts the user connects to (NFR-9, FR-O7). Remote
  files are only ever opened for reading.
- **Remote files** are `sftp://user@host[:port]/path` (`RemoteLocation`) wherever a local path goes; never pass
  one to `Path.GetFullPath` (use `RemoteLocation.Normalise`). Reading goes through `ILogFileSystem`; the stream
  factory gets a remote one from `SftpConnections.FileSystemFor` once `IRemoteConnector` has connected the host
  (`MainViewModel` does that before opening). In `FileLogStream`'s reader, do all I/O before committing a chunk,
  so a dropped connection mid-read changes nothing.
- Passwords and passphrases are never written anywhere (settings, state, the diagnostics log). SSH host keys are
  checked against a `IHostKeyTrust.Snapshot()` taken on the UI thread, so `state.json` is only touched there.
- Nothing in `Program.Main` of `LogLens.Desktop` may use a culture before `SystemLibraries.StartWithoutIcu`: .NET ends the process when ICU
  is missing.
- Malformed input never crashes the app: unparsable lines become *Unparsed* events (FR-F5).
- In dialogs, set brushes through styles with `{ThemeResource …}`, not from
  `Application.Current.Resources` in code.

## Git

- Work on a new branch, not on `main`. One round of the roadmap (SPEC.md §8) per branch / PR.
- Conventional commit messages (`feat:`, `fix:`, `chore:`), short and descriptive, one change per
  commit. They drive release-please, which bumps `Directory.Build.props` and `CHANGELOG.md`.
- Don't commit build output (`bin/`, `obj/`, `artifacts/`) or the local `.claude/` folder.
