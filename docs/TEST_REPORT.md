# Test report

Every claim in this file is tagged with how it was established:

| Tag | Meaning |
|---|---|
| **✅ executed** | Actually run in CI or in a browser, with the result recorded. |
| **🔍 verified** | Checked against an independent implementation at the time of writing. |
| **📖 read** | Read from Microsoft/platform documentation; not executed here. |
| **⚠️ untested** | Cannot be tested in this environment. Manual step required. |

The agent's development environment has **no Windows desktop**: no Windows
machine, no display, no message loop. The CI pipeline's `windows-latest` runner
does have one, and since v1.0.1 the UI tests create real windows there — those
results are ✅ executed and named by run. Anything that needs two monitors, a
video player or the user's own machine remains ⚠️, and the checklist at the end
says exactly what to do.

---

## 1. Automated tests

| | |
|---|---|
| Framework | xUnit 2.9.2 |
| Projects | `tests/DesktopClock.Tests` (`net10.0`, any OS) and `tests/DesktopClock.App.UiTests` (`net10.0-windows10.0.19041.0`, Windows only) |
| Tests | **176 core + 129 UI** on `feature/ui-ux-v1.0.3` (shipped v1.0.2: 166 + 51) |
| Runners | GitHub Actions: core on `ubuntu-latest`, UI on `windows-latest`, .NET 10 SDK |
| Result (v1.0.2) | ✅ run 50273549017, commit `0b84503` (code in `6b917de`): **166/166 core**, **51/51 UI** |
| Result (v1.0.3, stage 1) | ✅ run 50301220033, commit `d696cd3`: **166/166 core**, **71/71 UI** |
| Result (v1.0.3, stage 2) | ✅ run 50306038209, commit `9a5f5f3`: **175/175 core**, **72/72 UI** |
| Result (v1.0.3, stage 3A) | ✅ run 50327066038, commit `0685e7f`: **176/176 core**, **89/89 UI** |
| Result (v1.0.3, stage 3B) | ✅ run 50351481891, commit `1d556fd`: **176/176 core**, **129/129 UI** |

The core count includes every theory row (each `InlineData` is a test case).

### 1. v1.0.3 on `feature/ui-ux-v1.0.3` (in development)

| | |
|---|---|
| Tests | **176 core + 129 UI** (10 new core tests and 78 new Windows UI tests since v1.0.2) |
| Last verified run (stage 3B) | ✅ run 50351481891, commit `1d556fd`: 176/176 core, 129/129 UI |

New in stage 3B (✅ executed; both on the Windows runner):

| Test | What it locks down |
|---|---|
| `SettingsLayoutTests.RowsKeepTheLabelLeftAndTheControlRightInEnglish` (4 DPIs) | The English row: label at the left, control at the right, inside the row, no overlap |
| `SettingsLayoutTests.RowsPutTheControlLeftAndTheLabelRightInPersian` (4 DPIs) | The Persian row: control at the left, label at the right, inside the row, no overlap |
| `SettingsLayoutTests.BothDirectionsGiveARowTheSameTwoColumns` (4 DPIs) | Both directions use the same column widths |
| `SettingsLayoutTests.TheCheckHintIsInsetFromTheLeftInEnglishAndFromTheRightInPersian` (4 DPIs) | The hint label inset from the left in English, from the right in Persian |
| `SettingsLayoutTests.TheFooterButtonsRunFromTheRightInEnglish` (4 DPIs) | English footer: OK rightmost, status on the left, no overlap |
| `SettingsLayoutTests.TheFooterButtonsRunFromTheLeftInPersian` (4 DPIs) | Persian footer: OK leftmost, status on the right, no overlap |
| `SettingsLayoutTests.BothDirectionsGiveTheStatusTextTheSameWidth` (4 DPIs) | The status text keeps its width in both directions |
| `SettingsLayoutTests.TheSliderReadoutAndTrackSwapSidesInPersian` (4 DPIs) | Track left / readout right in English; readout left / track right in Persian, inside 300 px |
| `SettingsLayoutTests.ADropDownIsAtLeastAsWideAsItsWidestItem` | The drop-down helper never narrows below the box and grows for a wider caption |
| `SettingsWindowTests.EnglishOpensLeftToRight` | English: `RightToLeft = No`, `RightToLeftLayout = false`, navigation left of the page, left nav padding |
| `SettingsWindowTests.PersianOpensRightToLeft` | Persian: `RightToLeft = Yes`, navigation right of the page and meeting the right edge, right-aligned heading/check box/combo, nav caption right-aligned with right padding |
| `SettingsWindowTests.SwitchingTheLanguageMovesTheSidebar` | Persian → English → Persian moves the column at once and keeps the window size |
| `SettingsWindowTests.TheFooterMirrorsItsButtons` | OK, Apply, Cancel from the left in Persian and from the right in English, after switching |
| `SettingsWindowTests.EveryNavigationButtonStaysVisibleInPersian` | The stage 1 layout assertions at open, at the minimum size and in the scrollable column hold in Persian |
| `SettingsWindowTests.TheComboBoxDropDownsAreWideEnough` | Every combo drop-down is at least its box width and as wide as its widest caption in Persian |
| `SettingsWindowTests.ThePersianTextsMeasureInTheUiFont` | Every Persian string measures to a non-zero size in the UI font |

