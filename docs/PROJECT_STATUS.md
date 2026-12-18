# Project status

## v1.0.3 development — in progress on `feature/ui-ux-v1.0.3`

Work on v1.0.3 happens only on the branch `feature/ui-ux-v1.0.3`; `main` and
the v1.0.2 release are not modified. Every stage is committed, built and
tested on GitHub Actions, and frozen by an annotated checkpoint tag before the
next stage starts — see `docs/GIT_CHECKPOINTS.md` for the stage table, the
commit SHAs, the test results and the rollback procedure.

- Baseline: the v1.0.2 release commit is `43461db` (the `v1.0.2` tag), kept
  also by `backup/v1.0.2-stable`; the branch starts from `3a7fbfb` (`main`,
  which is v1.0.2 plus three documentation/manifest-only commits).
- Stage 0: baseline inspection and the recovery system (checkpoint tags
  created by the pipeline from `.github/checkpoint-tags`, only after the core
  tests, Windows UI tests, publish and executable check pass).
- Stage 1: the settings window opens with every navigation button laid out and
  the window inside the display's work area; the chosen size is saved in
  `settings.ui.json` and restored. Checkpoint at `d696cd3`
  (`checkpoint/v1.0.3-stage-1-settings-layout`); run 50301220033 — 166 core and
  71 Windows UI tests passed.
- Stage 2: every visible text of the settings window, the tray, the clock's
  menu and the error dialogs comes from one bilingual table
  (`Core/Localization/Strings.cs`, English and Persian) in the current
  language; the enum captions come from the same table. Checkpoint at `9a5f5f3`
  (`checkpoint/v1.0.3-stage-2-localization-core`); run 50306038209 — 175 core
  and 72 Windows UI tests passed.
- Stage 3A: the interface language can be chosen on the General page (an
  Interface card, English / فارسی in their own scripts), saved immediately in
  `settings.ui.json` (`"language": "en"/"fa"` — never in the clock's
  `settings.json`), restored at start-up, and applied to the settings window,
  the tray menu and the clock's menu (in place, with the menu's reading
  direction). Switching rebuilds the window from the same edit clone: unsaved
  edits, the selected page and the window size survive; Cancel does not undo
  it; no preview is raised and the clock's settings are untouched. Checkpoint
  at `0685e7f` (`checkpoint/v1.0.3-stage-3a-language-selection`); run
  50327066038 — 176 core and 89 Windows UI tests passed.
- Stage 3B: Persian lays the settings window out right to left — the
  navigation column on the right, each row with the control on the left and
  its label on the right, labels and check boxes right-aligned through the
  inherited `RightToLeft`, the check-box hint inset from the right, the footer
  packed from the left (OK, Apply, Cancel) with the status text on the right,
  the slider readout left of the track, the colour swatch and hex text on the
  right, the navigation glyph on the left with the accent bar on the right;
  the hotkey box stays left-to-right and every combo drop-down is measured
  from its widest caption in the current font. English keeps the previous
  left-to-right layout; `RightToLeftLayout` stays false and the placement is
  stated explicitly in `SettingsLayoutMetrics` (no implicit mirroring).
  Checkpoint at `1d556fd` (`checkpoint/v1.0.3-stage-3b-persian-rtl`); run
  50351481891 — 176 core and 129 Windows UI tests passed. Stage 3 is complete.

| Stage | State |
|---|---|
| 0 — baseline and recovery preparation | done — `453af19`, `checkpoint/v1.0.3-stage-0-baseline` |
| 1 — Settings initial size and layout | done — `d696cd3`, `checkpoint/v1.0.3-stage-1-settings-layout` |
| 2 — Persian/English localization infrastructure | done — `9a5f5f3`, `checkpoint/v1.0.3-stage-2-localization-core` |
| 3A — interface language selection and persistence | done — `0685e7f`, `checkpoint/v1.0.3-stage-3a-language-selection` |
| 3B — Persian RTL and English LTR layout | done — `1d556fd`, `checkpoint/v1.0.3-stage-3b-persian-rtl` |
| 4 — Control visual states | pending — next (awaiting approval) |
| 5 — Standard window controls | pending |
| 6 — Settings UI/UX refinement and preview | pending |
| 7 — Application icon | pending |
| 8 — Full regression and release preparation | pending |

