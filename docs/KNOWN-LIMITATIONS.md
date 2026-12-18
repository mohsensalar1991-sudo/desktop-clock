# Known limitations

Everything below is a real constraint, verified by reading the platform
documentation or by the design of the code. Nothing here is a guess, and nothing
in the application claims otherwise.

---

## 1. Exclusive fullscreen video cannot be covered

**What happens.** When a video player or game renders in *exclusive* fullscreen
(DirectX exclusive mode), Windows hands the display output to that application
and bypasses the desktop compositor. No window — this clock included, nor any
other program's — can appear on top of it.

**What does work.** Borderless / windowed fullscreen, which is what the following
actually use:

- browsers (Netflix, YouTube, any web player) — overwhelmingly borderless
- VLC, by default
- mpv, by default
- PotPlayer, by default
- Media Player Classic
- Windows' own Films & TV

In these modes the video is an ordinary window covering the screen, so a topmost
window stays visible. The "Keep the clock above fullscreen video" option (on by
default) watches the Z-order and re-asserts the topmost band, without taking
focus, whenever a visible window is in front of the clock and overlaps it. Since
v1.0.2 the check is driven by the Z-order rather than a fixed timer: it runs at
once when another application takes the foreground (which is when a player goes
fullscreen or promotes itself), resets to one second when the clock is covered,
and backs off to eight seconds while nothing covers it.

**The foreground lock.** `SetWindowPos` to the top of the topmost band is subject
to the foreground lock: from a process that is not the foreground one it returns
true and does nothing (probed on the Windows runner, with and without
`SWP_NOACTIVATE`). While a fullscreen player owns the foreground window this is
exactly the situation, which is why the v1.0.1 timer re-assertion was ignored.
Since v1.0.2 the call attaches to the foreground window's thread for its
duration (`AttachThreadInput`) and detaches at once; probed, the topmost bit is
then set and the foreground window does not change. Focus is not taken.

**A player that keeps re-asserting its own topmost position.** A player with a
"Stay on Top: Always" option re-inserts itself at the top of the topmost band
continuously, so it can sit above the clock during playback whatever the clock
does. PotPlayer, for example, cycles its stay-on-top mode with Ctrl+T (Always /
While playing in fullscreen mode / Never); with "Never" or with "While playing
in fullscreen mode" the clock stays visible, because the player is then not
competing for the top of the band. This is a player setting, not something the
clock can win without fighting it in a loop, and it is documented rather than
hidden.

**The supported alternative for exclusive mode.** Turn on *Behaviour → Hide the
clock while these applications are in front* and add the player's process name
(`vlc`, `mpv`, `PotPlayerMini64`, …). The clock hides while that program is
active and returns when you switch away. This is the behaviour most people
actually want: no clock over the film, clock back afterwards.

**Why not a driver or an overlay.** Covering exclusive fullscreen requires a
display filter driver or an injection into the other process. Both need kernel
privileges or code injection, both are actively blocked by anti-cheat systems and
Windows Defender, and both are far outside what a clock should do.

---

## 2. Font weight granularity

GDI+ exposes **Regular** and **Bold** only. Weights of 600 and above render bold;
below 600 renders regular. A weight of 300 and 400 look identical on screen, as do
700 and 800.

The exact weight *is* stored in the configuration, so a future DirectWrite
renderer can honour it without a migration. Not implemented now because it would
mean rewriting text rendering with `IDWriteTextLayout`, which is a large amount of
unmanaged interop for a difference visible only at large sizes.

---

## 3. Persian text shaping

The Persian line is drawn with GDI+ `DrawString` and right-to-left layout
(`StringFormatFlags.DirectionRightToLeft`). For the strings this program produces
— weekday names, month names, digits and separators — GDI+ shapes correctly and
produces the expected letter joining.

Limitation: GDI+ does not perform the full Unicode bidi algorithm with
contextual reordering for mixed-direction strings. If you combine Persian text
with Latin text *on the same line* (for example by importing a settings file with
a custom separator containing Latin letters), the ordering of the Latin fragment
may not be what you expect. The default formats never do this.

---

## 4. Clock updates follow the Windows clock, with up to 1 second of lag

The widget re-reads `DateTime.Now` on its own timer rather than listening for
system time changes. If the user changes the Windows clock, changes time zone, or
the machine resumes from sleep across a DST boundary, the new time appears at the
next scheduled repaint — within one second when seconds are shown, and within one
minute when they are hidden.

Deliberately not "fixed": a sub-second repaint or a time-change listener would
break the zero-CPU idle guarantee for a discrepancy no clock user can perceive.

---

## 4a. Two Persian years differ from the browser's calendar by one day

This implementation follows the published Borkowski / Jalaali 33-year break rule
exactly. It was compared day by day against Chromium's `Intl.DateTimeFormat`
with the `persian` calendar (the ICU data every browser uses) across the whole
supported range:

- 81,899 of 81,900 days from 1900 to 2150 agree.
- The round trip through this implementation fails on 0 days.
- Against ICU there are exactly two disagreements: the Persian year **1503**
  (Gregorian 2124-03-20 to 2125-03-19) and the Persian year **1602**
  (Gregorian 2223-03-21 to 2224-03-20), where the two differ by one day from
  the start of that year until the following Nowruz.

For those two years ICU contradicts *itself*: its own table moves Nowruz by a day
in the middle of the year and then reports a year of 366 days for a year whose
own leap flag it treats as common (and 365 for the next, whose flag it treats as
leap). Because this implementation needs exactly one Nowruz day per year
(`docs/ARCHITECTURE.md` §9), it follows the rule for every year.

