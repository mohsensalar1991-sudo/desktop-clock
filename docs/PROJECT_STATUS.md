# Project status

| | |
|---|---|
| Version | 1.0.1 |
| State | **Bug-fix release: v1.0.0's start-up crash fixed; core and Windows UI tests green; EXE published to release v1.0.1** |
| Release | https://github.com/mohsensalar1991-sudo/desktop-clock/releases/tag/v1.0.1 |
| Superseded | v1.0.0 — crashed on start-up on Windows; kept for the record, do not use |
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
- [x] Single instance: named mutex for exclusion, registered message for hand-over
- [x] Global hotkeys with conflict detection, routed by a message filter
- [x] Auto-hide while chosen applications are in front (WinEvent hook, no polling)
- [x] Settings window: 8 pages, live preview, Apply / Cancel / OK, restore defaults
- [x] Export / import settings
- [x] Optional start with Windows (HKCU Run key), portable mode

### Delivery

- [x] `tools/Build.ps1`, `tools/Test.ps1`, `tools/Publish.ps1`
- [x] GitHub Actions: core tests on Linux, Windows UI regression tests + app build + single-file EXE on Windows
- [x] `README.md`, `ARCHITECTURE.md`, `KNOWN-LIMITATIONS.md`, `TEST_REPORT.md`
- [x] Persian install guide and user manual
- [x] `settings.example.json`

## Test state

| | |
|---|---|
| Core unit tests | **152 defined, 152 passing** on the Linux runner (includes 14 new `InstanceIdentityTests`) |
| Windows UI tests | **20 tests, all passing on the `windows-latest` runner** — they create a real HWND, so they are the only ones that can catch the v1.0.0 crash |
| App build | ✅ builds on `windows-latest` (0 errors, 4 style warnings) |
| Publish | ✅ `DesktopClock.exe` produced — 55,659,210 bytes, file version 1.0.1 — uploaded as the `DesktopClock-win-x64` artifact and attached to release `v1.0.1` |
| Last verified run | run 50234784276, commit `2643652` (both jobs green, 20/20 UI tests) |
| What cannot be tested here | the manual checklist in `TEST_REPORT.md` §6 (two monitors, a real video player, sign-in startup) |

### v1.0.0 defect and its fix

`WidgetForm.CreateParams` assigned an unregistered string to
`CreateParams.ClassName`. WinForms treats that value as an existing system class
to derive from, so `Form.CreateHandle` threw
`Win32Exception: Window class name is not valid` before the first frame. The same
string was the single-instance lookup and could not have worked either.

Fixed by removing the assignment, keeping every extended style, and separating the
two responsibilities: a named mutex for exclusion and a registered window message
for hand-over. Two further defects on the same path were fixed at the same time
(`WM_HOTKEY` was never delivered; version properties did not exist). Full account
in `DEVELOPMENT_LOG.md`.

## Known gaps (deliberate, documented)

| Gap | Reason |
|---|---|
| Exclusive-fullscreen overlay | impossible without a driver or injection — `KNOWN-LIMITATIONS.md` §1 |
| Exact font weights | GDI+ has two; the value is stored for a future renderer §2 |
| Two Persian years differ from ICU by a day | published rule vs ICU self-contradiction — §4a |
| No auto dark/light theme follow | design decision §11 |
| No code signing | needs a paid certificate §5 |
| Runtime RSS/CPU/startup figures | not measured — no Windows desktop here; the checklist says how |

## Next steps, in priority order

1. **Run the manual checklist** in `TEST_REPORT.md` §6 on a Windows 11 machine
   with two displays. The first item is now the start-up itself, which is what
   v1.0.0 failed.
2. Fix anything the checklist uncovers.
3. Record the measured memory/CPU/startup numbers in `TEST_REPORT.md` §4
   (the section currently states they are unmeasured, on purpose).
