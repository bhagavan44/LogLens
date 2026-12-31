# Filter and search logs

[User guide](../README.md#using-loglens) · [Linux and macOS shortcuts and paths](platforms.md)

The **filter bar** above the list narrows it down; all filters combine, the status bar shows how many
events are left (*120 of 5,000 events*), and *Clear filters* removes them all at once. *Tail* and
*Pause* or *Refresh* stay at the right of the query box, and the row of levels and filters wraps in a
narrow window.

- **Levels**: one button per level with its count; click to show or hide that level, or pick a
  minimum such as *Warning and above*. A button that is on shows its level's colour; one that is off
  is faded and struck through. Unparsed lines get a button of their own.
- **Time**: the last 5 minutes … 24 hours of the log (counted back from its last event), ± 30 s …
  1 hour around the selected event, or a custom *From* / *To* range. A time without a date, such as
  `08:15`, uses the date of the first event.
- **Query** (Ctrl+L): type any text, such as `payment failed`, to show the events whose message or
  exception contains it, ignoring case. In quotes, text can be part of a query:
  `'payment failed' and @l >= 'Error'`, or `not 'health check'`. Text that could also be meant as a query,
  such as `not found`, `read and write` or `Charge(order)`, isn't guessed at: a message asks you to put it in
  quotes (`'not found'`).
  For more, there is a small expression language over `@l` (level), `@t` (timestamp), `@m`
  (message), `@x` (exception) and, in structured logs, `@mt` (message template) and properties by name,
  for example `@l >= 'Warning' and @m like '%payment%'`, `exists(@x) and @t >= '2026-11-13 10:00'` or
  `Elapsed > 500 and SourceContext like 'Shop.%'`. A dotted name reaches into a structure
  (`Http.Status = 500`); a property whose name is not a plain word is written `@p['Request Id']`.
  Operators: `= != < <= > >=`, `in [...]`, `like` (`%` and `_`), `contains`, `startswith`,
  `endswith`, `matches` (regular expression), `exists()`, `and`, `or`, `not` and parentheses. Values are
  text in quotes, numbers, `true`, `false` and `null`. Text comparisons ignore case; a number matches a
  property holding that number; an event without the property matches no comparison except `= null`. A mistake is shown under the bar with its position, and the last valid
  query stays applied until you fix it. Click **?** for the syntax.
  While you type, a list suggests what can come next: a field (the built-in ones and the property names
  seen in this log), then an operator, then a value, then `and` / `or`. **Down** and **Up** choose a line
  and **Enter** or **Tab** writes it; clicking one works too. **Esc** closes the list, and **Down** opens
  it again. With no line chosen, Enter applies the query as usual and Tab moves on. Values are offered for
  `@l` and for properties: the most frequent of the first 50 different ones each property had.
- **Quick filters**: right-click an event to show only, or hide, events like it (the same message
  with different numbers, ids or quoted values), show only or hide its level, or show the events
  within ± 30 s of it. Active quick filters show as chips on a line of their own, next to *Clear
  filters*; click a chip to remove it.
- **Nothing left?** When the filters leave no event, the list names each one in force (levels, query,
  time range, quick filters, hide rules, *Only matches*) with how many events it hides and a *Remove*
  button for just that one. The counts are left out if a log is too large to count quickly.
- **Saved filters**: *Saved ▸ Save current filter…* keeps the query and the level buttons under a name;
  pick it from the *Saved* menu of any log to apply it again (the tick shows the one in force), or delete
  it there.
- **Hide rules** leave noise out of every log, like a filter that is always on: health checks, a chatty
  component, all *Verbose* events. Write them in *Settings* with the query syntax, for example
  `@m startswith 'Health check'`. While rules apply, the filter bar shows *Hiding noise (2 rules)*;
  click it to see the hidden events for a moment, and again to hide them. *Clear filters* leaves the
  rules on.

## Find matches

The **find bar** (Ctrl+F) highlights matches in the list and counts them (*3 of 120*). Options: match
case, whole word, regular expression, and whether to search exception text too. *Only matches*
narrows the list to the matching events, with *Context ±* showing that many events around each.

Regular expressions (in the find bar, `matches` and `like` in the query bar, hide rules and custom
formats) never hang a log: most run on a linear-time engine. One that needs lookarounds or
backreferences and keeps timing out on a log is reported as *too slow* and isn't applied, like a
mistake; a hide rule that is too slow is skipped with a message.

**Find all events containing** (Ctrl+Shift+F, or right-click an event) follows an order number,
request id or user name through a log: it lists only the events whose message or exception contains
the text, optionally with a few events around each, and clears the other filters first so nothing
related stays hidden. Select text in the detail pane first and it is filled in for you. In a merged
view it covers every file.

## Navigation and bookmarks

**Go to** (Ctrl+G) jumps to an event number or to the first event at or after a time, and Ctrl+E /
Ctrl+Shift+E jump to the next / previous warning, error or fatal event.

**Bookmarks** mark events to come back to: Ctrl+F2 (or right-click ▸ *Bookmark*) toggles one, and F2 /
Shift+F2 step through them. *View ▸ Bookmarks* (the *Bookmarks* view of the detail pane) lists them with a
note you can type for each; click one to go to it. Bookmarks are remembered per file, so they are there the next time you open it, also
in a merged view of that file.

| Shortcut | Action |
|---|---|
| Ctrl+O | Open files, each in a tab |
| Ctrl+Shift+O | Open folder |
| Ctrl+W | Close the tab |
| Ctrl+Tab / Ctrl+Shift+Tab | Next / previous tab |
| ↑ ↓ PgUp PgDn Home End | Move through events |
| Shift / Ctrl + click or arrow | Select several events |
| Ctrl+A | Select all events |
| Ctrl+C | Copy the selected events as tab-separated text |
| Ctrl+Shift+C | Copy the selected events' original lines |
| Ctrl+F | Find |
| F3 / Shift+F3 (or Enter / Shift+Enter in the find box) | Next / previous match |
| Esc (in the find box) | Close the find bar |
| Ctrl+L | Go to the query bar; Enter applies at once, Esc clears it |
| ↓ ↑, then Enter or Tab (in the query bar) | Choose a suggestion and write it; Esc closes the list first |
| Ctrl+Shift+F | Find all events containing a text |
| Ctrl+G | Go to an event number or a time |
| Ctrl+E / Ctrl+Shift+E | Next / previous warning or error |
| Ctrl+F2 | Bookmark the event (or remove its bookmark) |
| F2 / Shift+F2 | Next / previous bookmark |