**How you would see it:** only if the clock's date were in that one Persian year
in the 22nd or 23rd century. For every other date in the supported range the
Persian line is identical to what a browser shows.

---

## 5. No code signing certificate

The EXE is not signed with a commercial certificate, so Windows SmartScreen shows
"Windows protected your PC" on first run and may warn again after an update.
**More info → Run anyway** proceeds.

Fixing this requires an EV code-signing certificate (a paid purchase and an
identity check with the certificate authority), which cannot be done from the
build environment. The build is fully reproducible from source for anyone who
wants to build it themselves and sign it with their own certificate.

---

## 6. Settings are per Windows user and per installation folder

Configuration lives in `%LOCALAPPDATA%\DesktopClock`, so it is not shared between
Windows accounts. Two installations in different folders (or one installed and
one portable) each keep their own settings, and each runs one instance — two
clocks can appear on the same screen if both are started.

The single-instance key is derived from that folder (`InstanceIdentity`), and the
mutex lives in the `Local\` namespace, so the separation is enforced twice: by the
name itself and by the Windows session.

This is intentional: it lets a portable copy on removable media coexist with an
installed copy without either one overwriting the other's setup. It is not a
bug, but it is a way to confuse yourself, so it is documented.

---

## 7. Startup registration is unavailable in portable mode

Portable mode deliberately writes nothing to the registry, so *Startup → Start
Desktop Clock when I sign in* is disabled there. Use a shortcut in
`shell:startup` instead. The reasoning: a portable program that registers itself
to start automatically on a machine it merely visited would be bad behaviour.

---

## 8. The clock is never truly invisible, by design

- Window opacity cannot be set below 20%.
- With a transparent background and no border, the *text* is still drawn.

This prevents the state "the clock is running but I can see nothing and cannot
click anything", which would otherwise require the tray icon (or a hotkey you may
not remember) to escape. If you want the clock gone, **Hide** it: hiding also
stops all timer activity.

---

## 9. Monitors are identified by device name

The remembered display is stored as `\\.\DISPLAY2`. Windows assigns these names by
adapter and port, so they are stable across reboots and disconnects — but they
*can* change if you:

- move a monitor to a different port on the graphics card,
- change which GPU a monitor is connected to,
- swap the primary display.

When the saved name is gone, the clock falls back to the monitor containing the
saved position's centre (then to any monitor intersecting the saved rectangle),
and finally to the primary display, and **keeps the saved name and position** so
it returns correctly if that display comes back. While dragging, and when the
clock is following its own position, a pointer that is in no display at all goes
to the nearest display rather than to the primary. If you genuinely change ports,
just drag the clock where you want it once; the new position and display are
saved when the drag ends.

---

## 10. Multiple monitors with different DPI: one frame rebuild per crossing

Dragging the clock from a 100% display to a 150% display rebuilds the frame at the
new scale. This is correct and necessary, but it means that while you drag across
the boundary there is one frame where the clock is drawn at the old size before
the rebuild completes. It is not visible in normal use (the rebuild happens in the
same mouse-move message) but is noted for completeness.

The settings window is laid out in 96-DPI units scaled to `DeviceDpi`, and
rebuilds its whole layout when it moves to a display with another DPI, so it is
usable at 100%, 125%, 150% and 200%. The combined case — the settings window
open on a 150% display while the clock sits on a 200% display — is on the manual
checklist, because the CI runner has a single display at 100%.

---

## 11. No auto dark/light switching

The brief listed "automatic dark/light appearance" as an *optional* feature to
evaluate. It is not implemented. Reasoning: the clock sits over arbitrary desktop
or video content, not over a themed window, so "the Windows theme" is not the
right signal for what is legible behind it. The three built-in presets plus the
Cinema text style (dark outline on light glyphs) cover the real cases better than
a theme switch would. It remains a reasonable future addition and is on the
roadmap as a preset feature rather than a theme follower.

---

## 12. Verified where?

See `docs/TEST_REPORT.md` for exactly which of these were tested and which were
read from documentation.

Since v1.0.1 there are two test suites with different reach:

- `tests/DesktopClock.Tests` runs anywhere. It covers the calendar and settings
  logic (166 tests), but it has no Windows desktop and cannot create a window.
- `tests/DesktopClock.App.UiTests` runs on the Windows CI runner only (51 tests).
  It creates the real widget window, reads its extended styles back, exercises the
  mutex and the hand-over message, and since v1.0.2 it also builds and shows
  every settings page, measures the fixed card with real GDI+ text, resolves
  monitors from synthetic sets, and checks the topmost band against a covering
  window and a player while another process owns the foreground. **This is the
  suite that would have caught the v1.0.0 start-up crash**, and it is why the
  crash cannot silently return.

The topmost style assertions in that suite sit behind a control experiment (a
plain `Form { TopMost = true }`): a runner whose session does not report or
honour the topmost band skips them rather than claiming a false pass. The CI
runner reported and honoured it, and all of them ran and passed.

What even the Windows runner does not prove, because it is a virtual machine with
no second monitor, no video player and no interactive user:

- multi-monitor dragging, disconnection and DPI transitions with real displays
- behaviour over fullscreen video in a real player (and player-specific
  stay-on-top modes)
- tray-icon interaction and hotkey conflicts with real applications
- the settings window at 125/150/200% on a real display and text scaling
- start-with-Windows registration surviving a real sign-out
- idle memory, CPU and start-up latency under real conditions

Those remain the manual checklist's job, and no claim in these documents upgrades
them past what was actually executed.