New in stage 3A (✅ executed; the core test on the Linux runner, the others on
the Windows runner):

| Test | What it locks down |
|---|---|
| `StringsTests.PersianTextsKeepTheTechnicalNamesIntact` | Every technical name, file name and shortcut (Desktop Clock, portable.txt, Ctrl/Alt/Shift/Win, PotPlayerMini64, Task Manager, ARGB, JSON, AM / PM, ISO 8601, …) stays as written in the Persian text too |
| `UiStateStoreTests.MissingFileLoadsDefaults` | No `settings.ui.json` → no language, no size |
| `UiStateStoreTests.LanguageRoundTripsThroughTheFile` | `"language": "fa"` / `"en"` is written and read back |
| `UiStateStoreTests.AStageOneFileLoadsInEnglishAndKeepsItsSize` | A Stage-1 file (size only) opens in English and keeps its size |
| `UiStateStoreTests.AnUnknownLanguageIsIgnoredAndTheSizeKept` | `"language": "xx"` is ignored; the size still loads |
| `UiStateStoreTests.LanguageAndSizeDoNotInterfere` | A wrong-typed or out-of-range size keeps a valid language; a wrong-typed language keeps a valid size |
| `UiStateStoreTests.EnumNamesAreAccepted` | `"Persian"` / `"english"` read like `"fa"` / `"en"` |
| `UiStateStoreTests.ABrokenFileLoadsDefaults` | A broken file is the same as no file |
| `UiStateStoreTests.SavingKeepsTheSizeWithTheLanguage` | Both values round-trip together and no `.tmp` is left |
| `SettingsWindowTests.TheWindowOpensInEnglishByDefault` | English title, captions and combo by default |
| `SettingsWindowTests.ChoosingPersianSwitchesAndSavesTheWindow` | Persian title, captions and heading after selecting فارسی; `"language": "fa"` saved; no preview; `settings.json` not written |
| `SettingsWindowTests.RestartingOpensInTheChosenLanguage` | A new window on the same folder opens in Persian with the combo on فارسی |
| `SettingsWindowTests.SwitchingBackToEnglishRestoresEveryCaption` | Persian → English restores every caption and writes `"en"` |
| `SettingsWindowTests.ChangingTheLanguageKeepsUnsavedEdits` | An unsaved change survives a language switch; the switch raises no preview |
| `SettingsWindowTests.TheInterfaceLanguageDoesNotTouchTheClockOrCalendar` | Clock and calendar fields applied after a switch equal the defaults; no `settings.json` written |
| `SettingsWindowTests.AnInvalidLanguageFallsBackToEnglish` | `"language": "xx"` opens in English with no error and a usable window |
| `SettingsWindowTests.EveryVisibleTextComesFromTheStringsTable` (extended) | Every visible text is from the table of the current language in English and after switching to Persian |
| `TrayIconTests.TheTrayMenuFollowsTheLanguage` | The tray menu is Persian and right-to-left, and `SetLanguage` relabels the same items in place |
| `WidgetWindowTests.TheClockMenuFollowsTheLanguage` | The clock's right-click menu follows the language the same way |

Also in stage 3A: `TopmostTests.TopmostIsSetAndClearedFromTheWindowStyles`
now initialises the clock again for up to 2 s before failing the topmost
assertion (the runner's foreground change can swallow one `SetWindowPos`; run
50325380522 saw it). No product code changed.

The Persian texts and the right-to-left layout are now shown in a real window
on the runner (stage 3B); Persian shaping/joining and how the pages look still
need the user's Windows 11 check (items 44–49).

New in stage 2 (✅ executed; the 9 core tests on the Linux runner, the UI test
on the Windows runner):

| Test | What it locks down |
|---|---|
| `StringsTests.BothLanguagesDefineTheSameKeys` | The English and Persian tables define exactly the same keys |
| `StringsTests.NoTextIsEmpty` | No text is empty or equal to its own key, in either language |
| `StringsTests.EveryPersianTextIsWrittenInPersian` | Every Persian text differs from the English and contains a Persian letter, except the listed shared names (product name, examples, filters) |
| `StringsTests.BothLanguagesUseTheSameArguments` | Both languages declare the same `{0}` arguments for every key |
| `StringsTests.FormatFillsInEveryArgument` | `Format` fills every argument of every key in both languages |
| `StringsTests.FormatFillsInThePositionAndTheDate` | The position, saved-time, version and detected-display texts format as expected |
| `StringsTests.AMissingKeyFallsBackToTheKeyItself` | A missing key returns itself instead of an empty string |
| `StringsTests.EveryEnumCaptionComesFromTheTable` | Every `EnumDisplay.Describe(value, language)` caption is one of the table's texts |
| `StringsTests.EnumCaptionsDifferBetweenTheLanguagesExceptTheSharedNames` | The enum captions differ between the languages except the shared names (AM / PM, ق.ظ / ب.ظ) |
| `SettingsWindowTests.EveryVisibleTextComesFromTheStringsTable` | The real window: the title, every navigation caption, every page heading, every check box and every action button come from the table and none shows a raw key. (Extended in stage 3A to run in Persian too.) |

