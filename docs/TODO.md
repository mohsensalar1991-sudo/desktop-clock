# TODO

## v1.0.3 — on `feature/ui-ux-v1.0.3` (see `docs/GIT_CHECKPOINTS.md`)

- [x] Stage 0 — baseline inspection and the recovery system (checkpoint tags,
      `backup/v1.0.2-stable`, `docs/GIT_CHECKPOINTS.md`)
- [x] Stage 1 — Settings initial size and layout: all navigation tabs visible at
      open; size from content clamped to the work area; scrolling preserved;
      size saved/restored; 100/125/150/200% DPI; repeated open/close; monitor
      transitions. Checkpoint `checkpoint/v1.0.3-stage-1-settings-layout` at
      `d696cd3` (run 50301220033: 166 core, 71 UI)
- [x] Stage 2 — Persian and English localization infrastructure, all visible
      strings localized, tested on its own. Checkpoint
      `checkpoint/v1.0.3-stage-2-localization-core` at `9a5f5f3` (run 50306038209:
      175 core, 72 UI)
- [x] Stage 3A — interface language selection and persistence: English /
      فارسی on the General page, saved in `settings.ui.json`
      (`"language": "en"/"fa"`), restored at start-up, applied to the
      settings window, the tray and the clock's menu, independent of the
      clock and calendar settings. Checkpoint
      `checkpoint/v1.0.3-stage-3a-language-selection` at `0685e7f` (run
      50327066038: 176 core, 89 UI)
- [x] Stage 3B — Persian RTL and English LTR layout (sidebar on the right in
      Persian, rows with control left / label right, mirrored footer and
      slider, Persian typography, combo drop-down widths). Checkpoint
      `checkpoint/v1.0.3-stage-3b-persian-rtl` at `1d556fd` (run 50351481891:
      176 core, 129 UI). Stage 3 is complete
- [ ] Stage 4 — Checkbox, radio, toggle and button visual states
- [ ] Stage 5 — Minimize, maximize, restore and close; title-bar double-click
- [ ] Stage 6 — Settings UI/UX refinement and the live preview
- [ ] Stage 7 — Application icon (16–256 px .ico, embedded; EXE, settings,
      tray)
- [ ] Stage 8 — Full regression and v1.0.3 release preparation (bump version,
      merge to `main`, publish release; v1.0.2 untouched)

## Shipped: v1.0.2 follow-ups

Version 1.0.2 is implemented and published. Everything here is follow-up work or
verification that can only happen on a Windows 11 desktop.

## Before calling 1.0.2 "verified on hardware"

- [ ] Run the manual checklist in `TEST_REPORT.md` §6 on Windows 11. **Items 31–37
      are the v1.0.2 behaviour**: the settings window at 100/125/150/200%, the
      monitor drag with no jump-back, unplug/replug, the fixed background, the
      shadows and alignment, and PotPlayer's stay-on-top modes.
- [ ] Fix anything it finds.
- [ ] Measure and record: idle RAM, idle CPU (seconds on / seconds off), cold
      start-up time — into `TEST_REPORT.md` §4 (labelled unmeasured on purpose).
- [ ] Confirm the second launch finds a *hidden* clock and re-shows it (item 3).
- [ ] Confirm the display-disconnect path with two real monitors (items 5–7).

## Worth doing next

- [ ] **Custom preset management UI** — save the current look as a named preset,
      rename, delete, restore the built-ins. The model (`AppearancePreset`,
      `Presets`, `ActivePreset`) and the built-in presets already exist and are
      persisted, and since 1.0.2 a preset also carries the shadows, alignment
      and per-date fonts; only the UI and the buttons are missing.
- [ ] **Second timezone clocks** — one extra line showing another zone with its
      own label and offset. `ClockTextFormatter` would take a `TimeZoneInfo`.
- [ ] **Monitor name in the tray tooltip** — small, useful when the clock is on a
      display you are not looking at.

## Later / optional

- [ ] Exact font weights (300/800) via a DirectWrite text renderer
- [ ] Light/dark preset switching tied to the wallpaper luminance, not the theme
- [ ] Per-monitor appearance (different preset per display)
- [ ] `--reset` command-line switch to regenerate the configuration
- [ ] Self-test switch (`--selftest`) that renders one frame to a PNG and exits,
      useful for verifying rendering on a build machine with no interactive desktop

## Explicitly not planned

- Any network access, telemetry or update checker
- An installer (MSI/MSIX) — the single EXE is the distribution
- Overlaying exclusive-fullscreen applications
- A second UI framework in the process

## Housekeeping

- [ ] Remaining analyser warnings are cosmetic: `ILog.Error` name (`CA1716`),
      `SettingsStore.Import` and `AppEnvironment.OpenInExplorer` could be static
      (`CA1822`), `Program.HandOverToRunningInstance` takes `ILog` where it could
      take `FileLog` (`CA1859`), and a constant array argument in
      `SettingsWindowTests` (`CA1861`). None affects behaviour.
- [ ] The `Actions` warnings about Node.js 20 are from the workflow's action
      versions and are resolved by the runner, not by this repo.

## Done since 1.0.0

- [x] Fixed the start-up crash (`CreateParams.ClassName`)
- [x] Separated single-instance exclusion (mutex) from hand-over (registered message)
- [x] Fixed `WM_HOTKEY` never reaching the application
- [x] Added the missing version properties so `Set-Version.ps1` does something
- [x] Stopped the workflow overwriting the v1.0.0 release from `main`
- [x] Added the Windows UI test project that creates a real window
- [x] Fixed the blank settings window (explicit layout; `CardPanel.Fit()` NRE)
- [x] Fixed the monitor jump-back (drag updates the display; nearest display)
- [x] Fixed always-on-top over video (`AttachThreadInput` for the foreground lock;
      Z-order-driven re-assert)
- [x] Fixed background size by default, schema 2 migration
- [x] New settings controls: clock alignment, text and card shadow, independent
      date fonts and weights
- [x] Added core tests for migration, samples and validation; Windows UI tests
      for the settings layout, monitor resolution, fixed card and topmost band
