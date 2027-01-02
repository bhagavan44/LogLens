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

The same commands build everything on Windows 10 (1809 or later) or 11, Linux and macOS:
`dotnet build LogLens.sln -c Release`, and `dotnet run --project src/LogLens.Desktop -- --data-dir <scratch folder>` to run the
app. Visual Studio 2026, or VS Code with the C# Dev Kit, both work. Packaging uses Cake (`dotnet tool restore` once), and
checking a package needs PowerShell (`pwsh`). The macOS package can only be made on a Mac, the Linux packages on Linux.

| Command | What it does |
|---|---|
| `dotnet build LogLens.sln -c Release` | Builds every project |
| `dotnet test LogLens.sln -c Release` | Runs the unit tests, as CI does |
| `dotnet cake build/publish.cake` | Produces the portable single-file exe for Windows in `artifacts/` |
| `dotnet cake build/publish.cake --runtime=linux-x64` | Produces the packages for `linux-x64` or `linux-arm64`, or on a Mac for `osx-x64` or `osx-arm64` |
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
   dotnet cake build/publish.cake   # if packaging, XAML or Avalonia changed
   ```
5. Commit using [Conventional Commits](https://www.conventionalcommits.org/) and open a pull
   request against `main`. The pull request template has a short checklist.

### Commit messages

Use a conventional prefix and a short subject in the imperative mood:

```
feat: add a query bar to the filter strip
fix: keep the selection when a filter is cleared
docs: explain the query syntax in the README
chore: bump Avalonia
```

Common prefixes are `feat`, `fix`, `docs`, `refactor`, `test`, `chore`, `ci` and `perf`. Keep each
commit to one change. The prefixes also set the next version (see [Releases](#releases)), so mark
breaking changes with `!` (`feat!: ...`) or a `BREAKING CHANGE:` footer.

## Code conventions

- **Layers.** `LogLens.Core` has no UI, Windows or file-system dependencies. `LogLens.Infrastructure`
  depends on Core. `LogLens.ViewModels` has no Avalonia types. `LogLens.Desktop` (Avalonia) is the app and depends on all three.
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
- The views have headless tests. For UI changes, check the result in the running app in both light
  and dark themes, and include a screenshot in the pull request.

## Pull request review

- The **PR** workflow builds the solution, runs the unit tests, and builds and starts the packages on Windows and Linux,
  on every pull request that is not a draft. The ruleset of `main` requires one check, `test / required`, which passes
  when every job that the change needs has passed.
- To test macOS before a merge, use **Actions → macOS → Run workflow** on the branch. It starts at once, and no other
  run waits for it. The macOS jobs on a release wait until a maintainer selects **Review deployments** on the workflow
  run and approves them.
- Keep pull requests small and focused; they get reviewed faster.
- Be ready to make changes after review. Once approved, the pull request is squash-merged into
  `main`.

## Releases

Three workflows run one after the other. They share the tests in [test.yml](.github/workflows/test.yml) and the steps in
`.github/actions`.

| Workflow | Starts on | Does |
| --- | --- | --- |
| **PR** | A pull request that is not a draft | Tests, and builds and starts the packages |
| **Main** | A push to `main` | The same. It keeps the release pull request up to date, and publishes a release when that merges and its tests pass |
| **Release** | A published release | Builds and attaches the packages, then submits to the [Microsoft Store](build/store-update.md) and winget |

Releases are automated with [release-please](https://github.com/googleapis/release-please). It
reads the conventional commits on `main` and keeps a release pull request open that bumps the
version and updates [CHANGELOG.md](CHANGELOG.md). Merging it tags and publishes the release once the tests pass.

If a test fails after that merge, nothing is published: run the failed jobs of the **Main** run again. If the commit
itself is broken, merge the fix and wait for its **Main** run to pass. Then publish the release by hand, with the version
of the release pull request as its tag and the fix as its target, and change the label of the release pull request from
`autorelease: pending` to `autorelease: tagged`.

The Release workflow builds the packages and attaches them with a SHA-256 checksum for each and a record of where they
were built. It skips the tests that passed on `main`, which does not test on macOS, so the macOS jobs run the tests first.
Approve them on the workflow run. Windows, Linux and macOS publish independently.

To add missing packages to an existing release, use **Actions → Release → Run workflow** on `main` and enter its tag, for
example `v1.5.1`. A published file is never replaced.

The winget submission waits until the owner approves the `winget` environment on the workflow run. That environment has to
allow deployments from `v*` tags, as `microsoft-store` does.

The macOS app is signed ad hoc, and macOS warns about it. With an Apple Developer certificate, set the
secrets listed in [package.yml](.github/workflows/package.yml), and the app is signed and notarised.

The publish script refuses a NuGet package that is not in
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). Check that its licence allows use in a GPL-3.0 program, then
add it there.

## License

By contributing, you agree that your contributions are licensed under the
[GNU General Public License v3.0](LICENSE), the same license as the project.

## Code of conduct

This project follows a [Code of Conduct](CODE_OF_CONDUCT.md). By taking part, you agree to uphold
it.
