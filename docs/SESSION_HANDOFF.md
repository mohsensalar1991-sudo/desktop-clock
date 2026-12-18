# Session handoff

Read this first when resuming work.

## Where things stand

Version 1.0.1 is the shipped version: v1.0.0 crashed on start-up and was replaced.

- Core: 152 unit tests on the Linux runner.
- Windows UI: 19 tests on the `windows-latest` runner — they create a real window,
  which is the only thing that can catch a start-up crash.
- Release: **v1.0.1** with `DesktopClock.exe` attached:
  https://github.com/mohsensalar1991-sudo/desktop-clock/releases/tag/v1.0.1
- v1.0.0 is kept, untouched, for the record. Do not point users at it.

## What to do next

1. **Copy the EXE to a Windows 11 machine and run the manual checklist**
   (`docs/TEST_REPORT.md` §6). Item 1 is the start-up that v1.0.0 failed; items
   2–3 are the single-instance hand-over.
2. Record the measured idle RAM/CPU and start-up time in `TEST_REPORT.md` §4
   (currently labelled unmeasured on purpose).
3. For a new version: `tools/Set-Version.ps1 -Version x.y.z`, and change
   `RELEASE_TAG` in `.github/workflows/build.yml`. The workflow publishes from
   `main` to that tag; it no longer has a hard-coded version in two places.

## Things that will bite you if you do not know them

- **`CreateParams.ClassName` must stay unset.** It names an already-registered
  class to derive from, not a label for your window; any invented string throws
  `Win32Exception: Window class name is not valid` inside `CreateHandle`, which is
  a start-up crash. This is what shipped in v1.0.0.
- **No test in `DesktopClock.Tests` can catch a windowing bug.** It targets
  `net10.0` and has no Windows desktop. Anything touching an HWND belongs in
  `tests/DesktopClock.App.UiTests`, which runs only on the Windows runner.
- **`WM_HOTKEY` does not arrive at the form's `WndProc`.** `RegisterHotKey` posts
  to the thread queue; `HotkeyMessageFilter` is what routes it. Do not move that
  handling back into `WndProc`.
- **The app project cannot build on Linux.** Do not move `DesktopClock.App` into
  the Ubuntu job; use the Windows job.
- **`JalaliCalendar.FromJulianDayNumber`'s else-branch is load-bearing.** The leap
  flag must be read from the *decremented* year. Two attempts to "fix" the
  boundary made it worse; the third, correct fix is described in the log. Before
  touching it, run the Esfand theory test in `CoreHelperTests`.
- **The widget paints through `UpdateLayeredWindow`, not `OnPaint`.** If you add
  a visual, add it to `ClockRenderer.Paint` and make sure the new value is in
  `WidgetFrame.Signature`, or it will not repaint when it changes.
- **Settings edits go through a clone.** `SettingsWindow` owns `_edit`; the live
  object `_live` is only touched by Apply. Do not let a control write to `_live`
  directly or Cancel will stop working.
- **Do not add dependencies.** The whole point of this project is a small native
  EXE. There are no NuGet references outside the test projects.

## File map, by what you would change

| To change… | Go to |
|---|---|
| Time or date text | `Core/Formatting/ClockTextFormatter.cs` (+ its tests) |
| A date format option | `Core/Formatting/EnumDisplay.cs` and the formatter |
| The look of the widget | `App/Rendering/ClockRenderer.cs` |
| Transparency, rounded card | `App/Rendering/LayeredWindow.cs`, `ClockRenderer.Build` |
| Drawing it on GDI+ | `App/Rendering/ClockRenderer.Paint` |
| Window styles, topmost, click-through | `App/Native/WindowManager.cs` |
| Window creation, extended styles | `App/Widget/WidgetForm.CreateParams` |
| Monitor identity or placement | `App/Native/MonitorService.cs`, `Widget/WidgetForm.cs` |
| Single instance, hand-over | `Core/Settings/InstanceIdentity.cs`, `App/Services/SingleInstanceGuard.cs`, `InstanceChannel.cs` |
| A settings page | `App/SettingsUi/SettingsWindow.cs` |
| Settings model / defaults | `Core/Settings/AppSettings.cs`, `DefaultSettings.cs` |
| Validation rules | `Core/Settings/SettingsValidator.cs` |
| Tray behaviour | `App/Services/TrayIcon.cs` |
| Hotkeys | `App/Native/HotkeyManager.cs`, `HotkeyMessageFilter.cs`, `Core/Input/HotkeyText.cs` |
| Auto-hide | `App/Services/ForegroundWatcher.cs`, `ClockApplicationContext.cs` |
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
