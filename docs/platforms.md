# Linux and macOS

[User guide](../README.md#using-loglens)

The guides use Windows shortcuts and paths. The following differences apply on Linux and macOS.

- **Shortcuts**: macOS uses Cmd where this guide says Ctrl, except for switching tabs. Some keys differ:

  | Action | Linux | macOS |
  |---|---|---|
  | Toggle bookmark | Ctrl+B | Cmd+D |
  | Next / previous bookmark | F2 / Shift+F2 | Cmd+B / Shift+Cmd+B |
  | Next / previous match | F3 / Shift+F3 | Cmd+G / Shift+Cmd+G |
  | Go to | Ctrl+G | Cmd+J |
  | Refresh | F5 | Cmd+R |
  | Details pane | Ctrl+D | Cmd+I |
  | Shortcut list | F1 | Cmd+/ |

- **Folders**: settings, recent files, bookmarks and open tabs are in `~/.config/LogLens` (Linux) or
  `~/Library/Application Support/LogLens` (macOS); diagnostics in `~/.local/state/LogLens/logs` or the `logs`
  folder next to the settings on macOS.
- **Command line**: the same options, as `./LogLens` on Linux and
  `/Applications/LogLens.app/Contents/MacOS/LogLens` on macOS.
- **Windows shares** can't be browsed: mount the share and open the folder.
- **Open with**: on Linux *Register* adds LogLens to the desktop's menu and *Open with*; on macOS the app declares
  its file types itself. Explorer in this guide is your file manager or the Finder.
- **Look**: the menu is in the macOS menu bar, and high contrast does not follow the setting of the Linux desktops.
