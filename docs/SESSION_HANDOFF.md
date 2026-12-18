# Session handoff

Read this first when resuming work.

## Where things stand

**v1.0.3 is in development on the branch `feature/ui-ux-v1.0.3`.** Work only on
that branch; `main` and the v1.0.2 release are not modified. Resume from the
last checkpoint in `docs/GIT_CHECKPOINTS.md` (tagged annotations at the exact
stage commits). The checkpoint tags are created by the Windows job from
`.github/checkpoint-tags`, and only after the core tests, the Windows UI tests,
the publish and the executable check pass; an existing tag is never moved. The
branch is listed in the workflow's `push.branches`, so each stage push is built
and tested; branch pushes never publish a release.

The v1.0.2 release commit is `43461db` (the `v1.0.2` tag), kept by
`backup/v1.0.2-stable`; the branch starts from `3a7fbfb` (`main`: v1.0.2 plus
three docs/manifest-only commits).

**Progress on the branch.** Stages 0–3B are done and tagged (Stage 3 is
complete):

- Stage 0 — baseline and the checkpoint system, `453af19`,
  `checkpoint/v1.0.3-stage-0-baseline`.
- Stage 1 — the settings window opens with every navigation button laid out and
  inside the work area; the chosen size is saved in `settings.ui.json` and
  restored, `d696cd3`, `checkpoint/v1.0.3-stage-1-settings-layout` (run
  50301220033: 166 core, 71 Windows UI tests).
- Stage 2 — every visible text comes from one bilingual table,
  `Core/Localization/Strings.cs` (English and Persian), in the current
  language; `EnumDisplay.Describe(value, language)`; the tray and the clock's
  menu take a `Language` (default English); 9 `StringsTests` in Core and a UI
  test on the real window. `9a5f5f3`, `checkpoint/v1.0.3-stage-2-localization-core`
  (run 50306038209: 175 core, 72 Windows UI tests).
- Stage 3A — the interface language is chosen on the General page (Interface
  card, English / فارسی in their own scripts), saved immediately in
  `settings.ui.json` (`"language": "en"/"fa"`, never `settings.json`),
  restored at start-up and applied to the window, the tray and the clock's
  menu; switching rebuilds from the same edit clone (unsaved edits, page and
  window size survive), raises no preview, and Cancel does not undo it.
  `0685e7f`, `checkpoint/v1.0.3-stage-3a-language-selection` (run
  50327066038: 176 core, 89 Windows UI tests).
- Stage 3B — the Persian right-to-left layout: navigation column on the
  right, rows with the control left and the label right, labels and check
  boxes right-aligned (inherited `RightToLeft`), the check-box hint inset
  from the right, the footer OK/Apply/Cancel from the left with the status
  text on the right, the slider readout left of the track, the colour swatch
  on the right, the nav glyph left with the accent bar right, the hotkey box
  left-to-right, combo drop-downs measured from their widest caption; English
  keeps the previous layout and `RightToLeftLayout` stays false.
  `1d556fd`, `checkpoint/v1.0.3-stage-3b-persian-rtl` (run 50351481891: 176
  core, 129 Windows UI tests).

**Next: stage 4 — control visual states (awaiting approval).** Checkbox
(checked/unchecked/hover/focus/disabled), radio button (selected/unselected/
hover/focus/disabled), toggle switch (on/off/hover/disabled) and button
(normal/hover/pressed/focus/disabled) — clear, high-contrast states in both
languages and both directions. It must not touch the clock widget, rendering,
monitors, hotkeys, schema, presets or the Stage 3 placement. Then freeze with
`checkpoint/v1.0.3-stage-4-control-states`.

**Shipped: v1.0.2** (v1.0.1 opened blank settings; v1.0.0 crashed on start-up
— both kept for the record).

