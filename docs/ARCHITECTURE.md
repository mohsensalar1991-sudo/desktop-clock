# Architecture

## 1. What the program has to do

Read as a requirements document, the brief reduces to six hard constraints that
decide the technology, in order of weight:

1. **Lowest possible resource use**, permanently resident, running for weeks.
2. **True transparency**: fully transparent, solid, and *semi*-transparent,
   with rounded corners and adjustable opacity.
3. **Contentious window behaviour**: topmost, click-through, no focus stealing,
   no taskbar entry, visible over fullscreen video.
4. **Exact Persian calendar**, not an approximation, with real leap-year rules.
5. **Correct multi-monitor behaviour** including per-monitor DPI and recovery
   from disconnection.
6. **One standalone EXE**, no runtime install, no admin rights.

Everything else — settings, presets, tray, hotkeys — is ordinary desktop code
that any of the candidate stacks can do.

## 2. Technology evaluation

| | RAM | Idle CPU | Startup | Native integration | Transparency | Single EXE | Verdict |
|---|---|---|---|---|---|---|---|
| **C# + WinForms + Win32** | ~35–55 MB | 0% | ~0.3 s | Full (P/Invoke is trivial) | Per-pixel via `UpdateLayeredWindow` | Yes, ~55 MB compressed | **chosen** |
| C# + WPF | ~60–90 MB | 0% | ~0.6 s | Good, but interop for layered windows is awkward | Per-pixel needs `AllowsTransparency`, which disables hardware rendering and costs a *lot* more memory | Yes | rejected |
| C# + Win32 only (no framework) | ~8–12 MB | 0% | ~0.05 s | Total | Full | Yes, ~4 MB | rejected — see below |
| C++ + Win32 | ~6–10 MB | 0% | ~0.04 s | Total | Full | Yes, ~1 MB | rejected — maintenance cost |
| Python + PySide6 | 90–200 MB | 0.5–2% | 1–3 s | Poor | Requires composition tricks | Bundled runtime, 60–120 MB | rejected |
| Avalonia / other cross-platform | ~70–120 MB | 0% | ~0.8 s | Weak on Win32 specifics | Needs layered-window interop anyway | Yes, large | rejected |

### Why not pure Win32 in C++ (the smallest option)?

It would be the smallest and fastest, and it is the *only* option that beats the
chosen one on paper. It was rejected for three concrete reasons, each of which
shows up in this specific feature set rather than in general:

- **Font work.** The unicode/Persian line needs proper shaping and fallback. With
  raw GDI that means `Uniscribe`/`DirectWrite` setup by hand; with .NET +
  GDI+ the same result is one `Graphics.DrawString` call, and the fallback to
  "Segoe UI" when a configured font is missing is free.
- **Settings UI.** A colour picker, a font picker (enumerating installed
  families), a shortcut recorder, list editing and a live preview are a few
  hundred lines in a framework and several thousand in raw Win32.
- **Maintenance.** The brief explicitly weights *maintainable* architecture. A
  single managed assembly that a C# developer can read outweighs ~40 MB of RAM
  on a machine that is already running a video player.

### Why not WPF for the whole program?

WPF's per-pixel transparency (`AllowsTransparency = true`) forces a software
composited window: it is measurably slower to redraw and costs significantly
more memory than a Win32 layered window. It also still requires P/Invoke for
click-through, `WM_NCHITTEST`, hotkeys and topmost re-assertion — the very
things the widget is made of. Using WPF *only* for the settings window (the
original plan) was implemented and then dismissed: it would enable a second
windowing stack, a second font stack and a second thread model in one process
for a dialog that amounts to labels, sliders and combo boxes. One UI stack kept
the program honest and the binary smaller.

### Decision

**C# on .NET 10 (LTS) with WinForms as the UI stack and raw Win32 for everything
the framework does not expose.** .NET 10 LTS matches the platform the SDK
targets and keeps support until November 2028.

