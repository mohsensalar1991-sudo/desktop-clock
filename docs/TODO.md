# TODO

Version 1.0.1 is implemented and published. Everything here is follow-up work or
verification that can only happen on a Windows 11 desktop.

## Before calling 1.0.1 "verified on hardware"

- [ ] Run the manual checklist in `TEST_REPORT.md` §6 on Windows 11.
      Item 1 (start-up) is the one v1.0.0 failed; items 2-3 are the hand-over.
- [ ] Fix anything it finds
- [ ] Measure and record: idle RAM, idle CPU (seconds on / seconds off), cold
      start-up time — into `TEST_REPORT.md` §4 (labelled unmeasured on purpose)
- [ ] Confirm the Settings window's DPI behaviour at 150%
- [ ] Confirm the display-disconnect path with two real monitors
- [ ] Confirm the second launch finds a *hidden* clock and re-shows it (item 3)

## Worth doing next

- [ ] **Custom preset management UI** — save the current look as a named preset,
      rename, delete, restore the built-ins. The model (`AppearancePreset`,
      `Presets`, `ActivePreset`) and the built-in presets already exist and are
      persisted; only the UI and the three buttons are missing.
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
      take `FileLog` (`CA1859`). None affects behaviour; renaming `Error` would
      churn every call site.
- [ ] The `Actions` warnings about Node.js 20 are from the workflow's action
      versions and are resolved by the runner, not by this repo.

## Done since 1.0.0

- [x] Fixed the start-up crash (`CreateParams.ClassName`)
- [x] Separated single-instance exclusion (mutex) from hand-over (registered message)
- [x] Fixed `WM_HOTKEY` never reaching the application
- [x] Added the missing version properties so `Set-Version.ps1` does something
- [x] Stopped the workflow overwriting the v1.0.0 release from `main`
- [x] Added the Windows UI test project that creates a real window
