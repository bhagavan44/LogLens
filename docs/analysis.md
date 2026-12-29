# Analyse and export logs

[User guide](../README.md#using-loglens) · [Linux and macOS shortcuts and paths](platforms.md)

The **timeline** above the list draws the events over time, stacked by level, so a burst of events
stands out (*View ▸ Timeline* hides or shows it). Under the bars, a mark shows the worst level of each
slice that has a warning or worse, so that a single error stays visible; the worse the level, the
longer the mark. Drag across the timeline, or click a bar, to show only that time range; the range is
outlined and the bars outside it are dimmed. With the keyboard, focus it and use the arrow keys (Shift to extend)
and Enter; Esc clears the range. The bars follow the other filters, so you can still pick another range
after choosing one.

**Statistics** (*View ▸ Statistics*, or the *Statistics* view of the detail pane) summarise the events
currently listed: how many, per level, the time they span, and the most frequent messages and
exceptions. Numbers, ids and quoted values count as one, so *Order 41 shipped* and *Order 42 shipped* are
one line. Click a line to show only those events.

## Export

**Export** (*File ▸ Export…*, Ctrl+S) writes the events in the list, or just the selected ones, as CSV,
JSON lines (with the message template and properties of structured events), a self-contained HTML page,
the original lines, or a Markdown table. Events are always written
oldest first. In a CSV, text that starts with `=`, `+`, `-` or `@` gets a leading `'` so a spreadsheet
never runs it as a formula. Right-click ▸ *Copy as Markdown table* puts the selected events on the clipboard,
ready for a ticket.

## View options

- **Newest events first** lists the newest event at the top; new events then arrive there.
- **Wrap long messages** shows a long message on two lines instead of cutting it off. Every row stays the
  same height.
- **Time column** shows each event's time since the previous event, or since the selected one
  (*+120 ms*, *+3.204 s*), instead of its timestamp. This setting is not remembered.
- **Dates:** when every event of a log is on one day, the rows show the time only and the column header
  gives the date. A log that spans days, and a timestamp format you set yourself, show in full on every
  row. Copy and export always carry the whole timestamp.
- **Columns:** right-click the list header to hide or show the Time, Level, Context and Source columns, and
  drag a header edge (or focus it and use the arrow keys; Home resets) to resize. The layout, the row order,
  wrapping and the timeline are remembered.

| Shortcut | Action |
|---|---|
| Ctrl+S | Export the events |