**Native AOT was evaluated and rejected.** It is attractive (no runtime, instant
start, ~10 MB EXE) but WinForms has no AOT support; its marshalling and resource
paths rely on runtime reflection and `System.Drawing.Common` uses GDI+ through
non-AOT-friendly paths. Publishing AOT would mean either dropping WinForms for
hand-written Win32 (see above) or shipping something that fails at runtime
instead of at build time. **Trimming is likewise off**, for the same reason —
WPF cannot be trimmed safely, and a trimmed desktop app fails late.

The published EXE is `SelfContained + PublishSingleFile + EnableCompressionInSingleFile`.
ReadyToRun is off: it roughly doubles the size for a startup difference that is
already imperceptible on an SSD.

## 3. Process and thread model

```
Program.Main                       [STAThread]
 ├─ AppEnvironment                  paths, portable mode, HKCU Run key
 ├─ FileLog                         %LOCALAPPDATA%\DesktopClock\desktopclock-YYYYMMDD.log
 ├─ SingleInstanceGuard             Local\DesktopClock.<hash of data dir>
 │   └─ InstanceIdentity            per-installation key (unit tested)
 ├─ SettingsStore.Load()            validates and repairs, quarantines a broken file
 └─ ClockApplicationContext         ApplicationContext, owns everything
     ├─ WidgetForm      (layered, borderless, no taskbar, no activation)
     │   ├─ ClockRenderer          pure measurement + GDI+ painting into a Bitmap
     │   ├─ WindowManager          ex-styles, topmost band, visibility, DPI
     │   └─ Timer × 4              render tick, topmost re-assert, position
     │                             persistence, display-change settle
     ├─ HotkeyManager              RegisterHotKey on the widget's HWND
     │   └─ HotkeyMessageFilter    IMessageFilter that receives WM_HOTKEY
     ├─ ForegroundWatcher          SetWinEventHook(EVENT_SYSTEM_FOREGROUND)
     ├─ TrayIcon                   NotifyIcon + ContextMenuStrip
     └─ SettingsWindow             created on demand, edits a clone
```

A second launch, when the mutex is already held, does not reach any of that: it
resolves the same `InstanceIdentity`, posts
`InstanceChannel.ShowMessageName` to the running widget, and exits. The widget
shows itself and raises `ShowRequested`, which opens the settings window.

**There is exactly one thread.** The foreground hook is `WINEVENT_OUTOFCONTEXT`,
so its callback is delivered to the existing message loop rather than on a
system thread. Every timer is a WinForms `Timer` (a `WM_TIMER` on the UI thread).
Consequences: no locks anywhere, no `Invoke`/`BeginInvoke` marshalling, and no
way for the widget to be painted while its settings are being swapped.

## 4. The rendering pipeline

The clock is a layered window. `UpdateLayeredWindow` is the only Win32 API that
composites a per-pixel-alpha bitmap, and it is what makes all three background
modes work in one code path:

```
AppSettings ──► ClockTextFormatter.Build(now)   →  three strings (or null)
            ──► ClockRenderer.Build(...)        →  WidgetFrame (sizes, fonts,
                                                    colours, line rectangles)
            ──► Graphics.FromImage(surface)     →  32bpp ARGB Bitmap
            ──► UpdateLayeredWindow             →  screen
```

A chroma-key window (`TransparencyKey`) was rejected: it cannot express a
semi-transparent card at all, and anti-aliased rounded corners against a
transparency colour produce visible fringing.

### A fixed background

By default (`appearance.fixedSize`, schema 2) the card is sized from the widest
text the current settings can produce, not from the text of the moment:
`ClockSamples` returns the extreme candidates — the widest digit in every
position (`88:88:88`, with `:` and a space, with and without the 12-hour
marker), every Persian weekday × month and every Gregorian weekday × month —
and `ClockRenderer.MeasureFixedContent` measures them with the actual font. The
result is cached against a key over the settings that decide it (fonts, sizes,
formats, visibility, alignment, scale, gap), so it is computed once per
settings change and the per-second path does no extra measuring. The three
lines are centred inside the card.

With `fixedSize` off, `MeasureContent` sizes the card from today's text, as
1.0.0 and 1.0.1 did.

A card shadow (`appearance.cardShadow`, 0–100) is drawn as concentric rounded
outlines behind the card. The window grows by the shadow spread on each side
and `WidgetFrame.CardBounds` is the card inset by that spread; with no shadow
the card fills the window exactly as before.

