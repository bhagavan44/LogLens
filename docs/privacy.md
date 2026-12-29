# Privacy and local storage

[User guide](../README.md#using-loglens) · [Linux and macOS shortcuts and paths](platforms.md)

LogLens sends no telemetry. Its only network connections are to the SSH hosts you connect to, to read
logs (Windows shares are reached by Windows itself). Logs are only read, opened with sharing so the app
writing them is never blocked; remote files are opened for reading only. LogLens writes these files of its
own (paths shown for Windows).

- `%APPDATA%\LogLens\state.json`: the recent files, bookmarks, open tabs and the SSH host keys you accepted.
- `%APPDATA%\LogLens\settings.json`: your settings, hide rules, saved filters, the column layout and your
  remote hosts (never a password).
- `%LOCALAPPDATA%\LogLens\logs\`: LogLens's own diagnostics log (what it did and what went wrong, never
  the content of your logs; the last 14 days) and a report for each unexpected error (the last 10).
  *Settings ▸ Open diagnostics folder* shows them; attach one to a bug report if you like. Nothing is
  sent anywhere.

*Open with* writes to the registry under `HKEY_CURRENT_USER\Software\Classes` only when you press
*Register*, and *Remove* deletes it again. Anything else is a file you chose to export. Your
`~/.ssh/config` and `~/.ssh/known_hosts` are read, never written.