New in stage 1 (Windows runner, ✅ executed):

| Test | What it locks down |
|---|---|
| `SettingsWindowMetricsTests.*` (15 cases: 8 facts, a 7-row theory) | The design size on a large display; a saved size kept or clamped to a smaller work area; the opened window fits the work area at 7 DPI × work-area combinations (100–200%) and the navigation buttons fit the column; a short column shrinks the buttons; a column too short for the minimum scrolls; a tall column uses the full height; the required height 408 at 96 DPI and 612 at 144; a tiny work area never throws |
| `SettingsWindowTests.EveryNavigationButtonIsVisibleAndSeparateWhenTheWindowOpens` | The stage 1 regression: every navigation button visible, non-overlapping and inside the window at open |
| `SettingsWindowTests.TheWindowFitsInsideTheWorkAreaWhenItOpens` | The window's bounds are inside the display's work area |
| `SettingsWindowTests.EveryNavigationButtonStaysVisibleAtTheMinimumSize` | At `MinimumSize` and below it, every button is inside the column's scrollable extent |
| `SettingsWindowTests.ReopeningTheWindowKeepsEveryNavigationButtonLaidOut` | Hiding and showing again keeps the layout |
| `SettingsWindowTests.TheSizeTheUserChoosesIsSavedAndRestored` | `WM_EXITSIZEMOVE` writes `settings.ui.json`; a new window restores the size within 2 px |

Not verified on the user's own machine: a real resize with the mouse at
100/125/150/200% scaling and a move between monitors of different DPI — the
pure metrics cover the arithmetic and the runner has one DPI.

### 1a. The UI tests exist because of the v1.0.0 crash

v1.0.0 passed 138 unit tests, compiled with 0 errors and published cleanly — while
crashing on every single start-up. The core suite has no Windows desktop and cannot
create an HWND, and the Windows job built the EXE without ever running it. Nothing
in the pipeline could have noticed.

`tests/DesktopClock.App.UiTests` closes that gap. It creates the real widget window
on the Windows runner and asserts:

| Test | What it locks down |
|---|---|
| `CreatingTheWidgetWindowDoesNotThrow` | The exact v1.0.0 failure: touching `Handle` must not throw |
| `EnsureHandleCreatesANativeWindow` | The application's own start-up path produces an HWND |
| `TheWindowUsesTheFrameworkWindowClass` | `GetClassName` returns the WinForms class, never a hand-written string |
| `TheWidgetKeepsItsToolWindowLayeredAndNoActivateStyles` | `WS_EX_TOOLWINDOW`, `WS_EX_LAYERED`, `WS_EX_NOACTIVATE` set; `WS_EX_APPWINDOW` clear |
| `TheWidgetIsNotShownInTheTaskbar` | No taskbar button, no icon, no border |
| `ClickThroughTogglesTheTransparentStyle` | Click-through still works and does not cost the other styles |
| `FullInitialisationShowsTheClockWithoutThrowing` | The window styles, topmost band and first frame succeed together |
| `TheFirstInstanceOwnsTheMutex` / `ASecondInstanceWithTheSameKeyIsRejected` / `ADifferentKeyGetsItsOwnInstance` / `TheMutexIsReleasedOnExit` | Single instance, per installation |
| `TheHandOverMessageRegistersToARealMessageId` | The registered message is stable and in the application range |
| `TheRunningWidgetReceivesTheHandOverMessage` | End to end: a posted message reaches the widget and raises `ShowRequested` |
| `AnEmptyKeyIsRejectedRatherThanSilentlySharing` | A missing key cannot silently merge two installations |
| `SettingsWindowTests.*` (5) | The settings window builds, shows and lays out every page: visible controls of non-zero size inside the page, the first card in the visible part, navigation by click, resize, reopening on another page; the test fails with the logged text if the window logs an error |
| `MonitorServiceTests.*` (12) | Nearest display for a point in no display, negative coordinates, device name first then saved position, the remembered display kept while unplugged, clamping into the work area, an empty list rejected |
| `ClockRendererTests.*` (10) | Fixed background size across time, days, numeral systems, 12/24-hour time and DPI; card shadow frame; shadow opacity; clock alignment; widest-digit coverage — against real GDI+ text measurement |
| `TopmostTests.*` (4) | Topmost bit set and cleared from the styles; a window in front of the clock detected in the Z-order; re-asserting the topmost band above a player; an ordinary window behind the clock not counted |