### Not repainting when nothing changed

`WidgetFrame.Signature` is a string over the drawn text, the size and the
colours. `WidgetForm.RequestRender` compares it with the previous frame and
returns early when it matches. Combined with the re-armed one-shot timer
(`ClockTextFormatter.NextUpdateDelay`), the costs are:

| Configuration | Repaints |
|---|---|
| Seconds shown | 1 / second |
| Seconds hidden, no blink | 1 / minute (`:00` boundary) |
| Clock hidden | 0 |
| Between changes, everything else | 0 — no polling anywhere |

### Why fonts are cached

`FontCache` keys fonts by (family, pixel size, style) and disposes them only when
the whole renderer is disposed. Creating a `Font` per frame is the classic
WinForms leak: at one frame per second the process would exhaust its GDI handle
quota within days, which is exactly the "reliable during long sessions"
requirement in the brief.

Fonts are created at **pixel** size (`GraphicsUnit.Pixel`) computed from the
monitor's effective DPI, so a 66 DIP clock is 66 px at 100% and 99 px at 150% and
looks identical on both.

GY: GDI+ exposes Regular and Bold. Weights ≥ 600 are rendered bold. This is noted
as a limitation; a DirectWrite renderer would honour 300/800 exactly, and the
weight is stored so that change is possible without a migration.

## 5. Multi-monitor and DPI

- The process is **PerMonitorV2** aware, declared by the project property
  `ApplicationHighDpiMode` and applied by `Application.SetHighDpiMode` in
  `Program.Main` before any window exists. The manifest carries only the
  unrelated settings (long paths, UTF-8 code page, requested privilege level):
  the WinForms analyser (WFO0003) flags DPI settings duplicated between the two.
- `MonitorService` enumerates with `EnumDisplayMonitors` and resolves
  `GetMonitorInfo` — full bounds *and* work area (taskbar-excluded), plus
  effective DPI via `GetDpiForMonitor`.
- Identity is the **GDI device name** (`\\.\DISPLAY2`), which Windows keeps
  stable for a port+adapter across disconnects and reboots. The friendly name
  ("DELL U2720Q") is stored only for display.
- Resolution order when restoring: exact device name → whichever monitor
  contains the saved centre point → any monitor intersecting the saved rect →
  primary.
- **A point in no display gets the nearest display**, not the primary: the
  distance is squared against each monitor's rectangle (`MonitorService.GetMonitorAt`),
  so a pointer in the gap between two displays, or on the edge of a rotated one,
  does not make a drag jump across the desktop.
- **"Remember position" follows the display the clock is on.** While dragging,
  the pointer's display is the current one; when the drag ends, the display under
  the clock and the position are both saved at once. At startup and on a display
  change, the remembered device name is tried first, then the remembered
  position.
- **The remembered coordinates and device name are never overwritten when the
  preferred display is missing.** The clock temporarily moves to the default
  corner of a display that is there, keeps the preferred position in memory, and
  returns to it when the display does. `WidgetForm._onFallbackMonitor` is what
  stops the fallback position from being mistaken for the user's choice.
- `WM_DISPLAYCHANGE` and `WM_DPICHANGED` trigger a re-layout after a short settle
  timer, because during a mode change `EnumDisplayMonitors` can still report the
  old geometry.

## 6. Window behaviour

**Window creation.** The widget is an ordinary WinForms `Form` and keeps the window
class WinForms registers for it. `CreateParams.ClassName` is deliberately **not**
set: that property names an *already registered* system class to derive from, and
`NativeWindow.WindowClass.RegisterClass` calls `GetClassInfo` on it and throws for
anything else. Assigning an invented name there is a start-up crash, which is what
v1.0.0 shipped. `CreateParams` therefore changes only the extended styles.

**Styles.** `WS_EX_TOOLWINDOW` (no taskbar button, no Alt+Tab), no caption or
sizing frame, `WS_EX_LAYERED` (required for `UpdateLayeredWindow`), and
`WS_EX_NOACTIVATE` so a click never takes focus from the video.