- Core: **166 unit tests** on the Linux runner, all passing.
- Windows UI: **51 tests** on the `windows-latest` runner, all passing — they
  create real windows, show the settings window and every page, measure the fixed
  card with real GDI+, and check the topmost band.
- Release: **v1.0.2** with `DesktopClock.exe` attached (55,670,810 bytes in
  run 50273549017, file version 1.0.2.0; a few bytes vary per build):
  https://github.com/mohsensalar1991-sudo/desktop-clock/releases/tag/v1.0.2
- Direct EXE:
  https://github.com/mohsensalar1991-sudo/desktop-clock/releases/download/v1.0.2/DesktopClock.exe
- Last verified run: 50273549017, commit `0b84503` (code in `6b917de`, verified
  in run 50272523595; both jobs green).

## What to do next

1. **Copy the EXE to a Windows 11 machine and run the manual checklist**
   (`docs/TEST_REPORT.md` §6). Items 31–37 cover the v1.0.2 behaviour: settings
   window at several DPI scales, dragging between two displays, unplug/replug,
   the fixed background, the shadows and alignment, and PotPlayer's stay-on-top
   modes. Item 1 is still the start-up itself.
2. Record the measured idle RAM/CPU and start-up time in `TEST_REPORT.md` §4
   (currently labelled unmeasured on purpose).
3. For a new version: `tools/Set-Version.ps1 -Version x.y.z`, and change
   `RELEASE_TAG` / `RELEASE_TITLE` in `.github/workflows/build.yml`. The
   workflow publishes from `main` to that tag. Do not point `RELEASE_TAG` back at
   an older release.

## Things that will bite you if you do not know them

- **`CreateParams.ClassName` must stay unset.** It names an already-registered
  class to derive from, not a label for your window; any invented string throws
  `Win32Exception: Window class name is not valid` inside `CreateHandle`. That is
  what shipped in v1.0.0. `CreateParams` may still set `ExStyle` bits (it now
  reports `WS_EX_TOPMOST` while the clock should be on top so a WinForms style
  refresh cannot drop it).
- **No test in `DesktopClock.Tests` can catch a windowing bug.** It targets
  `net10.0` with no Windows desktop. Anything touching an HWND belongs in
  `tests/DesktopClock.App.UiTests`, which runs only on the Windows runner.
- **`SetWindowPos(HWND_TOPMOST)` is subject to the foreground lock.** From a
  process that is not the foreground one it returns true and does nothing
  (measured on the runner). `WindowManager.SetTopmost`/`RaiseTopmost` attach to
  the foreground window's thread with `AttachThreadInput` for the call and
  detach at once — that sets the topmost bit without taking focus. Do not drop
  that wrapper, and do not "simplify" it to a plain `SetWindowPos`.
- **The topmost guard must stay driven by the Z-order**, not a fixed timer:
  `IsCoveredByTopmostWindow` walks from `GetTopWindow(0)` to the clock's handle
  and only then is `RaiseTopmost` called. The `WS_EX_TOPMOST` bit of the other
  window is deliberately not consulted.
- **The settings window layout must stay explicit.** Do not reintroduce
  `AutoSize` + `Dock = Top` nesting or a top-down `FlowLayoutPanel` inside an
  `AutoScroll` container — that is what made v1.0.1 blank. Rows are `Row()` in
  `SettingsWindow`, cards are `CardPanel` (its `Body` must be assigned before
  `Padding` is set, because setting `Padding` runs `OnLayout` → `Fit()`), and the
  page calls `Fit()` on every card after its rows are added. All sizes are in
  96-DPI units scaled by `DeviceDpi / 96`.
- **`StackPanel` must not consult `Control.Visible`.** WinForms' `Visible`
  walks the parent chain and is false for every child while the form has not
  been shown yet; a layout that checked it skipped every child in the
  constructor, which left v1.0.2's navigation buttons stacked at (0, 0) until
  the user resized the window. A child is collapsed for layout by `Height <= 0`
  only.