## Shipped: v1.0.2

| | |
|---|---|
| Version | 1.0.2 |
| State | **Bug-fix release: the blank settings window, the monitor jump-back and always-on-top over video are fixed; the fixed background is now the default; 166 core + 51 Windows UI tests green; EXE published to release v1.0.2** |
| Release | https://github.com/mohsensalar1991-sudo/desktop-clock/releases/tag/v1.0.2 |
| EXE | https://github.com/mohsensalar1991-sudo/desktop-clock/releases/download/v1.0.2/DesktopClock.exe — 55,670,810 bytes (a few bytes vary per build), file version 1.0.2.0 |
| Superseded | v1.0.1 (blank settings window) and v1.0.0 (crashed on start-up) — kept for the record, do not use |
| Architecture | C# / .NET 10 LTS, WinForms + raw Win32 (see `ARCHITECTURE.md`) |
| Platform | Windows 11 x64 (ARM64 buildable) |
| Distribution | One self-contained single-file EXE, no runtime install, no admin |

## What is done

### Core (`src/DesktopClock.Core`, platform independent)

- [x] `JalaliCalendar` — Borkowski/Jalaali break-year rule, exact 1799–2254
- [x] `JalaliDate` — validated value type, month/weekday names, day-of-year
- [x] `ClockTextFormatter` — 12/24-hour, seconds, both numeral systems, three
      independent date formats, configurable line order, redraw scheduling
- [x] `ClockSamples` — the widest text the settings can produce (widest digit,
      every weekday × month, numeric and ISO forms, 12-hour markers)
- [x] `NumeralConverter` — Latin ↔ Persian digits, reversible
- [x] `GregorianNames` — fixed English tables, independent of the user's locale
- [x] Settings model — versioned (schema 2), three built-in presets, fixed
      background on by default, clock alignment, card shadow
- [x] `SettingsStore` — atomic save, corruption quarantine, tolerant parse,
      schema 1 → 2 migration, export/import
- [x] `SettingsValidator` — clamps and repairs every value, reports what changed
- [x] `ColorUtil`, `HotkeyText`, `EnumDisplay`, `FileLog`

### Application (`src/DesktopClock.App`)

- [x] Layered widget window with per-pixel alpha (`UpdateLayeredWindow`)
- [x] Fully transparent / solid / semi-transparent, rounded corners, optional border
- [x] Never in the taskbar or Alt+Tab; never takes focus
- [x] Drag to move, position persisted, position lock
- [x] Fixed background size by default (`ClockSamples` + cached measurement,
      text centred inside the card)
- [x] Text shadow strength and card shadow with room outside the card
- [x] Always on top: re-asserts the topmost band only when a visible window in
      front overlaps the clock; `AttachThreadInput` gives the foreground
      permission without taking focus; re-armed on foreground changes
- [x] Click-through, with the tray icon and a hotkey as escape routes
- [x] Per-monitor DPI v2, monitor enumeration with work areas
- [x] Monitor identity by device name; nearest display for a pointer in no
      display; "Remember position" follows the display under the clock; survives
      disconnect, reconnect, resolution and layout changes
- [x] System tray icon and menu; double-click opens settings
- [x] Single instance: named mutex for exclusion, registered message for hand-over
- [x] Global hotkeys with conflict detection, routed by a message filter
- [x] Auto-hide while chosen applications are in front (WinEvent hook, no polling)
- [x] Settings window: 8 pages, explicit layout, DPI-scaled, live preview,
      Apply / Cancel / OK, restore defaults, per-page error reporting
- [x] Export / import settings
- [x] Optional start with Windows (HKCU Run key), portable mode

### Delivery

- [x] `tools/Build.ps1`, `tools/Test.ps1`, `tools/Publish.ps1`
- [x] GitHub Actions: core tests on Linux, Windows UI tests + app build +
      single-file EXE on Windows