These need an interactive window station, so they cannot run in a headless service
session; on a runner without one they fail rather than pass silently. The four
topmost style assertions run behind a control experiment (a plain
`Form { TopMost = true }`): a session whose runner does not report or honour the
topmost band skips them rather than claiming a false pass. The CI runner did
report and honour it, and all of them ran and passed.

### Defects the tests and CI found (all fixed)

1. **`FromJulianDayNumber` used the year before the leap flag** when a date fell
   before Nowruz: a leap year followed by a common year lost or gained a day on
   the last days of Esfand. Found by walking Esfand in a test; fixed by reading
   the flag of the year the date belongs to.
2. **`FromJulianDayNumber` called the range-checked `JalCal` with the year
   after the last supported year** (1634, for a date in March 2255): the last
   days of Esfand 1633 threw instead of converting. Fixed by moving the
   computation into `Compute()`, without the range check.
3. **`IsUsableCombination` was dead code** — its last line returned
   `hasPrimaryModifier || virtualKey != 0`, always true once the earlier check
   passed. A user could have recorded "Shift" alone. Fixed with an explicit
   reserved-key set.
4. **Shift+digit was rejected** — the digit range was `0x31–0x39`, missing `0`.
5. **Two `int`/`uint` assertion mismatches** that would not have compiled
   (found while writing them, before CI).
6. **`GregorianDateFormat.DayMonthYear` did not exist** (the member is
   `MonthDayYear`) — caught by the first CI compile.
7. **`TargetFramework` needed the platform moniker** `net10.0-windows10.0.19041.0`
   for `SupportedOSPlatformVersion` to be legal — first CI compile.
8. **A WinForms project cannot build on a Linux runner** — CI split into a
   Linux test job and a Windows build/publish job.
9. **App compile errors** (each caught by a CI build): a conditional directly
   inside an interpolated string (CS8361), WinForms `ComboBox` has no
   `SelectionChanged` event, `Timer` ambiguity with `System.Threading.Timer`,
   a public method with an internal delegate parameter, an unimported
   `ExternalException`, and WFO1000 on three custom-control properties.
10. **Several test reference values were wrong, not the code**: the Esfand
    expected days in four years, the Persian date line (the default format
    starts with the weekday), two hotkey modifier masks, and the claim that
    Nowruz is never on 22 March (it is, in 1301–1338; ICU confirms 22 March
    1922 is 1 Farvardin 1301).
11. **The v1.0.0 start-up crash** — `Win32Exception: Window class name is not
    valid` from `WidgetForm`'s constructor. Not found by any test at the time,
    because none of them created a window. Cause and fix: `DEVELOPMENT_LOG.md`.
12. **`InstanceIdentity` hashed differently per host** — trimming with
    `Path.DirectorySeparatorChar` left a trailing backslash on Linux, because
    that character is `/` there. Caught by the Linux runner on the first push,
    not by inspection. Both separators are now listed literally.
13. **`WM_HOTKEY` was never delivered** — handled in the widget's `WndProc`, but
    `RegisterHotKey` posts to the thread queue. Found while fixing the start-up
    crash; no global shortcut could ever have fired in v1.0.0.
14. **Version properties did not exist** — `Directory.Build.props` had no
    `<Version>` element, so `tools/Set-Version.ps1` rewrote nothing and the EXE
    carried a default. Found while bumping to 1.0.1.

