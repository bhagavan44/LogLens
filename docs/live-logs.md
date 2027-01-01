# Follow live logs

[User guide](../README.md#using-loglens) · [Linux and macOS shortcuts and paths](platforms.md)

**Tail** (Ctrl+T, or the *Tail* button) shows new events as they are written, within a second. The list
follows the newest event while it is in view; scroll up to read and the new events are counted in an
*N new events* button that takes you back down. *Pause* (Ctrl+Shift+P) holds new events back so the list stays still,
and shows them all when you resume. Filters and the find bar apply to new events too.

A **rolling log** (`log20261113.txt` → `log20261114.txt`, or `app-001.log` → `app-002.log`) is followed
to its next file in the same folder. Only the date or number may differ, so `log-errors-20261113.txt` and
`server2.log` are not mistaken for the next file of `log-20261113.txt` or `server1.log`.
Every file that appears while you follow the log is read in turn. When you start following an old file, LogLens goes
straight to the latest one instead of reading all files since.
Turn this off with *View ▸ Follow the next file of a rolling log*.
A file that gets shorter or is replaced is read again from the start, and a file that disappears is
waited for until it is back.

A log that is rotated by renaming it (`app.log` → `app.log.1`, as log4net and logrotate do) keeps its events in the list:
LogLens reads the rest of the old file and continues with the new one. The old file has to stay in the same folder.

With tail off, **Refresh** (F5) reads what was written since the file was last read.

| Shortcut | Action |
|---|---|
| Ctrl+T | Tail on / off |
| Ctrl+Shift+P | Pause / resume the tail |
| Ctrl+Shift+R | Open from remote host |
| F5 | Refresh (with tail off) |
| Ctrl+D | Hide or show the details pane |

## Encodings

Files are read as UTF-8, or as UTF-16 when they are written in it, with or without a byte-order mark. A
log in another encoding, as older Windows apps write, shows `�` in place of accented letters, and a
message says so. Pick the encoding under *View ▸ Encoding*: UTF-8, UTF-16, Windows-1252 or your computer's
own code page. The tab is read again with it, and the choice is remembered with the tab. *Detect
automatically* goes back.
