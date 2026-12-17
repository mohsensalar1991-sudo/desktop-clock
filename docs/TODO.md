# TODO

Version 1 is feature-complete. Everything here is follow-up work, ordered by
what actually matters.

## Before calling 1.0 shipped

- [ ] Run the manual checklist in `TEST_REPORT.md` §6 on Windows 11 (30 items)
- [ ] Fix anything it finds
- [ ] Measure and record: idle RAM, idle CPU (seconds on / seconds off), cold
      startup time, published EXE size — into `TEST_REPORT.md` §4. The numbers
      there are currently labelled unmeasured on purpose.
- [ ] Confirm the Settings window's DPI behaviour at 150% (item 8)
- [ ] Confirm the display-disconnect path with two real monitors (item 6)
- [ ] Tag `v1.0.0` and attach the EXE to a GitHub release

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

- [ ] Two xUnit analyser warnings remain (both cosmetic): `ILog.Error` name
      (`CA1716`) and `SettingsStore.Import` could be static (`CA1822`). Neither
      affects behaviour; renaming `Error` would churn every call site.
- [ ] The `Actions` warnings about Node.js 20 are from the workflow's action
      versions and are resolved by the runner, not by this repo.