- **The settings window's size lives in `settings.ui.json`** (`UiStateStore`),
  not in the clock's `settings.json`: the clock's configuration schema stays
  untouched. Sizes are stored in 96-DPI units and fitted to the work area on
  every open (`SettingsWindowMetrics`); do not replace that with a fixed
  oversized window.
- **A visible string lives only in `Core/Localization/Strings.cs`.** Both
  tables must define the same keys with the same `{0}` arguments —
  `StringsTests` checks it on every build. A key missing from one language
  falls back to English and then to the key itself, so `T("…")` can never
  blank a control, but the test catches it first.
- **A page has an identity and a caption.** `Pages[].Title` and
  `SettingsWindow.PageTitles` are identities (`"Displays"`, `"About"`) used by
  `ShowPage("…")` and the tests; the caption the user sees comes from
  `page.<x>.title` and is stored in `NavButton.PageTitle` vs `Text`. Never
  find a page or a navigation button by its caption.
- **`AppEnvironment.WidgetWindowTitle` is not translated.** `InstanceChannel`
  finds the running clock's window by that caption for the single-instance
  hand-over, and the borderless clock never shows it.
- **The interface language lives in `settings.ui.json`** (`UiState.UiLanguage`,
  `"language": "en"/"fa"`), never in the clock's `settings.json`. Switching
  it goes through `SettingsWindow.ApplyLanguage`: it saves, rebuilds from the
  same `_edit` clone, and must set the window's own `Text` again (the rebuild
  does not touch the caption bar). The choice is immediate: Cancel does not
  undo it and no `PreviewChanged` is raised. `ShowPage` takes the page's
  identity (`"Date & Time"`, not `"DateTime"`), and `UiStateStore.Load` checks
  a JSON value kind before `TryGetInt32` (which throws on a String).
- **Menu relabelling is in place.** `TrayIcon.SetLanguage` and
  `WidgetForm.SetLanguage` relabel the existing items and set the menu's
  `RightToLeft`; never recreate the items or re-wire their handlers.
- **`RightToLeftLayout` stays false; the placement is explicit.** The Persian
  layout is stated in `SettingsLayoutMetrics` (row columns, check-box hint
  inset, footer buttons and status, slider track/readout, combo drop-down
  width); the form's `RightToLeft` follows the language only so stock controls
  (labels, check boxes, combos, text boxes) mirror their own text and
  alignment. The shell's `TableLayoutPanel` is kept `RightToLeft = No` so its
  columns are not mirrored a second time; the navigation and page hosts and
  the footer set `RightToLeft` explicitly. `NavButton`, `ColorSwatchButton`
  and `HotkeyBox` set `RightToLeft = No` so their explicitly placed captions
  and glyphs are not mirrored again. Do not turn on `RightToLeftLayout`.
- **Every manual position goes through `SettingsLayoutMetrics`.** New rows,
  buttons and sliders take their sides from it (and get pure tests at
  96–192 DPI); an absolute `SetBounds(0, …)` is left-aligned in Persian.
- **The topmost UI test retries briefly.** `TopmostIsSetAndClearedFromTheWindowStyles`
  initialises the clock again for up to 2 s before failing: the runner's
  foreground change can swallow one `SetWindowPos` (run 50325380522), and the
  clock's guard only re-asserts when something covers it.
- **`WM_HOTKEY` does not arrive at the form's `WndProc`.** `RegisterHotKey` posts
  to the thread queue; `HotkeyMessageFilter` is what routes it. Do not move that
  handling back into `WndProc`.
- **The app project cannot build on Linux.** Do not move `DesktopClock.App` into
  the Ubuntu job; use the Windows job.
- **`JalaliCalendar.FromJulianDayNumber`'s else-branch is load-bearing.** The
  leap flag must be read from the *decremented* year. Two attempts to "fix" the
  boundary made it worse; the third, correct fix is described in the log. Before
  touching it, run the Esfand theory test in `CoreHelperTests`.
