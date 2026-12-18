# Desktop Clock 1.0.1

A minimal, native clock for Windows 11, built to sit on a second monitor while
video plays fullscreen. Persian (Solar Hijri) and Gregorian dates, fully
customisable.

**This release fixes a start-up crash in 1.0.0. If you downloaded 1.0.0, replace
it — that build did not start on any machine.**

## Download

`DesktopClock.exe` — single file, self-contained, x64. No .NET runtime install,
no administrator rights.

First run shows a SmartScreen prompt (the EXE is not code-signed): **More info →
Run anyway**.

## What was wrong in 1.0.0

The clock window was created with a custom window class name that nobody
registers. Windows Forms treats that value as the name of an existing system
class to derive from, so window creation failed and the program exited
immediately:

```
Win32Exception: Window class name is not valid.
```

The same string was also how a second launch looked for the running copy, which
could not have worked either. Both are fixed:

- The window keeps the class Windows Forms registers; only its extended styles
  are set. Nothing visual or behavioural changed.
- Single instance is now enforced by a named mutex derived from the data folder,
  and a second launch reaches the running copy through a message Windows
  registers by name.

Two further defects on the same path were fixed:

- **Global hotkeys never fired.** The message carrying a hotkey is posted to the
  application's thread queue, not to the clock window, where the code was
  listening. Every shortcut was registered and then ignored. They work now.
- **The published EXE carried a meaningless version number**, because the version
  properties the release script rewrites did not exist in the build file.

## Everything else

Unchanged from 1.0.0: clock, Persian and Gregorian dates (each independent:
visibility, format, font, size, weight, colour, numeral system), 12/24-hour time,
optional seconds, transparent/semi-transparent/solid backgrounds with rounded
corners, three built-in looks plus your own, live-preview settings, multi-monitor
placement with DPI handling and disconnect recovery, always-on-top, click-through,
position lock, tray icon, auto-hide for chosen applications, start with Windows,
portable mode, and JSON settings with export/import.

Existing `settings.json` files are read unchanged.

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
