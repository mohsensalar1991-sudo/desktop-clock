# Desktop Clock 1.0.0

A minimal, native clock for Windows 11, built to sit on a second monitor while
video plays fullscreen. Persian (Solar Hijri) and Gregorian dates, fully
customisable.

## Download

`DesktopClock.exe` — single file, self-contained, x64. No .NET runtime install,
no administrator rights.

First run shows a SmartScreen prompt (the EXE is not code-signed): **More info →
Run anyway**.

## What is in this release

- Clock, Persian date and Gregorian date lines, each independent: visibility,
  format, font, size, weight, colour and numeral system (English or Persian).
- 12-hour and 24-hour time, optional seconds. With seconds hidden the clock
  repaints once a minute and touches no CPU in between.
- Background: fully transparent, semi-transparent or solid, with colour,
  0–100% opacity, rounded corners, optional border and padding.
- Three built-in looks — Minimal, Classic, Cinema — plus your own presets.
- Settings window with live preview, Apply, Cancel and restore-defaults.
- Multi-monitor: automatic detection, a named display to pin to, per-monitor
  DPI, drag to move, position remembered across restarts, display disconnects
  and reconnects.
- Always on top, optional re-assertion over borderless-fullscreen video,
  click-through, position lock, hide/show without quitting.
- System tray icon with menu; single instance.
- Global shortcuts (default Ctrl+Alt+H shows and hides the clock), with conflict
  reporting.
- Auto-hide while chosen applications are in front (handy for fullscreen
  players that render in exclusive mode).
- Optional start with Windows (per-user, no admin rights), portable mode,
  JSON configuration with export/import and automatic repair.

## Calendar accuracy

Persian dates use the Borkowski / Jalaali 33-year break rule, exact from 1799
to 2254. The automated tests check it against reference dates and compare it
day by day with the browser's Persian calendar: the only disagreement is two
22nd–23rd century years, documented in Known limitations §4a.

## Known limitations

- Exclusive-fullscreen video cannot be covered by any window; use the auto-hide
  feature for those players.
- Font weights render as Regular or Bold (GDI+ has two).
- No code signing.

Full list: `KNOWN-LIMITATIONS.md`.

## Documentation

- `PERSIAN-INSTALL.md` — راهنمای نصب (Persian install guide)
- `PERSIAN-MANUAL.md` — راهنمای کاربر (Persian user manual)
- `KNOWN-LIMITATIONS.md`
- `settings.example.json` — annotated example configuration

Source: https://github.com/mohsensalar1991-sudo/desktop-clock
