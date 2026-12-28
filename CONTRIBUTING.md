# Contributing to LogLens

Thanks for taking the time to help. Bug reports, ideas, documentation fixes and code are all
welcome.

LogLens is an offline, read-only log viewer: it never changes the files it opens, sends no
telemetry and makes no network calls except the read-only SSH/SFTP connections the user starts to
hosts they chose (NFR-9). Contributions need to keep it that way.

## Ways to contribute

- **Report a bug**: open an issue with the *Bug report* form. A few log lines that show the problem
  (with anything private removed) and the steps to reproduce it help most.
- **Suggest a feature**: open an issue with the *Feature request* form and describe the problem
  you want solved, not only the solution.
- **Ask for a log format**: use the *Feature request* form and include a few sample lines and, if
  you know it, the logger configuration that wrote them.
- **Report a security problem**: don't open a public issue. See [SECURITY.md](SECURITY.md).
- **Send a pull request**: for anything bigger than a small fix, open an issue first so we can agree
  on the approach before you spend time on it.

## Getting started

You need the .NET 10 SDK (the exact version is pinned in `global.json`).

```bash
git clone https://github.com/<your-username>/LogLens.git
cd LogLens
```

- **Windows** 10 (1809 or later) or 11 builds everything: `dotnet build LogLens.sln -c Release`. Visual Studio 2026
  with the *Windows application development* workload, or VS Code with the C# Dev Kit, both work.
- **Linux and macOS** build everything but the WinUI app: `dotnet build LogLens.CrossPlatform.slnf -c Release`, and
  run it with `dotnet run --project src/LogLens.Desktop -- --data-dir <scratch folder>`. Packaging also needs
  PowerShell (`pwsh`). A signed macOS package can only be made on a Mac.

| Command | What it does |
|---|---|
| `dotnet build LogLens.sln -c Release` | Builds every project |
| `dotnet test LogLens.sln -c Release` | Runs the unit tests, as CI does (`LogLens.CrossPlatform.slnf` on Linux and macOS) |
| `pwsh build/publish.ps1` | Produces the portable single-file exe in `artifacts/` |
| `pwsh build/publish-desktop.ps1 -Runtime linux-x64` | On Linux or macOS: produces the package for `linux-x64`, `linux-arm64`, `osx-x64` or `osx-arm64` |
| `pwsh build/test-package.ps1 -Package <file>` | Checks such a package and starts it (with `xvfb-run -a` in front on a Linux without a display) |
| `pwsh build/measure-perf.ps1` | Times load, scrolling and tailing of the published exe against the budgets in SPEC.md section 4 (`-SizeMb 100` for the stress case) |
| `python3 build/measure-perf-desktop.py <LogLens>` | The same for a published Linux build, under `xvfb-run -a -s "-screen 0 1280x800x24"` (needs `xdotool`) |

When you run a build you made, start it with `--data-dir <scratch folder>` so it keeps its
settings and state there instead of in your real profile.

[SPEC.md](SPEC.md) is the source of truth for scope, requirement IDs and the roadmap, and
[AGENTS.md](AGENTS.md) lists the conventions and the invariants that are easy to break. Read both
before changing code.

## Making a change

1. Fork the repository and create a branch from `main`, for example `fix/tail-truncation` or
   `feat/clef-parser`.
2. Make your change, keeping it focused on one thing.
3. Add or update tests (see below).
4. Run the checks:
   ```bash
   dotnet build LogLens.sln -c Release
   dotnet test LogLens.sln -c Release
   pwsh build/publish.ps1   # if packaging, XAML or the Windows App SDK changed
   ```
5. Commit using [Conventional Commits](https://www.conventionalcommits.org/) and open a pull
   request against `main`. The pull request template has a short checklist.

### Commit messages

Use a conventional prefix and a short subject in the imperative mood:

```
feat: add a query bar to the filter strip
fix: keep the selection when a filter is cleared
docs: explain the query syntax in the README
chore: bump Microsoft.WindowsAppSDK
```

Common prefixes are `feat`, `fix`, `docs`, `refactor`, `test`, `chore`, `ci` and `perf`. Keep each
commit to one change. The prefixes also set the next version (see [Releases](#releases)), so mark
breaking changes with `!` (`feat!: ...`) or a `BREAKING CHANGE:` footer.

## Code conventions

- **Layers.** `LogLens.Core` has no UI, Windows or file-system dependencies. `LogLens.Infrastructure`
  depends on Core. `LogLens.ViewModels` has no WinUI or Avalonia types. `LogLens.App` (WinUI 3) and
  `LogLens.Desktop` (Avalonia) are the two shells and depend on all three.
- **Logic stays out of code-behind.** Parsing, filtering and the query language go in Core, file
  loading in Infrastructure, view state in ViewModels, so they can be unit-tested.
- **Log formats are pluggable.** A new format is a new parser behind the format interface in Core,
  with its own tests and sample files. Don't special-case a format in the grid, filters or export.
- C# with nullable reference types enabled. Formatting follows `.editorconfig` (4 spaces,
  file-scoped namespaces, `_camelCase` private fields). Don't reformat code you aren't changing.
- Don't add new dependencies without discussing it in an issue first.

### Things that are easy to break

- **Log files are only read.** Open them with `FileShare.ReadWrite | FileShare.Delete` and never
  take an exclusive lock, so the app writing the log is never blocked.
- **Every row has the same height.** The event list is virtualised and counts rows, not pixels.
- **Long work runs off the UI thread** with a `CancellationToken`, and results reach the UI in
  batches. Never block the UI thread on file I/O or parsing.
- **Malformed input never crashes the app.** A line that can't be parsed is kept as an *Unparsed*
  event, never dropped.

## Tests

- Unit tests use xUnit with plain `Assert`, under `tests/`. Every change to Core, Infrastructure or
  ViewModels needs a new or updated test.
- Parser changes need sample lines covering the edge cases: multi-line exceptions, missing or odd
  timestamps, unknown levels, an incomplete last line.
- The Avalonia views have headless tests; WinUI code has no unit tests. For UI changes, check the result in the running app in both light
  and dark themes, and include a screenshot in the pull request.

## Pull request review

- CI builds the solution, runs the unit tests and publishes the exe on every pull request, and does the
  same for the packages on Linux and macOS. All of them must pass.
- Keep pull requests small and focused; they get reviewed faster.
- Be ready to make changes after review. Once approved, the pull request is squash-merged into
  `main`.

## Releases

Releases are automated with [release-please](https://github.com/googleapis/release-please). It
reads the conventional commits on `main` and keeps a release pull request open that bumps the
version and updates [CHANGELOG.md](CHANGELOG.md). Merging it tags the release, and the portable
exe is built and attached to the GitHub release. A job of its own adds the packages for Linux and macOS.

The macOS app is signed ad hoc, and macOS warns about it. With an Apple Developer certificate, set the
secrets listed in [release.yml](.github/workflows/release.yml), and the app is signed and notarised.

The publish script refuses a NuGet package that is not in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). Check that its licence allows use in a GPL-3.0 program, then
add it there.

## License

By contributing, you agree that your contributions are licensed under the
[GNU General Public License v3.0](LICENSE), the same license as the project.

## Code of conduct

This project follows a [Code of Conduct](CODE_OF_CONDUCT.md). By taking part, you agree to uphold
it.