**Single instance.** Two separate mechanisms, because they answer different
questions:

- *Exclusion* is a named mutex, `Local\DesktopClock.<FNV-1a of the data folder>`
  (`InstanceIdentity`, unit tested). The mutex is created unowned and then acquired
  with a bounded wait, so a second launch cannot be told it is a duplicate before
  the first has actually taken ownership, and an owner that died is detected as
  `AbandonedMutexException` and taken over rather than blocking the program forever.
  `Local\` plus a per-user data folder gives both session and user isolation.
- *Hand-over* is a message the OS registers by name
  (`RegisterWindowMessage("DesktopClock.Application.ShowSettings")`), posted to the
  widget found by its caption. A registered message has the same id in every process
  of the session, needs no window class, and cannot collide with a fixed `WM_APP`
  constant chosen by someone else.

**Global hotkeys.** `RegisterHotKey` posts `WM_HOTKEY` to the *thread* queue, not to
the window, so it is routed by an `IMessageFilter` installed before the message loop
starts. Handling it in the form's `WndProc` — as v1.0.0 did — means it never arrives.

**Always on top.** `HWND_TOPMOST` plus a guard that re-asserts the topmost band
only when it is actually needed. `WindowManager.IsCoveredByTopmostWindow`
walks the Z-order from `GetTopWindow(0)` down to our own handle and reports any
visible, non-iconic window in front of the clock that overlaps `WidgetBounds`;
only then is `RaiseTopmost` called. The clock is topmost, so anything in front
of it is either in the topmost band (a player's stay-on-top window, or its
borderless fullscreen window promoted to topmost) or has just been put above
it; re-asserting is right in either case. The `WS_EX_TOPMOST` bit is not
consulted — the Z-order position is what decides whether the clock is covered.
The guard's interval starts at one second, doubles after three consecutive quiet
checks up to eight seconds, and drops back to one second when covered. It is
re-armed at once when the clock is shown and, through the same
`EVENT_SYSTEM_FOREGROUND` hook the auto-hide feature uses, 300 ms after
another application comes to the foreground — which is when a player goes
fullscreen or puts itself on top. Raising our own window produces a foreground
event for our own process; that one is ignored.

**The foreground lock.** `SetWindowPos` to the top of the topmost band is
subject to the foreground lock: from a process that is not the foreground one
it returns true and does nothing. Probed on the CI Windows runner: the style
kept lacking `WS_EX_TOPMOST`, with and without `SWP_NOACTIVATE`, hidden or
visible. While a fullscreen player owns the foreground window this is exactly
the situation — which is why the clock fell behind video. `WindowManager`
therefore attaches its thread's input to the foreground window's thread
(`AttachThreadInput`) for the duration of the `SetWindowPos(HWND_TOPMOST,
SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE)` call and detaches straight away.
Probed, the topmost bit is then set and the foreground window does not
change: no focus is taken. `CreateParams` also reports `WS_EX_TOPMOST` while
the clock should be on top, so a WinForms style refresh (`UpdateStylesCore`
rewrites the extended style from `CreateParams`) cannot drop the bit.

This is what keeps the clock above a player's topmost window without taking
focus. A player that keeps re-asserting its own topmost position while playing
can still sit above the clock during playback; that is documented as a
player-specific limitation rather than solved by fighting it in a loop.

**Click-through.** `WS_EX_TRANSPARENT | WS_EX_LAYERED` makes hit-testing fall
through. Because that also makes the clock's own context menu unreachable, the
tray icon and a global hotkey are the escape routes; both are documented in the
settings page itself.

**Fullscreen video — what actually works.**

| Video mode | Result |
|---|---|
| Windowed | Clock stays on top. |
| **Borderless / windowed fullscreen** (browsers, VLC's default, `mpv --fullscreen`, PotPlayer, most streaming sites) | **Works**: these are ordinary topmost-capable windows covering the monitor. |
| **Exclusive fullscreen** (`DirectX` exclusive mode, some games and a few players) | **Does not work, by design of the OS**: exclusive mode bypasses the desktop compositor, so no window — ours included — can appear over it. The closest reliable alternative is the auto-hide feature: hide the clock while the player is in front and show it again on switch. |

The program does not lie about this: it is in the settings UI, in
`docs/KNOWN-LIMITATIONS.md`, and in this document.

**Focus.** The widget is `WS_EX_NOACTIVATE` and never calls `SetForegroundWindow`.
Its context menu is the single exception — a menu must take focus to be usable,
and it returns focus on close.

## 7. Settings model and persistence

- One versioned JSON document (`schemaVersion`), written with
  `System.Text.Json` **source generation**, so serialisation works identically in
  a framework-dependent build, a single-file build and a future AOT build.
- Enums are persisted **by name**, so reordering an enum can never silently move
  a user's value.
- Writing is atomic: serialise → `settings.json.tmp` → `File.Move(overwrite: true)`
  (`MoveFileEx` with `MOVEFILE_REPLACE_EXISTING`). A crash mid-save leaves the old
  file intact.
- Reading is tolerant: an unparseable *property* is skipped, and
  `SettingsValidator.Normalize` then clamps every value into the renderable range
  and reports what it changed. An unparseable *document* is copied to
  `settings.invalid-<timestamp>.json` and defaults are used — the user's file is
  never destroyed.
- The settings window edits a **clone**. Every change raises `PreviewChanged`,
  which the host applies to the live widget (the live preview). *Apply* copies the
  clone onto the live object and saves; *Cancel* drops the clone and re-applies
  the live object. No restart, ever.
- **Schema 2 (v1.0.2) turns the fixed background on for older files.** v1.0.0 and
  v1.0.1 wrote `fixedSize: false` without ever reading it, so the upgrade
  switches it on and logs that it did. From schema 2 on the stored value is the
  user's. New values — clock alignment, card shadow, higher text-shadow range —
  are part of the preset too.

### The settings window's layout

v1.0.1's settings window opened blank on a real machine. The page was built from
nested `AutoSize` + `AutoSizeMode.GrowAndShrink` panels with `Dock = Top`
children inside `AutoScroll` containers, and a `FlowLayoutPanel` with
`FlowDirection = TopDown`, `WrapContents = false`, `Dock = Top`; measured with
width 0 (which is what a `Panel` whose layout has not run yet reports) the
whole page came out with no usable height.

v1.0.2 replaces that with explicit layout in `SettingsUi/Theme.cs`:

- `StackPanel : Panel` positions every visible child itself, top to bottom, at
  the width of the stack and the height the child sets; it never asks WinForms
  to measure an auto-sized, docked control. `ContentHeight` is the sum of the
  child heights and the gaps; a child of height 0 is skipped.
- `CardPanel : Panel` owns one `StackPanel Body` and `Fit()` sizes the card to
  its rows: `Height = Body.ContentHeight + Padding.Vertical`. The page calls
  `Fit()` on every card once all its rows have been added, then sizes itself
  from `ContentHeight`.
- Every row is a plain `Panel` with the label column and the control placed at
  explicit coordinates. Label heights come from
  `TextRenderer.MeasureText(..., WordBreak | TextBoxControl)` with the actual
  font at the current DPI; control heights from their own size (combo boxes
  from their font).
- Every number is written in 96-DPI units and multiplied by
  `DeviceDpi / 96`. The form uses `AutoScaleMode.None` and rebuilds itself at
  the display's DPI on `WM_DPICHANGED` and when its handle is first created if
  the DPI differs from the system DPI it was constructed with.
- The whole build (shell, navigation, page) is wrapped in a handler that logs
  the exception and shows it in the window instead of leaving it empty; each
  page build has the same treatment and falls back to an error page.

 ## 8. Native API surface

Deliberately small — everything is in `Native/NativeMethods.cs`:

| API | Why |
|---|---|
| `SetWindowLongPtr` / `GetWindowLongPtr` | tool-window, no-activate, click-through extended styles |
| `SetWindowPos` | topmost band, activation-free moves |
| `UpdateLayeredWindow` | per-pixel alpha compositing |
| `EnumDisplayMonitors`, `GetMonitorInfo`, `EnumDisplayDevices` | monitor enumeration, work areas, friendly names |
| `GetDpiForMonitor` (shcore) | effective DPI per monitor |
| `RegisterHotKey` / `UnregisterHotKey` | global shortcuts |
| `RegisterWindowMessage` | the second-launch hand-over message |
| `FindWindow` | locating the running widget **by caption**, never by class |
| `PostMessage` | delivering the hand-over message |
| `SetWinEventHook` (EVENT_SYSTEM_FOREGROUND) | auto-hide watching and topmost re-arm, no polling |
| `GetTopWindow` / `GetWindow` / `GetWindowRect` / `IsIconic` / `IsWindowVisible` | Z-order walk for the topmost guard |
| `AttachThreadInput` / `GetCurrentThreadId` | foreground permission for `SetWindowPos`, released at once |
| `DwmSetWindowAttribute` | Windows 11 rounded frame and dark frame for the settings window |
| `ChooseColor` (comdlg32) | native colour picker |

Everything is wrapped so a failure returns a value or logs, never throws out of
the message loop.

## 9. Calendar

`JalaliCalendar` implements the Borkowski (1996) break-year algorithm — the same
rule used by `jalaali-js` and matched against `Intl.DateTimeFormat` with the
`persian` calendar. It is exact for 1178–1633 Jalali (1799–2254 Gregorian), which
covers any date this program will show; outside that range the Persian line
degrades to the Gregorian date rather than showing a wrong one.

Correctness is asserted by tests, not by inspection:

- Nowruz and Esfand 30 for known leap years (1399, 1403, 1408) and non-leap
  years (1400, 1404).
- 12,000+ consecutive daily round trips.
- Year length always 365 or 366 and always consistent with `IsLeapYear`.
- Nowruz falls in 20–22 March for 1300–1500 (it is 22 March in 1301–1338,
  which is what the browser's Persian calendar reports too), and the nowruz
  day agrees with ICU for every year of the supported range except 1503 and
  1602 (see KNOWN-LIMITATIONS §13 for that disagreement).
- Weekday names follow the Iranian week (Saturday-first).
- Boundaries where a naive converter breaks: 31 Shahrivar → 1 Mehr,
  10 Esfand in a Gregorian leap year, Gregorian New Year falling inside Dey.

## 10. Repository layout

```
src/DesktopClock.Core/     platform-independent, unit-tested on any OS
  Calendar/                JalaliDate, JalaliCalendar
  Formatting/              numeral systems, formatters, English name tables
  Input/                   hotkey theory (modifier masks, formatting, validity)
  Logging/                 ILog, NullLog, rolling FileLog
  Settings/                model, defaults, presets, validation, store, colours