- [x] `README.md`, `ARCHITECTURE.md`, `KNOWN-LIMITATIONS.md`, `TEST_REPORT.md`
- [x] Persian install guide and user manual
- [x] `settings.example.json` (schema 2)

## Test state

| | |
|---|---|
| Core unit tests | **166 defined, 166 passing** on the Linux runner |
| Windows UI tests | **51 tests, all passing on the `windows-latest` runner** — settings window layout (5), monitor resolution (12), fixed card and shadows with real GDI+ measurement (10), topmost band (4), plus the 19 from v1.0.1 |
| App build | ✅ builds on `windows-latest` (0 errors, 8 style warnings) |
| Publish | ✅ `DesktopClock.exe` produced — 55,670,810 bytes (a few bytes vary per build), file version 1.0.2.0 — uploaded as the `DesktopClock-win-x64` artifact and attached to release `v1.0.2` |
| Last verified run | run 50273549017, commit `0b84503` — code `6b917de`, verified green in run 50272523595; both jobs green again (both jobs green) |
| What cannot be tested here | the manual checklist in `TEST_REPORT.md` §6 (two monitors, a real video player, sign-in startup, idle resource use) |

### v1.0.2 defects and their fixes

- **Blank settings window.** The v1.0.1 page layout (nested `AutoSize` +
  `Dock = Top` panels in `AutoScroll` containers, a top-down `FlowLayoutPanel`
  measured with width 0) collapsed the page to zero height. The window now lays
  everything out explicitly (`StackPanel`, `CardPanel`), DPI-scaled, with an error
  page if a build fails. The first rewrite also had a `NullReferenceException`
  (`Padding` set before `Body` in `CardPanel`), found by the new log assertion in
  the Windows UI tests and fixed before release.
- **The clock jumped back to the primary display.** A drag never updated the
  remembered display name, and a pointer in no display resolved to the primary
  instead of the nearest display. "Remember position" now follows the display
  under the clock.
- **Always on top was ignored from a background process.** `SetWindowPos` is
  subject to the foreground lock — probed on the Windows runner: it returned true
  and did nothing while another process owned the foreground, which is exactly
  the fullscreen-video case. The call now attaches to the foreground thread for
  its duration (`AttachThreadInput`) without taking focus, and the guard only
  re-asserts when a visible window in front overlaps the clock.
- **Fixed background by default.** Configuration schema 2 turns `fixedSize` on for
  1.0.0/1.0.1 files; from schema 2 on it is the user's choice. New controls:
  clock alignment, text shadow, card shadow, independent date fonts and weights.

Full account in `DEVELOPMENT_LOG.md`.

## Known gaps (deliberate, documented)

| Gap | Reason |
|---|---|
| Exclusive-fullscreen overlay | impossible without a driver or injection — `KNOWN-LIMITATIONS.md` §1 |
| A player that keeps forcing its own "Stay on Top" (PotPlayer: Always) | player setting, documented in `KNOWN-LIMITATIONS.md` §1 |
| Exact font weights | GDI+ has two; the value is stored for a future renderer §2 |
| Two Persian years differ from ICU by a day | published rule vs ICU self-contradiction — §4a |
| No auto dark/light theme follow | design decision §11 |
| No code signing | needs a paid certificate §5 |
| Runtime RSS/CPU/startup figures | not measured — no Windows desktop here; the checklist says how |

## Next steps, in priority order

1. **Run the manual checklist** in `TEST_REPORT.md` §6 on a Windows 11 machine
   with two displays — items 31–37 are the v1.0.2 behaviour (settings window at
   several DPI scales, dragging between monitors, unplug/replug, fixed background,
   shadows, PotPlayer).
2. Fix anything the checklist uncovers.
3. Record the measured memory/CPU/startup numbers in `TEST_REPORT.md` §4
   (currently stated as unmeasured, on purpose).
4. Next features, as time allows: custom preset management (save, rename,
   delete), a second timezone line, the monitor name in the tray tooltip.
