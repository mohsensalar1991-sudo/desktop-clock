# Development log

Newest entries first. Each entry records a decision that was not obvious, or a
defect and its cause.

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
