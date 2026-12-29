# Command line

[User guide](../README.md#using-loglens) · [Linux and macOS shortcuts and paths](platforms.md)

```
LogLens.exe [--data-dir <folder>] [--new-window] [--merge] [<log file> ...]
```

Each file opens in a tab of its own.

- `--merge` opens the files as one merged view instead, ordered by time with a *Source* column.
- `--data-dir <folder>` keeps the settings, recent files, bookmarks, open tabs and diagnostics in
  `<folder>\LogLens` instead of `%APPDATA%\LogLens` and `%LOCALAPPDATA%\LogLens`, for a portable copy
  or for testing. Each folder is a separate LogLens.
- `--new-window` starts a separate LogLens instead of handing the file to the running one; it does not
  change what is reopened next time.