- **The widget paints through `UpdateLayeredWindow`, not `OnPaint`.** If you add
  a visual, add it to `ClockRenderer.Paint` and make sure the new value is in
  `WidgetFrame.Signature`, or it will not repaint when it changes.
- **The fixed card is measured from `ClockSamples`.** If you add a text or format
  the card can show, add its extreme to `ClockSamples` (and a test), or the
  fixed background can be too small for it.
- **Settings edits go through a clone.** `SettingsWindow` owns `_edit`; the live
  object `_live` is only touched by Apply. Do not let a control write to `_live`
  directly or Cancel will stop working.
- **Configuration schema is 2.** Bump it and `SettingsStore.Migrate` together, and
  add a migration test. v1 files carry `fixedSize: false` that was never used, so
  they are upgraded to `true`.
- **Do not add dependencies.** The whole point of this project is a small native
  EXE. There are no NuGet references outside the test projects.

## File map, by what you would change

| To change… | Go to |
|---|---|
| Time or date text | `Core/Formatting/ClockTextFormatter.cs` (+ its tests) |
| The fixed-size candidates | `Core/Formatting/ClockSamples.cs` (+ its tests) |
| A date format option | `Core/Formatting/EnumDisplay.cs` and the formatter |
| The look of the widget | `App/Rendering/ClockRenderer.cs` |
| Transparency, rounded card, shadows | `App/Rendering/LayeredWindow.cs`, `ClockRenderer.Build` |
| Drawing it on GDI+ | `App/Rendering/ClockRenderer.Paint` |
| Window styles, topmost, click-through | `App/Native/WindowManager.cs` |
| Window creation, extended styles | `App/Widget/WidgetForm.CreateParams` |
| Monitor identity or placement | `App/Native/MonitorService.cs`, `Widget/WidgetForm.cs` |
| Single instance, hand-over | `Core/Settings/InstanceIdentity.cs`, `App/Services/SingleInstanceGuard.cs`, `InstanceChannel.cs` |
| A settings page or its layout | `App/SettingsUi/SettingsWindow.cs`, `SettingsUi/Theme.cs` |
| The settings window's size arithmetic | `App/SettingsUi/SettingsWindowMetrics.cs` |
| Row, footer, slider and hint placement (RTL/LTR) | `App/SettingsUi/SettingsLayoutMetrics.cs` |
| The settings window's own state (size, language) | `App/SettingsUi/UiStateStore.cs` (`settings.ui.json`) |
| The interface language at start-up and after a switch | `SettingsWindow.ApplyLanguage`, `TrayIcon.SetLanguage`, `WidgetForm.SetLanguage`, `ClockApplicationContext` |
| Interface text (English/Persian) | `Core/Localization/Strings.cs`, `Language.cs` |
| Settings model / defaults | `Core/Settings/AppSettings.cs`, `DefaultSettings.cs` |
| Validation rules | `Core/Settings/SettingsValidator.cs` |
| Tray behaviour | `App/Services/TrayIcon.cs` |
| Hotkeys | `App/Native/HotkeyManager.cs`, `HotkeyMessageFilter.cs`, `Core/Input/HotkeyText.cs` |
| Auto-hide and the foreground hook | `App/Services/ForegroundWatcher.cs`, `ClockApplicationContext.cs` |
| Startup registration | `App/Services/AppEnvironment.cs` |
| Build or publish | `tools/*.ps1`, `.github/workflows/build.yml` |

## Build and verify

```powershell
dotnet build DesktopClock.sln -c Release                          # needs Windows for the app
dotnet test tests/DesktopClock.Tests -c Release                   # runs anywhere
dotnet test tests/DesktopClock.App.UiTests -c Release             # needs a Windows desktop
powershell -File tools/Publish.ps1                                # needs Windows
```

CI does all four; pushing to `main` is the fastest way to get a real compile and
a real test run.
