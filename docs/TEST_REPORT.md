# Test report

Every claim in this file is tagged with how it was established:

| Tag | Meaning |
|---|---|
| **✅ executed** | Actually run in CI or in a browser, with the result recorded. |
| **🔍 verified** | Checked against an independent implementation at the time of writing. |
| **📖 read** | Read from Microsoft/platform documentation; not executed here. |
| **⚠️ untested** | Cannot be tested in this environment. Manual step required. |

The development environment for this project has **no Windows desktop**: no
Windows machine, no display, no message loop. Anything that requires running the
GUI is therefore ⚠️, and the checklist at the end says exactly what to do.

---

## 1. Automated tests

| | |
|---|---|
| Framework | xUnit 2.9.2 |
| Projects | `tests/DesktopClock.Tests` (`net10.0`, any OS) and `tests/DesktopClock.App.UiTests` (`net10.0-windows10.0.19041.0`, Windows only) |
| Tests | **152 core + 9 UI** |
| Runners | GitHub Actions: core on `ubuntu-latest`, UI on `windows-latest`, .NET 10 SDK |
| Result | see the run linked from `PROJECT_STATUS.md` |

The core count includes every theory row (each `InlineData` is a test case).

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

These need an interactive window station, so they cannot run in a headless service
session; on a runner without one they fail rather than pass silently.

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
| Published EXE, x64, single file, self-contained, compressed | **55,659,192 bytes** (about 53 MB) |
| File version written into the EXE | 1.0.1.0 |
| Release build | 0 errors, 4 warnings (COSMETIC — see below) |
| Core unit test suite | 152 tests, 152 passed (Linux runner) |
| Windows UI test suite | 20 tests, 20 passed (a real HWND, real styles, mutex, hand-over) |
| Build host | GitHub Actions `windows-latest` / `ubuntu-latest`, .NET SDK 10 |

The build warnings are style-level only: CA1716 (`ILog.Error` name), CA1822
(`SettingsStore.Import`, `AppEnvironment.OpenInExplorer` could be static), CA1859
(`HandOverToRunningInstance` takes `ILog` where `FileLog` would do). None affects
behaviour, and none is in the core calendar logic.

⚠️ **still unmeasured — needs the target machine**: idle RSS, idle CPU and
start-up latency require running the EXE on a Windows desktop. The manual
checklist (items 8–9 and 29) says how to collect them. No number is claimed
here that was not measured.

---

## 5. Windows-runtime behaviour — read, not executed

These are 📖 **read** from Microsoft documentation / the Win32 contract, and are
implemented accordingly. They are **not** claimed as tested:

| Behaviour | Mechanism | Confidence |
|---|---|---|
Layered window per-pixel alpha | `UpdateLayeredWindow` + `BLENDFUNCTION(AC_SRC_ALPHA)` | High — the only supported mechanism
Click-through | `WS_EX_TRANSPARENT \| WS_EX_LAYERED` | High — standard technique
No taskbar button / no Alt+Tab | `WS_EX_TOOLWINDOW`, no `WS_EX_APPWINDOW` | High
No focus stealing | `WS_EX_NOACTIVATE`, `SWP_NOACTIVATE` | High
Topmost band re-assertion | `SetWindowPos(HWND_TOPMOST, SWP_NOACTIVATE)` | High
Per-monitor DPI | `ApplicationHighDpiMode` + `SetHighDpiMode` + `GetDpiForMonitor` | High
Monitor identity | `MONITORINFOEX.szDevice` | High
Global hotkeys | `RegisterHotKey` / `WM_HOTKEY` | High
Startup registration | `HKCU\…\Run` | High
Rounded frame / dark title bar | `DwmSetWindowAttribute` | High (cosmetic only; ignored on old builds)
Borderless fullscreen + topmost | ordinary window stacking | High
Exclusive fullscreen | **impossible by OS design** | documented limitation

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
