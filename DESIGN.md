---
name: LogLens
description: A quiet, native desktop log grid where colour appears only to say how severe an event is.
colors:
  level-unknown: "#8A8A8A"
  level-verbose: "#6B6B6B"
  level-debug: "#4F6A78"
  level-information: "#1565C0"
  level-warning: "#F2B100"
  level-error: "#C62828"
  level-fatal: "#7B1043"
  mark-verbose-dark: "#9A9A9A"
  mark-debug-dark: "#8FA8B5"
  mark-information-dark: "#5AA2F0"
  mark-error-dark: "#F0625F"
  mark-fatal-dark: "#E79AC6"
  on-badge-light: "#FFFFFF"
  on-badge-dark: "#141414"
  tint-warning-light: "#F2B10030"
  tint-error-light: "#C628281E"
  tint-fatal-light: "#7B10432E"
  tint-warning-dark: "#F2B10028"
  tint-error-dark: "#EF535030"
  tint-fatal-dark: "#A3237A4A"
typography:
  row-text:
    fontFamily: "Inter, Segoe UI"
    fontSize: "12px"
    fontWeight: 400
    lineHeight: "16px"
  column-header:
    fontFamily: "Inter, Segoe UI"
    fontSize: "12px"
    fontWeight: 600
  badge-label:
    fontFamily: "Inter, Segoe UI"
    fontSize: "11px"
    fontWeight: 600
    letterSpacing: "0.04em"
  code:
    fontFamily: "Cascadia Mono, Consolas"
    fontSize: "12px"
    fontWeight: 400
rounded:
  stripe-sm: "1.5px"
  stripe: "2px"
  badge: "3px"
  panel: "8px"
spacing:
  xs: "2px"
  sm: "4px"
  md: "6px"
  lg: "8px"
  xl: "12px"
components:
  level-badge-information:
    backgroundColor: "{colors.level-information}"
    textColor: "{colors.on-badge-light}"
    typography: "{typography.badge-label}"
    rounded: "{rounded.badge}"
    height: "18px"
  level-badge-warning:
    backgroundColor: "{colors.level-warning}"
    textColor: "{colors.on-badge-dark}"
    typography: "{typography.badge-label}"
    rounded: "{rounded.badge}"
    height: "18px"
  level-badge-error:
    backgroundColor: "{colors.level-error}"
    textColor: "{colors.on-badge-light}"
    typography: "{typography.badge-label}"
    rounded: "{rounded.badge}"
    height: "18px"
  level-badge-fatal:
    backgroundColor: "{colors.level-fatal}"
    textColor: "{colors.on-badge-light}"
    typography: "{typography.badge-label}"
    rounded: "{rounded.badge}"
    height: "18px"
  log-row:
    typography: "{typography.row-text}"
    padding: "0 8px"
    height: "24px"
  log-row-warning-light:
    backgroundColor: "{colors.tint-warning-light}"
  log-row-error-light:
    backgroundColor: "{colors.tint-error-light}"
  log-row-fatal-light:
    backgroundColor: "{colors.tint-fatal-light}"
  log-row-warning-dark:
    backgroundColor: "{colors.tint-warning-dark}"
  log-row-error-dark:
    backgroundColor: "{colors.tint-error-dark}"
  log-row-fatal-dark:
    backgroundColor: "{colors.tint-fatal-dark}"
  level-stripe:
    backgroundColor: "{colors.level-error}"
    rounded: "{rounded.stripe}"
    width: "4px"
---

# Design System: LogLens

## Overview

**Creative North Star: "The Read-Only Lens"**

LogLens is a clear, neutral window onto someone else's evidence. The chrome is stock Windows 11 Fluent (Mica, the system tab strip, standard buttons) and stays out of the way, so the log is the only thing with a point of view. Colour is rationed: it appears where an event's severity needs a second look, where a live state is held back, and where the selection is. Everything else is the system's own neutrals.

The density is a working tool's: 24 px rows at 12 px Inter, a 40 px level column, a time column in secondary text so the message leads. The look is deliberately not branded. Identity lives in the precision of the details: tabular numerals so timestamps align, one row height everywhere, a severity palette that holds its contrast in light and dark.