**Found while fixing v1.0.2** (the user's report and the runs it took to fix):

15. **The settings window opened blank.** Two independent causes: the v1.0.1
    layout (nested `AutoSize` + `Dock = Top` panels inside `AutoScroll`
    containers, and a top-down `FlowLayoutPanel` measured with width 0) left the
    page zero high; and the first rewrite of `CardPanel` set `Padding` before
    assigning `Body`, so `OnLayout` → `Fit()` threw `NullReferenceException`.
    The second was caught by the new log assertion in the Windows UI tests, which
    printed the logged exception in its failure message (`CardPanel.Fit()`,
    Theme.cs). Both fixed; the tests lock the layout down page by page.
16. **The clock jumped back to the primary display.** The remembered display
    name was never updated by a drag, and a pointer in no display resolved to
    the primary. `DEVELOPMENT_LOG.md` has the details.
17. **Always-on-top was ignored from a background process.** Probed on the
    Windows runner: `SetWindowPos(HWND_TOPMOST, …)` returned **true** and did
    nothing (the style kept lacking `WS_EX_TOPMOST`, with and without
    `SWP_NOACTIVATE`) until the process was the foreground process — the
    foreground lock, exactly the situation while a fullscreen player has the
    foreground. Fixed by attaching to the foreground thread for the call
    (`AttachThreadInput`, probed: bit set, foreground unchanged) and by not
    re-asserting when nothing is in front. This is also the root cause of the
    user's "behind video playback" report, not only a test artefact.
18. **A WinForms style refresh could drop the topmost bit** — `CreateParams`
    now reports `WS_EX_TOPMOST` while the clock should be on top.
19. **The new renderer and topmost tests made wrong assumptions** — a fixed
    card is constant over time for one configuration (not across date
    formats), and `GetWindowLongPtr` does not report the topmost bit in every
    session. Both corrected from the runner's measurements; the style
    assertions sit behind a control experiment.
20. **Build details** caught by CI while fixing v1.0.2: an unqualified
    `Formatting.NumeralSystem` in the App project, WFO1000 on `StackPanel.Gap`
    and `DesignWidth`, the xUnit analyzer's `Assert.Single` preference, and a
    CA1822 on the new static row helpers.

---

## 2. Calendar correctness — independent verification

The 17 reference dates in `JalaliCalendarTests.KnownDates` were checked against
**Chromium's `Intl.DateTimeFormat` with the `persian` calendar** (the same data
ICU uses, i.e. the algorithm behind every browser's Persian dates).

✅ **executed** in the browser: all 17 Persian→Gregorian pairs matched exactly,
with `badCount: 0`.

| Persian | Gregorian | Verified |
|---|---|---|
1198/01/01 | 1820-03-20 | ✅ |
1229/01/01 | 1850-03-21 | ✅ |
1279/01/01 | 1900-03-21 | ✅ |
1350/01/01 | 1971-03-21 | ✅ |
1370/01/01 | 1991-03-21 | ✅ |
1395/01/01 | 2016-03-20 | ✅ |
1399/01/01 | 2020-03-20 | ✅ |
1399/12/30 | 2021-03-20 | ✅ |
1402/01/01 | 2023-03-21 | ✅ |
1402/12/10 | 2024-02-29 | ✅ |
1403/01/01 | 2024-03-20 | ✅ |
1403/06/31 | 2024-09-21 | ✅ |
1403/07/01 | 2024-09-22 | ✅ |
1403/10/11 | 2024-12-31 | ✅ |
1403/10/12 | 2025-01-01 | ✅ |
1403/12/30 | 2025-03-20 | ✅ |
1404/12/29 | 2026-03-20 | ✅ |
1405/01/01 | 2026-03-21 | ✅ |
1405/09/26 | 2026-12-17 | ✅ |
1178/01/01 | 1799-03-21 | ✅ |
1633/12/29 | 2255-03-20 | ✅ |

In addition, the engine is checked against the cases a naive converter gets
wrong: Nowruz on 20 *and* 21 March, Esfand's 29/30 days at cycle boundaries,
31 Shahrivar → 1 Mehr, and the Gregorian New Year falling inside Dey. The
formatter also produces the two example lines from the specification verbatim:

```
پنجشنبه، ۲۶ آذر ۱۴۰۵
Thursday, December 17, 2026
```

---

## 3. Settings and persistence

✅ **executed** (unit tests, no Windows required):

- First run writes a complete, valid `settings.json`.
- Full round trip of every setting, including negative coordinates and a device
  name.
- Enums persist **by name**; renaming a member to a different name in the file is
  read correctly.
- A completely broken file is copied to `settings.invalid-<timestamp>.json`,
  defaults are used, and the program continues — the user's file is never lost.
- A partially valid file keeps every good value.
- Out-of-range numbers (negative, zero, `NaN`, 100000), invalid colours and
  out-of-range opacities are clamped and reported.
- Built-in presets are restored even if the file omitted them.
- Saving is atomic and leaves no `.tmp` file behind.
- Export → import reproduces the configuration; garbage is rejected with a
  message.
- A newer `schemaVersion` is accepted, honouring unknowns it can read.
- `Clone()` is deep (mutating the clone does not touch the original).

📖 **read**: `File.Move(…, overwrite: true)` maps to `MoveFileEx` with
`MOVEFILE_REPLACE_EXISTING`, which is atomic on a single volume — the property
the atomic save relies on.

⚠️ **untested**: the behaviour of the real `%LOCALAPPDATA%` path, and the HKCU
Run key. The unit tests use an in-memory fake for `IAppEnvironment` so they never
touch the real registry; the real implementation is exercised only on Windows
(checklist item 6).

---

## 4. Performance

The design eliminates work rather than optimising it:

| Configuration | Repaints |
|---|---|
| Seconds shown | 1 per second |
| Seconds hidden, no blink | 1 per minute, at `:00` |
| Clock hidden | none — the timer is stopped |
| Nothing changing | none — a frame with an identical signature is not re-rendered |

There are **no background threads**, **no polling timers**, and **no network
access**. The foreground watcher is a `SetWinEventHook` callback, which costs
nothing between events.

### Measured in CI (executed, not estimated)

| | |
|---|---|
| Published EXE, x64, single file, self-contained, compressed | **55,670,810 bytes** (about 53 MB; the single-file bundle header changes the size by a few bytes on each build) |
| File version written into the EXE | **1.0.2.0** |
| Release build | 0 errors; 8 warnings, all cosmetic (see below) |
| Core unit test suite | **166 tests, 166 passed** (Linux runner) — includes the schema 1 → 2 migration, the extreme `ClockSamples`, shadow and alignment validation |
| Windows UI test suite | **51 tests, 51 passed** (a real Windows desktop) — the settings window and every page, monitor resolution, the fixed card and shadows with real GDI+ measurement, and the topmost band over a covering window / player |
| Last verified run | run 50273549017, commit `0b84503` — the code is `6b917de`'s, verified green in run 50272523595; both jobs green again |
| Build host | GitHub Actions `windows-latest` / `ubuntu-latest`, .NET SDK 10 |

The build warnings are style-level only: CA1716 (`ILog.Error` name), CA1822
(`SettingsStore.Import`, `AppEnvironment.OpenInExplorer` could be static), CA1859
(`HandOverToRunningInstance` takes `ILog` where `FileLog` would do), CA1861 (a
constant array argument in the new settings test). None affects behaviour, and
none is in the core calendar logic.

⚠️ **still unmeasured — needs the target machine**: idle RSS, idle CPU and
start-up latency require running the EXE on a Windows desktop. The manual
checklist (items 8–9 and 29) says how to collect them. No number is claimed
here that was not measured.

---

## 5. Windows-runtime behaviour — read, and what the Windows runner executed

These are 📖 **read** from Microsoft documentation / the Win32 contract, and are
implemented accordingly. They were **not** claimed as tested in v1.0.1. Since
v1.0.2 the Windows runner of the CI (a real desktop session) executed the
behaviours in the second table; the rest remain read only:

| Behaviour | Mechanism | Confidence |
|---|---|---|
Layered window per-pixel alpha | `UpdateLayeredWindow` + `BLENDFUNCTION(AC_SRC_ALPHA)` | High — the only supported mechanism
Click-through | `WS_EX_TRANSPARENT \| WS_EX_LAYERED` | High — standard technique
No taskbar button / no Alt+Tab | `WS_EX_TOOLWINDOW`, no `WS_EX_APPWINDOW` | High
No focus stealing | `WS_EX_NOACTIVATE`, `SWP_NOACTIVATE` | High
Topmost band | `SetWindowPos(HWND_TOPMOST, SWP_NOACTIVATE)`, subject to the foreground lock — probed: ignored from a non-foreground process until the thread attaches to the foreground thread (`AttachThreadInput`) | ✅ probed and executed on the runner
Per-monitor DPI | `ApplicationHighDpiMode` + `SetHighDpiMode` + `GetDpiForMonitor` | High
Monitor identity | `MONITORINFOEX.szDevice` | High
Global hotkeys | `RegisterHotKey` / `WM_HOTKEY` | High
Startup registration | `HKCU\…\Run` | High
Rounded frame / dark title bar | `DwmSetWindowAttribute` | High (cosmetic only; ignored on old builds)
Borderless fullscreen + topmost | ordinary window stacking | High
Exclusive fullscreen | **impossible by OS design** | documented limitation

### ✅ Executed on the Windows runner (v1.0.2, run 50273549017)

| Behaviour | What the test did |
|---|---|
| Settings window layout | Built and showed every page; every visible control has a non-zero size inside the page; the first card is inside the visible part |
| Fixed background | Measured with real GDI+ text: the same card size for 8 days, Persian digits with 12-hour time, and 4 DPI scales; every time of hour 1–23 fits the fixed card |
| Card shadow | 70% shadow grows the window by twice the spread and insets the card; the signature changes |
| Topmost band | `WS_EX_TOPMOST` set after start while another process owns the foreground; off clears, on restores |
| Topmost detection | A shown overlapping form is detected in the Z-order; `RaiseTopmost` puts the clock above it; a hidden form is ignored; an ordinary form behind the topmost clock is not counted |
| Monitor resolution | Synthetic monitor sets, including negative coordinates and a display above the primary |
| Widget styles | `WS_EX_TOOLWINDOW`, `WS_EX_LAYERED`, `WS_EX_NOACTIVATE`; click-through toggling (from v1.0.1) |

The probe behind the topmost fix (also executed on the runner): a
`SetWindowPos(HWND_TOPMOST)` returned true and left the style without
`WS_EX_TOPMOST` while another process owned the foreground; `SetForegroundWindow`
on the widget and `SetWindowPos` without `SWP_NOACTIVATE` set the bit but moved
the foreground; `AttachThreadInput` to the foreground thread then set the bit with
the foreground unchanged.

What the Windows runner can still not execute (a VM with one screen, no video
player and no user) is in the manual checklist below.

---

## 6. Manual test checklist (Windows 11 required)

Each item says what to do and what "pass" looks like. Items marked ★ are the ones
most likely to surface a real problem.

**Installation**
1. Run `DesktopClock.exe` from a normal folder on a standard user account. ★ **This
   is what v1.0.0 failed**: previously the process exited immediately with
   `Window class name is not valid`. Pass: no UAC prompt, no runtime install
   prompt, the clock appears, and `desktopclock-*.log` has no exception.
2. Run it a second time. ★ Pass: no second clock; the first one shows itself and
   the settings window opens; the second process exits. The log of the second
   process says "The running instance was asked to show itself."
3. While the clock is **hidden** (tray → Hide clock), run the EXE again. Pass: the
   clock reappears and the settings window opens — hiding must not break hand-over.

**Display**
3. Drag the clock around. Pass: it follows the cursor; release and restart the
   app — it comes back to the same place.
4. Right-click → Lock position, then drag. Pass: it does not move.
5. With two monitors: set *Displays → a specific display*, move the clock there,
   restart. ★ Pass: it returns to the second monitor, not the primary.
6. While running, unplug the second monitor. ★ Pass: the clock appears on the
   remaining display and the app does **not** crash. Replug it. ★ Pass: the clock
   returns to its remembered position.
7. Change the second monitor's resolution. ★ Pass: the clock stays fully visible
   and its text is not blurry.
8. Set the second monitor to 150% and drag the clock between the two displays. ★
   Pass: the text keeps the same apparent size and stays sharp.

**Fullscreen video**
9. Play a video **fullscreen in a browser** (YouTube or similar) on the clock's
   monitor. ★ Pass: the clock stays visible on top.
10. Play a fullscreen video in VLC (default settings). Pass: same.
11. *(If you have one)* start an exclusive-fullscreen game. Pass: the clock is
    hidden by the game — this is expected; the app must not crash or steal focus.
12. Enable *Behaviour → hide for these applications* with `vlc`, play fullscreen,
    then Alt+Tab away. ★ Pass: the clock hides while VLC is in front and returns
    within the configured delay.

**Appearance**
13. Settings → Appearance: change the background colour, opacity, corner radius,
    padding, font and size. ★ Pass: the clock on the desktop updates immediately,
    before pressing Apply.
14. Press **Cancel**. ★ Pass: the clock returns to its previous look instantly.
15. Apply, close the app, reopen. Pass: the applied look persists.
16. Try all three presets. Pass: Minimal has no card, Classic is a rounded
    translucent card, Cinema is large with no card.
17. Drag the *Window opacity* slider to its minimum. ★ Pass: the clock stops at
    20% and never becomes invisible.

**Click-through**
18. Enable click-through, then click the desktop behind the clock. ★ Pass: the
    click lands on the desktop, not the clock.
19. While click-through is on, use the tray icon to turn it off. ★ Pass: it
    becomes clickable again. (This is the documented escape route.)

**Settings and shortcuts**
20. Set a hotkey that another program already owns (e.g. Win+E). ★ Pass: a clear
    message says Windows or another application uses it.
21. Press the configured show/hide hotkey while a text editor has focus. ★ Pass:
    the clock toggles **and the text editor keeps its focus**.
22. Set *Shortcuts → show/hide* to something else and confirm it works after
    Apply.

**Startup**
23. Enable *Startup → Start when I sign in*, sign out and back in. ★ Pass: the
    clock appears after the configured delay. Check Task Manager → Startup shows
    "DesktopClock".
24. Disable it, sign out and in. Pass: no clock, and no entry in Task Manager →
    Startup.

**Robustness**
25. Delete a line from `settings.json` and restart. Pass: the app starts with
    defaults for that part and logs the repair.
26. Corrupt `settings.json` (paste `}{`) and restart. ★ Pass: the app starts,
    writes `settings.invalid-*.json`, and logs the reason.
27. Set `"windowOpacity": 0` by hand and restart. Pass: it is repaired to 20,
    and the repair is logged.
28. Make the settings folder read-only and change a setting. Pass: an error is
    logged, the app keeps running, and no crash occurs.
29. Leave the clock running for 24 hours with seconds shown. ★ Pass: memory is
    flat (no steady climb), and Task Manager shows 0% CPU between ticks.
30. Exit from the tray menu. Pass: the process ends, the tray icon disappears, and
    `desktopclock-*.log` ends with "Desktop Clock exited cleanly."

**v1.0.2 checks (the four reported defects)**

31. Open Settings at 100%, 125%, 150% and 200% scaling. ★ Pass: every page shows
    its controls, nothing is clipped, and long pages scroll; nothing is blank
    (the v1.0.1 failure). The log has no error.
32. Drag the clock toward the second monitor and release. ★ Pass: it stays where
    you dropped it; the display and position survive a restart; dropping it in the
    gap between displays goes to the nearest one, not the primary.
33. With the clock on the second monitor, unplug it; replug it. ★ Pass: the clock
    sits at the default corner of the remaining display and returns to the second
    display with its remembered position when replugged.
34. Leave the fixed background on across a minute and an hour change. ★
    Pass: the card's width and height do not change and the text stays centred.
    Turn *Fixed background size* off: the card follows the text again.
35. Change the clock alignment, the text shadow and the card shadow. ★ Pass: each
    takes effect immediately; a card shadow appears around the card without moving
    the text; Cancel puts the previous look back.
36. Play a fullscreen video in PotPlayer on the clock's monitor with *Stay on
    Top: Never* or *While playing in fullscreen mode*. ★ Pass: the clock stays
    visible. With *Always* PotPlayer can still cover it — documented; use
    auto-hide if you need the clock hidden there.
37. Give the Persian and the Gregorian date different fonts, sizes and weights.
    ★ Pass: each line keeps its own look, and a saved preset carries both.

**v1.0.3 Stage 3A checks (interface language)**

38. Open Settings → General. The first card is *Interface*, with *Interface
    language*. Choose **فارسی**. ★ Pass: the title bar, every navigation
    caption, page heading, description, button, check box, hint, message box
    and the footer switch to Persian at once; the window does not close or
    resize; the selected page and any unsaved change stay. Choose **English**:
    everything is back.
39. Close the settings window and quit from the tray, then start the clock
    again. ★ Pass: the settings window, the tray menu and the clock's
    right-click menu all open in the chosen language; `settings.ui.json` next
    to `settings.json` reads `"language": "fa"` or `"en"`, and `settings.json`
    was not rewritten by the change.
40. Switch the language while the clock shows Persian digits next to a
    Gregorian date (or English digits next to a Persian date). ★ Pass: the
    digits and the calendar keep their own settings — the interface language
    changes nothing on the clock.
41. Open Settings, change a setting without pressing Apply, then switch the
    interface language. ★ Pass: the change is still shown; Cancel restores
    the clock's previous look but leaves the interface language as chosen.
42. Close the app, delete or corrupt `settings.ui.json`, start again. ★ Pass:
    the window opens in English with the default size, the clock starts, and
    the log has no error.
43. Open the tray menu and the clock's right-click menu in Persian. ★ Pass:
    the items are in Persian, the menu reads right to left, and every item
    still does what it did in English.

**v1.0.3 Stage 3B checks (Persian right-to-left layout)**

44. Set the interface to فارسی. ★ Pass: the navigation column is on the
    right; each setting's name and hint is on the right of its control; the
    page heading, description, section titles and paragraphs are right-aligned;
    the check boxes are drawn on the right with their text right-aligned and
    the hints lined up under the text; nothing is clipped or overlapping at
    the default size, at the minimum size or at 100/125/150/200% scaling.
45. ★ Persian letters are joined and in the right order on every page and in
    every dialog (no disconnected letters, no reversed words; ی and ک are
    Persian forms). Check the About, Startup and Displays pages and the
    Restore-defaults message box.
46. ★ Mixed lines read correctly: the detected-display line, the settings
    folder path, "Desktop Clock", `DesktopClock.exe`, `portable.txt`,
    `PotPlayerMini64`, the shortcut hints (Ctrl/Alt/Shift/Win) and the
    version line.
47. The footer shows تأیید (leftmost), اعمال, لغو from the left with the
    status text on the right; the action buttons and the error-page Close sit
    on the right; the process-name row has افزودن on the left and the name box
    on the right. The colour swatch shows the swatch and its #AARRGGBB on the
    right; a slider's readout is left of its track and the track runs right
    to left. The hotkey box keeps Ctrl+Alt+H left to right.
48. Open every combo box: the drop-down is right-aligned, reads right to
    left, and no Persian caption is cut off (language, preset, date formats,
    monitor list, fonts).
49. Switch فارسی → English and back several times: the window keeps its size,
    position and selected page, the sidebar moves sides at once, unsaved
    edits stay, Cancel restores the clock but keeps the chosen language, and
    the clock on the desktop never changes (digits, dates, position).

**Resource measurement (items 8–9 of section 4)**

Record in Task Manager → Details, after 5 minutes idle:
- `Working set (memory)` and `Commit size`.
- `CPU` between ticks, with and without seconds.
- Startup: from launch to the clock appearing (Task Manager → Startup impact, or
  a stopwatch on a cold start).

---

## 7. What is definitely not working / not present

| Item | Status |
|---|---|
| Exclusive-fullscreen overlay | Not implemented — impossible without a display filter driver or injection; documented limitation with the auto-hide alternative |
| Exact font weights (300/800) | Not implemented — GDI+ offers two; the value is stored for a future DirectRenderer |
| Auto dark/light theme following | Not implemented — deliberately omitted, reasoning in KNOWN-LIMITATIONS |
| Code signing | Not done — needs a paid certificate |
| Multi-instance sharing of one config | Not supported by design — see KNOWN-LIMITATIONS §6 |
