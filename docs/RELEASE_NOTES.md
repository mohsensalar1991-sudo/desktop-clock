# Desktop Clock 1.0.2

A minimal, native clock for Windows 11, built to sit on a second monitor while
video plays fullscreen. Persian (Solar Hijri) and Gregorian dates, fully
customisable.

**This release fixes the settings window that opened blank in 1.0.1, the clock
jumping back to the primary display when dragged to a second one, and
always-on-top over fullscreen video. It also makes the background a fixed size
by default.**

## Download

`DesktopClock.exe` — single file, self-contained, x64. No .NET runtime install,
no administrator rights.

First run shows a SmartScreen prompt (the EXE is not code-signed): **More info →
Run anyway**.

## Fixes

### The settings window opened blank (1.0.1)

The window, the navigation and the page containers were all created, but the
pages had a height of zero, so nothing showed. The pages were built from nested
`AutoSize` + `Dock = Top` panels inside `AutoScroll` containers, and a
top-down `FlowLayoutPanel` measured with width 0 comes out with no usable size,
which collapsed the whole page. The settings window is now laid out
explicitly — every row has the height of its own content, computed from the
measured text, and every size is written in 96-DPI units and scaled to the
display — so it no longer depends on the order in which WinForms measures
auto-sized, docked controls. A failure while building the window is now logged
and shown inside the window instead of leaving it empty.

### The clock jumped back to the primary display

Dragging the clock towards a second display could make it spring back to the
primary. Two causes:

- The display the clock was remembered on came only from the saved display
  name, which was never updated when the clock was dragged. "Remember position"
  now follows the display the clock is actually on, and dragging across
  displays updates the remembered display as well as the position.
- A pointer between two displays (or on the edge of a rotated one) fell back
  to the primary display. It now goes to the nearest display.

The display and the position are saved the moment the drag ends. A display
that is unplugged and plugged back in is recognised by its device name, then
by the remembered position, and the clock returns to where it was; while a
display is missing its remembered name and position are kept rather than
overwritten. A saved position is clamped into the work area of the display it
is on, including negative coordinates, so it stays reachable after a resolution
change.

### Always on top over fullscreen video

The clock re-asserted its topmost position on a fixed four-second timer,
whether or not anything was above it. It now checks the Z-order first and only
raises itself when a visible topmost window is actually in front of it and
overlaps it, without taking focus. The check starts at once and then backs off
from one second to eight seconds while nothing covers the clock. The program
also watches the foreground window and re-checks within a moment of another
application coming to the front, which is when a player goes fullscreen or puts
itself on top.

This covers borderless-fullscreen windows and players that become topmost
(PotPlayer's "Stay on Top", for example). Exclusive fullscreen and protected
video surfaces are outside what any normal window can draw over — see Known
limitations.

### The background is now a fixed size

The card used to grow and shrink every time a digit changed width. It is now
sized once from the widest text the current settings can produce — the widest
digit in every position, every weekday and month name in both calendars, with
and without seconds and with 12-hour markers — and the text is centred inside
it. It is recalculated only when a setting that affects it changes, so the
per-second path does no extra measuring. Persian and English digits, 12/24-hour
time, every date format and every DPI scale are covered. The previous
behaviour is still available as a setting ("Fixed background size", on by
default).

## New in the settings window

Every existing setting is still there, and a few that were only in the
configuration file are now controls:

- **Clock alignment** (left, centre, right) inside the card.
- **Text shadow** strength and **card shadow** strength, with independent
  controls. A card shadow above 0 grows the window slightly so the shadow has
  room outside the card.
- **Fixed background size** toggle.
- Independent font, size, weight and colour for the **Persian** and the
  **Gregorian** date (the font was previously shared between the two).
- Shadows and clock alignment are part of a saved appearance preset.

## Configuration

The configuration schema is now 2. A file from 1.0.0 or 1.0.1 is upgraded
automatically on first start: those versions wrote `fixedSize: false` without
ever using it, so the upgrade turns the fixed background on. From schema 2 on,
the stored value is yours. All existing values are kept, and nothing is
discarded.

## Everything else

Unchanged: clock, Persian and Gregorian dates, 12/24-hour time, optional
seconds, transparent/semi-transparent/solid backgrounds with rounded corners,
three built-in looks plus your own, live-preview settings, multi-monitor
placement with DPI handling and disconnect recovery, always-on-top,
click-through, position lock, tray icon, auto-hide for chosen applications,
start with Windows, portable mode, global hotkeys, and JSON settings with
export/import.

## Calendar accuracy

Persian dates use the Borkowski / Jalaali 33-year break rule, exact from 1799
to 2254. The automated tests check it against reference dates and compare it
day by day with the browser's Persian calendar: the only disagreement is two
22nd–23rd century years, documented in Known limitations §4a.

## Known limitations

- Exclusive-fullscreen video cannot be covered by any window; use the auto-hide
  feature for those players. Borderless fullscreen is covered.
- A player that keeps re-asserting its own topmost position while playing (for
  example PotPlayer with "Stay on Top: Always") can still sit above the clock
  during playback; setting the player's stay-on-top option to "While playing in
  fullscreen mode" or "Never" lets the clock stay visible.
- Font weights render as Regular or Bold (GDI+ has two).
- No code signing.

Full list: `KNOWN-LIMITATIONS.md`.

## Documentation

- `PERSIAN-INSTALL.md` — راهنمای نصب (Persian install guide)
- `PERSIAN-MANUAL.md` — راهنمای کاربر (Persian user manual)
- `KNOWN-LIMITATIONS.md`
- `settings.example.json` — annotated example configuration

Source: https://github.com/mohsensalar1991-sudo/desktop-clock