src/DesktopClock.App/      Windows-only
  Native/                  all P/Invoke + thin wrappers (window, monitors, hotkeys)
  Rendering/               FontCache, ClockRenderer, LayeredWindow, WidgetFrame
  Widget/                  WidgetForm
  SettingsUi/              SettingsWindow, theme and custom controls
  Services/                environment, tray, single instance, foreground watcher, icons
tests/DesktopClock.Tests/  xUnit, no Windows required
tests/DesktopClock.App.UiTests/  xUnit, Windows only: real HWNDs, styles, mutex, hand-over
tools/                     Build.ps1, Test.ps1, Publish.ps1
docs/                      this file and the delivery documents
```

The split exists for one practical reason: **the core can be tested without
Windows**. The GitHub Actions workflow runs the full suite on Linux on every
push, which is what makes the calendar and settings logic verifiable from a
development environment that has no Windows desktop.

The second split exists for the opposite reason. A suite with no Windows desktop
cannot catch a bug in window creation, and in v1.0.0 nothing did: 138 unit tests
passed and the EXE still crashed on every start-up. `DesktopClock.App.UiTests`
creates the real widget window on the Windows runner, so the class name, the
extended styles, the mutex and the hand-over message are asserted by execution
rather than by inspection. Since v1.0.2 it also builds and shows the settings
window and every page, measures the fixed card with real GDI+ text and checks the
topmost band against a covering window while another process owns the foreground
— the settings layout and the foreground lock are exactly the kind of thing a
non-Windows test cannot see. Anything that needs an HWND belongs there, not in
the core suite.
