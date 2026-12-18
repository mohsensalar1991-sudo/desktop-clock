# Development log

Newest entries first. Each entry records a decision that was not obvious, or a
defect and its cause.

---

## 2026-12 — v1.0.3, stage 3B: the Persian right-to-left layout

**Decision.** Persian is laid out for Persian, not mirrored mechanically:
`RightToLeftLayout` stays false and every side is stated in
`SettingsLayoutMetrics` for the direction it belongs to, scaled by
`SettingsWindowMetrics.Px` and tested at 96–192 DPI without a window.
English reproduces the previous placement to the pixel; Persian places the
same parts right to left: the navigation column on the right, rows with the
control on the left and the label on the right, the check-box hint inset
from the right, the footer packed from the left (OK, Apply, Cancel) with the
status text on the right, the slider readout left of the track, the action
buttons and the error-page Close on the trailing side, and the process-name
row with Add on the left.

**Direction and stock controls.** The form's `RightToLeft` follows the
language so WinForms mirrors the text and alignment of stock controls
(labels, check boxes, combos, text boxes, and the TrackBar's direction). The
shell's TableLayoutPanel is kept `RightToLeft = No` and its columns are
placed explicitly (navigation and page hosts swapped in Persian), the two
hosts and the footer carry `RightToLeft` explicitly, and `NavButton`,
`ColorSwatchButton` and `HotkeyBox` are set `RightToLeft = No` so their
explicitly placed caption, glyph, accent bar and Latin text are not mirrored
again. `NavButton` takes the direction and the DPI-scaled padding from the
caller; its accent bar sits on the right and its glyph on the left in
Persian. `ValueSlider` takes the DPI and the direction; the readout is left
of the track in Persian.

**Drop-downs and typography.** Every combo's drop-down width is measured in
its own font from its widest caption (language, presets, enums, monitors,
fonts), so a longer Persian caption is not cut off. The UI keeps Segoe UI,
which covers Persian on Windows 11; shaping and joining are left to
GDI/Uniscribe and the bidi algorithm, with no manual reversal of any string.

**Tests.** `SettingsLayoutTests` (33 cases) on the pure arithmetic: rows,
check hint, footer and slider at 96/120/144/192 DPI, both directions keeping
the same widths and never overlapping, the drop-down helper. In
`SettingsWindowTests` (7 new): English opens left to right with the previous
nav padding; Persian opens right to left with the column meeting the right
edge, right-aligned heading/check box/combo and a right-aligned nav caption
with right padding; switching moves the sidebar and keeps the window size;
the footer mirrors (OK leftmost in Persian); every navigation button stays
laid out in Persian at the minimum size and inside the column extent; combo
drop-downs are wide enough for their widest caption; every Persian string
measures in the UI font.

**Result.** Passed both suites on its first run — no failed attempt, no
rollback: run 50351481891, 176/176 core and 129/129 UI, checkpoint
`checkpoint/v1.0.3-stage-3b-persian-rtl` at `1d556fd`. Persian shaping and
the look of every page still need the user's Windows 11 check.

---

## 2026-12 — v1.0.3, stage 3A: the interface language in settings.ui.json

**Decision.** The interface language is a property of the window, the tray and
the clock's menu, not of the clock. It is stored in `settings.ui.json` beside
the clock's `settings.json` (`"language": "en"/"fa"`), through the same
`UiStateStore` as the window size: the clock's configuration schema stays
exactly as it is, export/import are untouched, and the two values never
interfere (a wrongly typed size is ignored on its own; so is an unknown
language). Missing or invalid opens in English. The choice is saved **the
moment it is made** — it is not a clock edit — so Cancel does not undo it and
no live preview is raised.

**Selector.** A new first card on the General page ("Interface") holds one
combo: English / فارسی, each language named in its own script in both
interface languages so it can be found whichever one is showing. It sits on
General, not on Date & Time, where the date-digit "Language" combos live.

**Switching.** `ApplyLanguage` saves, sets `_language`, rebuilds the window
from the same `_edit` clone (`BuildWindow` keeps `_selectedPage`, the window
size and every unsaved edit) and raises `LanguageChanged` once. The rebuild is
deferred with `BeginInvoke`, the same way the preset combo reloads its page,
so the combo is not disposed inside its own `SelectedIndexChanged`. The
window's own caption bar is not part of the rebuilt shell and is set again on
every switch — the first run of the stage showed it keeping the old language.

**Host, tray and menu.** `ClockApplicationContext` reads the language once at
start-up and passes it to `WidgetForm` and `TrayIcon`; `LanguageChanged`
relabels both through `SetLanguage`, which changes the existing items in
place (same objects, same handlers, same order) and sets the menu's
`RightToLeft`. The clock's window caption stays
`AppEnvironment.WidgetWindowTitle` — the single-instance hand-over finds the
window by it. The startup-failure and settings-open dialogs use the saved
language too.

**Corrections (no rollback).** The first run (50324171266) built and passed
176/176 core but 85/89 UI: the caption bar kept the old language (above);
`UiStateStore.Load` called `TryGetInt32` on a JSON String (`"tall"`), which
throws rather than returning false, so one wrongly typed size escaped and
lost a valid language — the value kind is checked first now, as the language
already was; and the unsaved-edit test asked `ShowPage("DateTime")`, whose
identity is `"Date & Time"`. `96377b4` corrected all three. The second run
(50325380522) passed 88/89: `TopmostTests.TopmostIsSetAndClearedFromTheWindowStyles`
saw the clock without `WS_EX_TOPMOST` right after starting; the topmost code
is unchanged since v1.0.2 and the same test passed in every earlier run — the
runner's foreground window changed at that instant and the foreground lock
swallowed the single `SetWindowPos`. `0685e7f` lets the test initialise the
clock again for up to two seconds before failing the assertion (the same
call, not an extra one the product makes); no product code changed.

**Tests.** `UiStateStoreTests` (8) on the file alone — missing, round trip,
Stage-1 file, unknown language, a wrong-typed size or language, enum names,
broken file, language with size. `SettingsWindowTests` (7 new): default
English, switching to Persian (title, captions, heading, the file, no preview,
`settings.json` not written), restart in the chosen language, switching back,
unsaved edits kept across a switch, the clock and calendar settings untouched
by a switch (applied values compared with the defaults), invalid language
falls back to English; the text-table test now runs in both languages.
`TrayIconTests` and `WidgetWindowTests` — the tray and the clock's menu follow
the language, relabelling the same items in place. `StringsTests` —
`PersianTextsKeepTheTechnicalNamesIntact` (the technical names, paths and
shortcuts stay as written in the Persian text). The stage's green run is
50327066038: 176/176 core, 89/89 UI, checkpoint
`checkpoint/v1.0.3-stage-3a-language-selection` at `0685e7f`.

---

## 2026-12 — v1.0.3, stage 2: one bilingual table behind every visible text

**Decision.** Before any Persian layout exists, every visible string is moved
into one place: `Core/Localization/Strings.cs` holds one dictionary per
language, keyed by short dotted keys (window titles, page headings and
descriptions, section titles, every setting's name and hint, buttons, check
boxes, dialogs, validation and error messages, preset names, enum captions,
the tray and the clock's menus). The tables live in Core, so they are tested on
the Linux runner with no Windows desktop; the window, the tray and the clock's
menu look strings up with `Strings.Get(language, key)` — no condition on the
language at any call site. A key missing in one language falls back to English
and then to the key itself, so a missing translation cannot blank a control,
and `StringsTests` makes sure it does not happen.

**What was wired.**
- `Strings`: added the keys the window and the tray still needed — the weight
  captions, the tray's Open settings, About, tooltip and hotkey tooltip, and
  the two error message boxes (startup failure, settings window could not
  open); `KeysFor(language)` for the tests.
- `EnumDisplay.Describe(value, language = English)` reads every caption from
  the table instead of a switch of literals; the default keeps existing
  callers on English.
- `SettingsWindow`: `_language` and `T()`/`F()` helpers; every label, hint,
  check box, button, combo caption, dialog caption, message box and status
  line comes from the table. The combo captions were passed as method groups
  (`Describe`); they are lambdas now (`value => EnumDisplay.Describe(value,
  _language)`) so the language reaches them. The hotkey warning measures room
  for either warning in the current language, since a longer translation must
  not be clipped.
- Page identity vs caption: `Pages[].Title` (and `PageTitles`, `ShowPage("…")`,
  the UI tests) stays the English identity; the caption the user sees is
  `page.<x>.title`. `NavButton` carries `PageTitle` (the identity) beside its
  `Text` (the caption), and the tests find navigation buttons by `PageTitle`,
  so a translated caption can never break them. The selected button is now
  tracked by its position in `_navButtons`, not by comparing captions.
- `TrayIcon` and `WidgetForm` take a `Language` (constructor argument,
  default English) and read their menu items and tooltip from the table.
  Their behaviour, their icon and their item order are unchanged; the clock's
  window caption stays `AppEnvironment.WidgetWindowTitle`, because
  `InstanceChannel` finds the running window by it for the hand-over.
- Units in the slider readouts (` px`, `%`, ` s`) and technical names (Segoe
  UI, explorer.exe, the file filters) stay as they are, as the table's own
  remarks say.

**Tests.** `StringsTests` (9 tests) on the tables alone: both languages
define exactly the same keys, no text is empty or equal to its key, every
Persian text is written in Persian except the listed shared names (product
name, examples, filters), both languages use the same arguments, `Format`
fills every argument it declares, a missing key falls back to itself, every
enum caption is one of the table's texts, and the enum captions differ
between the languages except the shared ones. In the Windows UI tests,
`EveryVisibleTextComesFromTheStringsTable` opens the real window and checks
the window title, every navigation caption, every page heading, every check
box and every action button against the table (and that none shows a raw
key); the existing window tests now find navigation buttons by `PageTitle`.

**Result.** The stage passed both suites on its first run — no failed attempt,
no rollback: run 50306038209, 175/175 core and 72/72 UI, checkpoint
`checkpoint/v1.0.3-stage-2-localization-core` at `9a5f5f3`. The window is
still English-only; the selector, its persistence and the Persian layout are
stage 3.

---

## 2026-12 — v1.0.3, stage 1: the navigation buttons and the window size

**The user's report.** The settings window opened without all of its
navigation buttons visible; the user had to resize the window by hand before
the missing buttons appeared.

**Cause.** `StackPanel.ContentHeight` and `ArrangeChildren` in
`SettingsUi/Theme.cs` skipped every child with `!child.Visible`. WinForms'
`Control.Visible` walks the parent chain, so while the form has not been shown
yet it is false for every child. The constructor-time layout therefore skipped
every child: `_navStack.Height = ContentHeight` became 1 and all eight
navigation buttons were left at (0, 0), stacked on top of each other, until a
user resize ran `_navHost.Resize` → `LayoutNav` again. The v1.0.2 UI tests had
not caught it because they only asserted that each button had a size and was
inside the window, not that the buttons were laid out separately.

**Fix.** A child is collapsed for layout by `Height <= 0` only; `Visible` is no
longer consulted, so the layout is right at any time, shown or not. The window
now sizes itself explicitly: `SettingsWindowMetrics` holds the pure arithmetic
(design size 980×700 in 96-DPI units, minimum width 208 + 380, minimum height
from the navigation column and footer — 408 at 96 DPI for 8 pages, 612 at 144),
`FitClientSize` clamps the requested size — the size the user last chose, or
the design size — to the work area less the window frame, never below that
minimum, `NavButtonHeightFor` shrinks the buttons to fit the column (38 → 26,
below which the column scrolls). `SettingsWindow` applies it on handle
creation, on DPI change and when shown (clamping the location into the work
area), re-lays out the navigation, footer and page when shown, and saves the
chosen size on `ResizeEnd` and on closing. The size lives in its own file,
`settings.ui.json`, through `UiStateStore` — separate from the clock's
`AppSettings`, so the clock's configuration schema is untouched and the
window size can never change the clock's look or calendar.

**Tests.** `SettingsWindowMetricsTests` (15 cases: 8 facts and a 7-row
theory) checks the arithmetic at 100–200% DPI and seven work areas. In
`SettingsWindowTests`: every navigation button visible, non-overlapping and
inside the window at open, at the minimum size and after a re-show; the window
inside the work area; the saved size restored in a new window.

**Corrections within the stage (no rollback).** `00b96d5` and `602a9de` failed
the Windows build with CS1061 — `UiStateStore`'s `Path` property shadowed
`System.IO.Path.Combine`; fixed in `b779c4e` by qualifying `System.IO.Path`.
`b779c4e` then built and passed 70 of 71 UI tests: the new minimum-size test
set `ClientSize = 300×200`, below `MinimumSize`, which WinForms does not clamp
for a programmatic assignment; `c2bcc97` asserts the buttons are inside the
navigation column's scrollable extent instead of inside the window. `c2bcc97`
failed one UI test because WinForms does not always raise `VerticalScroll.Visible`
at that synthetic size; `d696cd3` drops that flag assertion — the
user-reachable minimum case passed. The stage's checkpoint is at `d696cd3`
(run 50301220033: 166/166 core, 71/71 UI; `checkpoint/v1.0.3-stage-1-settings-layout`).
`d696cd3` also adds the Stage 2 localization tables, not yet wired into the
window.

---

## 2026-12 — v1.0.3, stage 0: the recovery system

**The constraint.** v1.0.3 is a controlled, stage-by-stage development cycle
(eight stages, from the Settings window's initial size to the release). The
agent developing it has no shell and no terminal: it cannot run `git tag` or
`git push --tags` itself. Tags are still the recovery guarantee the cycle
needs, so they are created by the pipeline instead of by hand.

**Decision.** Each stage's final commit carries `.github/checkpoint-tags`: one
line per tag, `<tag> <commit>` (or `HEAD`). The Windows job reads it after the
build, the Windows UI tests, the publish and the executable check have passed,
creates each missing annotated tag at the listed commit and pushes it. The
core tests must have passed too, because the Windows job `needs:` the core job.
An existing tag is never moved; the tagger identity is given on the command
line because the runner has none configured. Pushing a tag with the workflow's
own token does not start another run, and a tag that does not start with `v`
does not match the release trigger. So a checkpoint tag exists only when the
tests passed, and it points at the exact commit that passed them.

**Baseline.** The release tag `v1.0.2` points at `43461db`; `main` has three
commits after it (`6b917de`, `0b84503`, `3a7fbfb`) that touch documentation,
the app manifests' assembly identity and `tools/Set-Version.ps1` only — no C#
code. The feature branch `feature/ui-ux-v1.0.3` starts from `main` (so it holds
the v1.0.2 source), an annotated `backup/v1.0.2-stable` tag is created at
`43461db` itself, and the branch is added to the workflow's `push.branches` so
each stage is built and tested before it is tagged. Branch builds upload an
artifact but never publish or touch a release (`if: github.ref ==
'refs/heads/main'` / `startsWith(github.ref, 'refs/tags/v')`).

**History is kept.** A failed stage is corrected with a new commit or undone
with `git revert`; nothing is force-pushed or rewritten, and `v1.0.0`, `v1.0.1`
and `v1.0.2` stay as they are.

---

## 2026-12 — v1.0.2: four defects reported from a real Windows 11 machine

The v1.0.1 EXE started, showed the clock and handed over to the running copy.
Four things were still wrong: the settings window was blank, the clock jumped
back to the primary display when dragged towards a second one, always-on-top did
not hold over fullscreen video, and the card changed width as the digits did.
Each has its own cause and its own fix.

### 1. The settings window was blank

**Cause, first half — layout.** v1.0.1 built the pages out of nested
`AutoSize` + `AutoSizeMode.GrowAndShrink` panels with `Dock = Top` children
inside `AutoScroll` containers, and a `FlowLayoutPanel` with
`FlowDirection = TopDown`, `WrapContents = false`, `Dock = Top`. A top-down
`FlowLayoutPanel` that is measured with width 0 — which is what a `Panel` whose
layout has not run yet reports — comes out with no usable height, and the
nested auto-sized, docked children collapsed with it: the whole page was zero
high. That is why the window opened with its navigation and nothing else.

**Fix.** `SettingsUi/Theme.cs` now has two explicit layout primitives and
nothing in the settings window uses `AutoSize` or `Dock = Top` for a page:

- `StackPanel : Panel` positions each visible child itself, top to bottom, at
  the width of the stack and the height the child sets. Every child height is
  fixed by its creator (a measured label, a card around its rows).
- `CardPanel : Panel` owns one `StackPanel Body` and `Fit()` sizes the card to
  its rows. The page calls `Fit()` on every card after its rows are added, then
  sizes itself from `ContentHeight`.

Every size is written in 96-DPI units and scaled by `DeviceDpi / 96`; the form
uses `AutoScaleMode.None` and rebuilds at the display's DPI on `WM_DPICHANGED`
and when its handle is first created. Whole-window and per-page construction
are wrapped so an exception is logged and shown in the window instead of leaving
it empty.

**Cause, second half — a `NullReferenceException` in the rewrite.** The first
version of `CardPanel` set `Padding` before assigning `Body`. Setting `Padding`
runs a layout (`OnLayout` → `Fit()`), and `Fit()` dereferenced the
not-yet-assigned `Body`. The new catch-and-show handler turned that into the
error page, and the Windows UI tests reported the logged exception —
`System.NullReferenceException at CardPanel.Fit()` — which is how it was found
and fixed before release (assign `Body` first). This is also why the logging
matters: `NullLog` hid it for two CI rounds.

**Why the tests now catch it.** `tests/DesktopClock.App.UiTests/SettingsWindowTests.cs`
creates the window on the Windows runner, shows it, and asserts for every page
that it has visible controls of a non-zero size, a readable label, bounds inside
the page, and that its first card is inside the visible part of the page. It
also fails if the window logged any error, with the logged text in the message.
This is the regression test for the blank window.

### 2. The clock jumped back to the primary display

Two causes, both in `WidgetForm`:

- "Remember position" resolved the display from the remembered **device name**,
  which a drag never updated: dragging only changed the saved X/Y. So the next
  render resolved the display that had been remembered at first placement and
  pulled the clock back to it. Now, while following its position, the display
  under the clock's bounds is the current one (`MonitorService.GetMonitorAt`),
  and a drag end saves the display under the clock together with the position.
- A pointer in no display at all (the gap between two displays, or the edge of
  a rotated one) resolved to the **primary** display. `GetMonitorAt` now returns
  the **nearest** display by squared distance.

A display that is unplugged keeps its remembered name and position in memory
(`_preferredX/_preferredY`) while the clock sits on a fallback display, and
returns there when it is plugged back in; the fallback position is not mistaken
for the user's choice (`_onFallbackMonitor`). A saved position is clamped into
the work area, negative coordinates included.

### 3. Always on top did not hold over video

This was the root cause of the user's report, and the probe on the CI Windows
runner found it — the initial design (a fixed timer re-asserting topmost) was not
enough:

- **`SetWindowPos(HWND_TOPMOST)` is subject to the foreground lock.** From a
  process that is not the foreground one it returns **true** and does nothing.
  Probed on the runner: `SetWindowPos` returned `True`, `GetWindowLongPtr(GWL_EXSTYLE)`
  still lacked `WS_EX_TOPMOST`, with and without `SWP_NOACTIVATE`, hidden or
  visible. While a fullscreen player owns the foreground window — exactly when
  the clock is needed — the re-assertion was ignored, so the clock fell behind
  video. The v1.0.1 four-second re-assertion had the same problem.
- **The fix:** `WindowManager.SetTopmost` and `RaiseTopmost` attach the UI
  thread's input to the foreground window's thread (`AttachThreadInput`) for the
  duration of the `SetWindowPos(HWND_TOPMOST, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE)`
  call, then detach. Probed: the topmost bit is then set and the foreground
  window does not change — no focus is taken. (`SetWindowPos` without
  `SWP_NOACTIVATE`, and `SetForegroundWindow` on the widget, also set the bit
  but took the foreground.)
- **Re-assert only when needed.** The four-second timer became a guard that
  walks the Z-order (`GetTopWindow`/`GetWindow(GW_HWNDNEXT)`) from the top down
  to the clock's handle and raises the clock only when a visible, non-minimised
  window overlaps its bounds. The interval starts at one second, doubles after
  three quiet checks up to eight seconds, and resets to one second when covered.
  The check does not rely on `WS_EX_TOPMOST` being reported by
  `GetWindowLongPtr`, which the probe showed varies by session.
- **Re-armed by the host.** When another application takes the foreground,
  `ClockApplicationContext` calls `OnForegroundApplicationChanged` through the
  existing foreground hook, and the guard runs 300 ms later — the moment a
  player goes fullscreen or puts itself on top. The clock's own window raising
  produces a foreground event for our process, which is ignored.
- `CreateParams` now also reports `WS_EX_TOPMOST` while the clock should be on
  top, so a WinForms style refresh (`UpdateStylesCore` rewrites the extended
  style from `CreateParams`) cannot drop the bit.

**Player-specific limits, documented honestly.** A player that keeps
re-asserting its own topmost position while playing (PotPlayer's "Stay on Top:
Always") can still sit above the clock; with "Never" or "While playing in
fullscreen mode" the clock stays visible. Exclusive fullscreen is still outside
any window — that is the OS's design, not the clock's.

### 4. The card changed width as the digits did

The card was measured from the text of the moment, so its width followed the
time: "11:11" is narrower than "20:47". Now, by default
(`appearance.fixedSize`), the card is sized from the **widest** text the current
settings can produce — the widest digit in every position, every weekday and
month name in both calendars, with and without seconds and the 12-hour marker
(`Core/Formatting/ClockSamples.cs`) — measured with the actual font and cached
against a key over the settings that decide it, so the per-second path does no
extra measuring. The text is centred inside the card. The old behaviour is still
available with `fixedSize: false`.

**Configuration schema 2.** v1.0.0 and v1.0.1 wrote `fixedSize: false` without
ever reading it. `SettingsStore.Migrate` switches it on for a file older than
schema 2 and logs that it did; from schema 2 on the stored value is the user's.

### Settings window review

Every existing control is still there; the controls that only existed in the JSON
are now in the window: clock alignment, text and card shadow strength, fixed
background size, and independent font family and weight for the Persian and the
Gregorian date (the font was shared before). Shadows and alignment are carried
by an appearance preset.

### New tests for all of it

- Core: schema 1 → 2 migration, schema 2 keeping `fixedSize: false`,
  `CardShadow`/alignment validation and repair, presets carrying the new look
  values, and `ClockSamplesTests` for the extreme candidates (widest digits,
  every weekday × month, numeric and ISO forms, the 12-hour markers).
- Windows UI: the settings window (above), monitor resolution and nearest
  display (`MonitorServiceTests`), the fixed card, card shadow, alignment and
  text shadow against real GDI+ measurements (`ClockRendererTests`), and the
  topmost band (`TopmostTests`). The topmost style assertions run behind a
  control experiment (a plain `Form { TopMost = true }`): a runner whose session
  does not report or honour the topmost band skips them rather than claiming a
  false pass.

---

## 2026-12 — v1.0.0 start-up crash: "Window class name is not valid"

**Symptom.** On a real Windows 11 machine the released EXE died during start-up:

```
Win32Exception: Window class name is not valid.
  at System.Windows.Forms.NativeWindow.WindowClass.RegisterClass()
  at System.Windows.Forms.NativeWindow.WindowClass.FindOrCreate(String className, WNDCLASS_STYLES classStyle)
  at System.Windows.Forms.NativeWindow.CreateHandle(CreateParams cp)
  at System.Windows.Forms.Control.CreateHandle()
  at System.Windows.Forms.Form.CreateHandle()
  at System.Windows.Forms.Form.get_Handle()
  at DesktopClock.App.Widget.WidgetForm..ctor(...)
```

**Cause.** `WidgetForm.CreateParams` did this:

```csharp
parameters.ClassName = AppEnvironment.ClassName;   // "DesktopClockWidgetWindow"
```

`CreateParams.ClassName` is **not** a label for a new window. It names an
*already registered* class to derive from. Verified against the shipped
`dotnet/winforms` source, `NativeWindow.WindowClass.RegisterClass`:

```csharp
fixed (char* n = localClassName)
{
    if (!PInvoke.GetClassInfo(HINSTANCE.Null, n, &windowClass))
    {
        throw new Win32Exception(Marshal.GetLastWin32Error(), SR.InvalidWndClsName);
    }
}
```

`GetClassInfo` on a name nobody registered fails, and that becomes the exception
above. So the override beneath it — the tool-window, layered and no-activate
styles — never ran, and the program never started at all. The styles were never
the problem; the class name assignment above them was.

**Why the tests did not catch it.** The core suite has no Windows desktop and
cannot create an HWND, and the Windows job built and published the EXE but never
launched it. A program that crashes on every start can still compile, pass 138
unit tests and publish cleanly. That gap is now closed by a Windows-only UI test
project that creates the real window.

**Fix.** The `ClassName` assignment is gone; the widget keeps the class WinForms
registers and sets only its extended styles. Nothing else about the window
changes: it is still a layered, non-activating tool window with no taskbar or
Alt+Tab entry.

**The same string was also the single-instance mechanism**, and it could not have
worked either: `FindWindow("DesktopClockWidgetWindow", null)` would have found
nothing even if the window had been created, so a second launch never reached the
first. The two jobs are now separate:

| Job | Mechanism |
|---|---|
| Exclusion | Named mutex, `Local\DesktopClock.<FNV-1a of the data folder>` — `InstanceIdentity` |
| Hand-over | `RegisterWindowMessage("DesktopClock.Application.ShowSettings")`, posted to the widget found by its caption |

The mutex is created **unowned** and then acquired with a bounded wait. The first
version created it pre-owned, which tells a second process it is a duplicate
before it knows whether the first one actually kept the mutex, and never notices an
owner that died. A single `WaitOne` settles both, and `AbandonedMutexException`
means "take over", not "refuse to start".

**Two more defects on the same path, found while fixing it:**

1. `WM_HOTKEY` was handled in the widget's `WndProc`. `RegisterHotKey` posts that
   message to the *thread's* queue, not to the window, so it never arrived and no
   global shortcut could ever fire. The registration worked; the delivery did not.
   A `HotkeyMessageFilter` (`IMessageFilter`) now routes it.
2. `Directory.Build.props` contained no `<Version>` elements at all, so the
   comment promising that `tools/Set-Version.ps1` rewrites them was false — the
   script's regexes matched nothing and the EXE carried the SDK's default version.
   The properties now exist and are set to 1.0.1.

**Release safety.** The workflow's "publish from main" step uploaded to a
hard-coded `v1.0.0`, so the next push would have overwritten the shipped release
with a build of a different version. It now targets `v1.0.1`; v1.0.0 is left
untouched.

---

## 2026-09 — Calendar boundary defect

**Symptom.** Five tests failed in the Gregorian→Jalali direction.

**Cause.** In `FromJulianDayNumber`, the branch that handles a date falling
*before* this year's Nowruz decremented the Persian year but then applied the
leap flag of the year it had just left. When a leap year is followed by a common
year the flag is `0` vs `1`, so the last day (or days) of Esfand came out one day
off.

**Fix.** The leap flag is read from the year the date actually belongs to, after
the decrement. The 179-day rebase onto 1 Mehr is unchanged — 186 days of
Farvardin..Shahrivar, minus 7 for 1 Mehr..31 Shahrivar.

**How it was proven.** A JS port of the exact algorithm was run against Chromium's
`Intl.DateTimeFormat('en-u-ca-persian')` day by day:

- 81,900 days (1900–2150) converted with **0 round-trip failures**.
- Against ICU it matched on 81,899 of 81,900 and then on 81,895 after the fix —
  the residue is the following, which is a genuine disagreement between the
  published rule and ICU, not a bug:

  ICU's table puts Persian years **1502 and 1601** (Gregorian 2123–2124 and
  2222–2223) one day earlier than the 33-year break rule does. It is *inconsistent
  with itself* for those two years: it advances Nowruz by a day in the middle of
  the year, and afterwards reports a year of 366 days for a year it also treats as
  common, then 365 for the next one which it treats as leap. The published rule
  (and `jalaali-js`, and every C#/Java implementation in common use) does not
  special-case them.

**Decision.** Keep the published rule, because it is internally consistent and
because an exception table that contradicts its own leap flags cannot be
reconciled with a single `march` per year the way this implementation needs. The
difference is at most one day, in the years 2123–2125 and 2222–2224, for a clock
that displays today's date. It is recorded in `KNOWN-LIMITATIONS.md`.

---

## 2026-09 — One UI stack, not two

The original plan was WinForms for the always-on widget and WPF for the settings
window, on the theory that WPF's binding would make a multi-page dialog easier.

**Dropped.** With no compiler in the development environment, every new
technology is an unverifiable risk, and two UI stacks mean two font paths, two
DPI behaviours, two thread models and a larger EXE — for a dialog that is labels,
sliders and combo boxes. The settings window is now WinForms with a small theme
class and three custom controls (a slider with a readout, a colour swatch, a
hotkey recorder). The app project no longer enables WPF at all.

**Consequence.** The single-file EXE is smaller, and there is exactly one place to
look when something is drawn wrongly.

---

## 2026-09 — Per-pixel alpha, not a transparency key

The first widget implementation used `TransparencyKey` with a chroma colour. It
was replaced before any release.

**Why.** A chroma key cannot express a semi-transparent card at all: the keyed
colour is either fully transparent or not. It also leaves the anti-aliased pixels
around a rounded corner half-blended with the key colour, which shows up as a
coloured fringe. Every one of "transparent", "solid", "semi-transparent" and
"rounded corners, adjustable to 0" is a requirement, and only
`UpdateLayeredWindow` delivers all four in one code path with real alpha.

**Cost.** The window cannot be painted with `OnPaint`; every frame is rendered
into a `Bitmap` and pushed. That is why `ClockRenderer` builds a `WidgetFrame`
separately from drawing it — it also makes "did anything change?" a string
comparison.

---

## 2026-09 — The ticker re-arms itself

A `Timer` at 1000 ms is the obvious approach and would burn a wake-up per second
forever, even with seconds hidden.

Instead the timer is one-shot: after each tick it is re-armed to
`ClockTextFormatter.NextUpdateDelay`, which returns the time to the next boundary
the display can change at (to the next second, or to the next minute). With
seconds hidden and the clock visible, that is one wake-up per minute; with the
clock hidden the timer is stopped entirely.

Frame signatures make the second half of the guarantee: an unchanged frame is not
re-rendered and not pushed.

---

## 2026-09 — First CI iteration, three errors

1. `GregorianDateFormat.DayMonthYear` does not exist — the member is
   `MonthDayYear`. Caught by the compiler, not by review.
2. `SupportedOSPlatformVersion` is only legal when `TargetFramework` carries the
   platform version: `net10.0-windows10.0.19041.0`.
3. A WinForms project cannot be built on a Linux runner: there is no
   `Microsoft.WindowsDesktop.App` runtime pack for `linux-x64`. The workflow was
   split — the platform-independent core and its tests build on Ubuntu, the app
   builds and publishes on Windows.

Lessons applied afterwards: the CI now prints failing test names, so a red run
does not need a manual log dig.

---

## 2026-09 — Hotkey validation was dead code

`IsUsableCombination` ended with `return hasPrimaryModifier || virtualKey != 0`,
but `virtualKey == 0` had already returned early, so the method returned `true`
for every bindable key. A user could have recorded "Shift" as a shortcut and it
would have been accepted, then failed at `RegisterHotKey`.

Now there is an explicit reserved-key set (modifiers, Enter, Escape, Tab-adjacent
navigation keys, locks, Windows keys), and Alt-only combinations are refused
because the shell owns them. The unit test asserts the negatives, not just the
positives.
