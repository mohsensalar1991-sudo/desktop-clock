# Project status

| | |
|---|---|
| Version | 1.0.0 |
| State | **Version 1 feature-complete; unit tests green; Windows build in CI** |
| Architecture | C# / .NET 10 LTS, WinForms + raw Win32 (see `ARCHITECTURE.md`) |
| Platform | Windows 11 x64 (ARM64 buildable) |
| Distribution | One self-contained single-file EXE, no runtime install, no admin |

## What is done

### Core (`src/DesktopClock.Core`, platform independent)

- [x] `JalaliCalendar` — Borkowski/Jalaali break-year rule, exact 1178–1633 Jalali
- [x] `JalaliDate` — validated value type, month/weekday names, day-of-year
- [x] `ClockTextFormatter` — 12/24-hour, seconds, both numeral systems, three
      independent date formats, configurable line order, redraw scheduling
- [x] `NumeralConverter` — Latin ↔ Persian digits, reversible
- [x] `GregorianNames` — fixed English tables, independent of the user's locale
- [x] Settings model — versioned, 8 sections, three built-in presets
- [x] `SettingsStore` — atomic save, corruption quarantine, tolerant parse,
      migration, export/import
- [x] `SettingsValidator` — clamps and repairs every value, reports what changed
- [x] `ColorUtil`, `HotkeyText`, `EnumDisplay`, `FileLog`

### Application (`src/DesktopClock.App`)

- [x] Layered widget window with per-pixel alpha (`UpdateLayeredWindow`)
- [x] Fully transparent / solid / semi-transparent, rounded corners, optional border
- [x] Never in the taskbar or Alt+Tab; never takes focus
- [x] Drag to move, position persisted, position lock
- [x] Always on top with topmost-band re-assertion
- [x] Click-through, with the tray icon and a hotkey as escape routes
- [x] Per-monitor DPI v2, monitor enumeration with work areas
- [x] Monitor identity by device name; survives disconnect, reconnect, resolution
      and layout changes; never silently strands on the primary
- [x] System tray icon and menu; double-click opens settings
- [x] Single instance with hand-over to the running copy
- [x] Global hotkeys with conflict detection
- [x] Auto-hide while chosen applications are in front (WinEvent hook, no polling)
- [x] Settings window: 8 pages, live preview, Apply / Cancel / OK, restore defaults
- [x] Export / import settings
- [x] Optional start with Windows (HKCU Run key), portable mode

### Delivery

- [x] `tools/Build.ps1`, `tools/Test.ps1`, `tools/Publish.ps1`
- [x] GitHub Actions: core tests on Linux, app build + single-file EXE on Windows
- [x] `README.md`, `ARCHITECTURE.md`, `KNOWN-LIMITATIONS.md`, `TEST_REPORT.md`
- [x] Persian install guide and user manual
- [x] `settings.example.json`

## Test state

| | |
|---|---|
| Unit tests | 133 defined, executed on a Linux runner |
| Last result | see the badge/run state on GitHub; the calendar boundary fix (commit `105b763`) is the current head |
| What cannot be tested here | everything requiring a Windows desktop — see `TEST_REPORT.md` §6 |

## Known gaps (deliberate, documented)

| Gap | Reason |
|---|---|
| Exclusive-fullscreen overlay | impossible without a driver or injection — `KNOWN-LIMITATIONS.md` §1 |
| Exact font weights | GDI+ has two; the value is stored for a future renderer §2 |
| No auto dark/light theme follow | design decision §11 |
| No code signing | needs a paid certificate §5 |
| Runtime performance figures | not measured — no Windows machine; the checklist says how to measure |

## Next steps, in priority order

1. **Run the manual checklist** in `TEST_REPORT.md` §6 on a Windows 11 machine
   with two displays. Items 5–8 (monitor disconnect/reconnect and DPI) and 13–14
   (live preview / Cancel) are the ones most worth confirming first.
2. Fix anything the checklist uncovers.
3. Record the measured memory/CPU/startup numbers in `TEST_REPORT.md` §4
   (the section currently states they are unmeasured, on purpose).
4. Publish a tagged release (`git tag v1.0.0 && git push --tags`) so the workflow
   attaches the EXE to a GitHub release.