The reference scene is a developer or support engineer with a customer's log open next to an editor, in either theme, possibly on a high-contrast desktop, scanning hundreds of rows for the one that went wrong.

**Key Characteristics:**
- Native Fluent chrome on Mica (solid themed background on Windows 10); no custom controls where Fluent has one.
- The Avalonia app (Linux, macOS) has a solid background and gives its buttons the light fill and fine edge of WinUI (`Themes/Colors.axaml`) in place of the grey of its theme. In a narrow list its Context and Source columns narrow, then hide, so that the message keeps 160 px.
- One severity palette, reused by badges, filter stripes, statistics stripes, the timeline and the detail header. In dark theme the marks use lighter shades of the same hues; badges don't change.
- Colour supports words, never replaces them: the level is always written in the badge.
- Flat and tonal; state is shown by tint and outline, not by shadow.
- Follows the user's theme, font, font size and row density; in high contrast the user's palette wins.

## Colors

A severity ramp from neutral grey through blue to amber, red and plum, set against the system's own surfaces. The accent is the user's Windows accent colour, used only for selection and bookmarks.

### Primary
- **Information Blue** (#1565C0): the badge for Information, the most common level. White text, 5.8:1.

### Secondary
- **Warning Amber** (#F2B100): the Warning badge, with near-black text (10.5:1).
- **Error Red** (#C62828): the Error badge, white text (5.6:1).
- **Fatal Plum** (#7B1043): the Fatal badge, white text (10.9:1). Distinct from red by hue as well as depth, so Fatal never reads as "a stronger Error" at a glance.

### Tertiary
- **Slate Debug** (#4F6A78): Debug, white text (5.9:1).
- **Graphite Verbose** (#6B6B6B): Verbose, white text (5.3:1).
- **Pale Grey Unknown** (#8A8A8A): events with a level the parser could not map; near-black text (6.2:1). Unparsed lines get no badge at all.

### Neutral
- **System surfaces and text** (theme resources): all backgrounds, dividers and text come from the Fluent theme (`TextFillColorPrimary` / `Secondary`, Mica or the solid layer). Secondary text carries the time column, the Context and Source columns, and captions.
- **Row tints** (translucent, per theme): a wash of the badge hue under Warning, Error and Fatal rows. Light uses the badge hues at about 12–18% (#F2B10030, #C628281E, #7B10432E). Dark uses lighter hues, because the badge shades are too deep to show on a dark surface (#F2B10028, #EF535030, #A3237A4A).
- **Live state** (system fills): green (`SystemFillColorSuccess`) for "● Live", amber (`SystemFillColorCaution`) for paused, waiting or reconnecting. The words are always shown too.

### Severity marks
Stripes and timeline shapes are thin graphics and need 3:1 against their surface. Light theme uses the badge colours. Dark theme uses lighter shades: Verbose #9A9A9A, Debug #8FA8B5, Information #5AA2F0, Warning #F2B100, Error #F0625F, Fatal #E79AC6 (Unknown stays #8A8A8A), all at least 3.6:1 on the dark control and layer fills. High contrast uses system colours.

### Named Rules
**The Word Comes First Rule.** Level is never conveyed by colour alone. Every colour here sits beside text that says the same thing (badge letters, "Live", "Paused — 12 new").

**The Tint Ceiling Rule.** Row tints only add to the badge and only for Warning, Error and Fatal. Text on a tinted row must keep well over 4.5:1 (about 11:1 today in both themes). Selected rows are not tinted; high contrast has no tint at all.

**The Rationed Colour Rule.** Colour marks severity, live state and selection. It is never used to decorate, group or brand.

## Typography

**Log Font:** Inter (shipped inside the app, SIL OFL), falling back to Segoe UI. The user may pick any installed font.
**Chrome Font:** the Fluent default (Segoe UI Variable) for menus, dialogs, captions and the detail header.
**Code Font:** Cascadia Mono, falling back to Consolas, for exceptions and raw text, where alignment matters.

**Character:** Inter's even, open forms keep dense rows legible at 12 px, and its tabular numerals make timestamps line up in a column. Monospace is reserved for code and the query bar, never used as a "technical" costume.

### Hierarchy
- **Row text** (400, 12 px by default, 9–20 px by setting, 16 px line): time, message, context and source cells. The time uses tabular numerals.
- **Column header** (600, the row text size and font): Time, Level, Message, Context and Source. A header never outsizes the cells under it.
- **Badge label** (600, 11 px, fixed, +0.04 em tracking): the three-letter level (VRB, DBG, INF, WRN, ERR, FTL).
- **Detail header** (Fluent Body Strong): level name and full timestamp above the detail pane.
- **Caption** (Fluent Caption, 12 px): status bar, hints, metadata lines, in secondary text.
- **Code** (400, 12 px mono): exception stack traces and raw event text.

### Named Rules
**The Key, Not Content Rule.** The time column is the key to a row, not its content: it is set in secondary text so the message leads. What never changes down the column (the date of a one-day log) goes in the header.

**The Tabular Rule.** Anything that aligns in a column (timestamps, counts) uses tabular numerals.

**The Verbatim Rule.** The text of an event is shown as written. Contextual alternates are off for message, context and source text, so Inter does not draw `1920x1080` as `1920×1080` or `->` as `→`. The time cell keeps them, because it holds only digits and colons. Known gap: the detail pane's message is a `TextBox`, which ignores the typography properties, so it still shows the substitutions.

## Layout

A single full-window grid under a tab strip in the title bar: query bar with Tail and Pause or Refresh at its right, a filter row (level chips, filters) that wraps, a line of quick-filter chips and Clear filters while something filters, the log grid with its sortable header, the detail pane on the right, and a status bar below. Spacing is a 2 / 4 / 6 / 8 / 12 px rhythm: 8 px page and row padding, 6 px between toolbar items, 4 px inside tight groups.

Every row has the same height: 24 px at 12 px text in Comfortable density, 18 px in Compact, growing by whole text lines when messages wrap (two lines). Column widths are fixed defaults the user can drag: Time 160 px (104 px when the log is on one day and the header carries the date), Level 40 px, Context 200 px, Source 160 px. The header and the rows share one metrics source so they cannot drift.

The layout is for a desktop window and follows per-monitor DPI; it does not reflow to a phone-sized width.

### Named Rules
**The One Row Height Rule.** No per-row heights, ever. The viewport counts rows, not pixels; a taller row is a whole-grid change.

## Elevation & Depth

Flat and tonal. Depth comes from Mica and the Fluent layer colours, not from custom shadows. State is shown by overlays and outlines: hover is a 6% wash of the text colour, selection is a 30% wash of the accent colour, keyboard focus is a 1 px strong-stroke outline with 3 px corners, and the selected tab is outlined in the accent colour because Mica makes its fill too close to the strip. Dialogs and flyouts use the platform's own shadow.

### Named Rules
**The Overlay, Not Shadow Rule.** Row state is a translucent overlay in a theme brush, so it works in light, dark and high contrast. Do not add custom shadows or glows.

## Shapes

Small, quiet corners. Badges are 3 px rounded rectangles (18 px tall). Level stripes are slim vertical marks (4 px wide, 1.5–2 px radius) used in filter chips, statistics rows and the detail header. The keyboard focus outline uses 3 px corners. Empty-state panels use 8 px. In high contrast the badge fill is dropped and the badge becomes a 1 px outline in the system text colour.

## Components

### Level Badge
- **Shape:** 3 px radius, 18 px tall, level text centred in 11 px SemiBold.
- **Colour:** per level from the severity ramp, with white or near-black text chosen for at least 4.5:1.
- **High contrast:** no fill; a 1 px outline and system text colour (Unparsed has no badge). The Avalonia app has no system palette to use:
  its text is black on white or white on black, and a selected row is filled with the accent colour, with black or white on it.

### Log Row
- **Cells:** time (secondary text, tabular), level badge, exception marker (a stack-trace glyph in secondary text, never a severity colour), optional Context, message (one line, trimmed with an ellipsis), optional Source.
- **States:** hover is a 6% text wash; selected is a 30% accent wash and removes the level tint; the active row has a 1 px focus outline; a bookmarked row has a 4 px accent bar at its left edge.
- **Level tint:** Warning, Error and Fatal rows carry a translucent hue wash (see Colors).

### Level Stripe
- A 4 px wide rounded mark in the mark colour of a level (see Severity marks). Used in the level filter chips, the statistics rows and the detail header so the same level reads the same everywhere. It is decorative: the level is also written in words beside it.

### Filter Chips and Toolbar
- Standard Fluent toggle buttons and drop-downs, 8 px horizontal padding, 6 px spacing; each level chip leads with its stripe and ends with its count.
- No row of controls scrolls sideways: the filter row wraps. Tail, Pause and Refresh are pinned at the right of the query row. Clear filters sits with the quick-filter chips on a line that is only there while something filters; the hide rules don't count, they keep their own toggle.
- Level chips are neutral, not accent-filled: an accent fill hides the stripe. On is the normal control fill with stripe and count. Off has no fill and secondary text, a struck-through label and no stripe. Only the brushes are replaced, so hover, pressed, focus, disabled and toggle states stay Fluent's; high contrast keeps the platform colours.

### Query Suggestions
- A flyout-like list under the query bar, never focused: the caret stays in the box. Solid layer fill, flyout stroke, the platform's overlay corners, no custom shadow. Each line is the text to be written in the code font, with what it means in caption text at the right.
- No line is highlighted until Down or Up, so Enter keeps applying the query and Tab keeps moving focus. The highlight is the platform's list selection, and a screen reader is told the count when the list opens and each line as it is highlighted.

### Settings Dialog
- The sections are a list on the left, with the platform's list selection; one section shows at a time, scrolling by itself. The dialog keeps one height, shrinking only to fit a small window. A problem that stops Save is named below both columns, its section opened and its field focused.

### Empty Results
- When the filters leave nothing, the list area explains it instead of showing a blank grid: a subtitle heading, one line per filter in force with a divider under it (what it is, how many events it hides in caption text, a Remove button), then Clear filters. At most 460 px wide, centred, scrolling if it has to. No colour: nothing here is a severity.

### Timeline
- Above the grid, shown by default.
- Bars show how many events each slice of time has, stacked by level. A lane under them marks the worst level of each slice that has a warning or worse: Warning 5 px, Error 10 px, Fatal 14 px long, so a single error is visible and length says what colour says. Bars and marks use the mark colours; in high contrast both take the text colour.

### Status Bar
- Fluent Caption text in secondary colour. The live state text takes green or amber tone, and always writes the state out.

### Detail Pane
- Three views chosen at the top: Event, Statistics (about the whole list) and Bookmarks. Picking a row in the list goes back to Event. Event is one scrolling column: header with the level stripe, level name, full timestamp and location; the message; the exception with its Copy exception button, only when there is one; template and properties for structured logs; and a collapsed Raw text expander. Sections are headed in Body Strong and spaced 14 px apart. Exception and raw text are set in the code font, wrap, and are selectable.
- Two fifths of the window (280 to 640 px) until sized. A grip on its left edge (a 3 by 32 px pill in a 9 px strip) resizes it with the pointer or the arrow keys and leaves the list at least 320 px. A flat button at the right end of the level row, "Hide details" or "Show details", hides and shows it, as Ctrl+D does.

### Tab Strip
- Fluent TabView in the title bar, tabs on the bottom edge, the selected tab outlined in the accent colour.

## Do's and Don'ts

### Do:
- **Do** write the level in words wherever you show its colour.
- **Do** reuse the one severity palette for any new level mark, including the timeline and any future chart.
- **Do** use Fluent theme resources (`TextFillColor*`, `SystemFillColor*`, `AccentFillColor*`) for everything that is not severity, so light, dark and high contrast work without extra code.
- **Do** set brushes through `{ThemeResource …}` or styles, and give any new tint or state colour a Light, Dark and HighContrast entry.
- **Do** check contrast on the real combination (text over tint over surface) in both themes before adding a tint.
- **Do** keep every row the same height and keep header and row widths coming from the same metrics.

### Don't:
- **Don't** use colour for decoration, grouping or branding; colour is for severity, live state and selection.
- **Don't** tint more levels than Warning, Error and Fatal, or tint a selected row.
- **Don't** restyle Fluent controls, tabs or dialogs beyond the existing Mica tab outline and the neutral level chips.
- **Don't** use cards, per-row heights or `ListView` for the event list.
- **Don't** add custom drop shadows, glows or gradients.
- **Don't** rely on a coloured mark alone to say something; pair it with text.
