# Session handoff

Read this first when resuming work.

## Where things stand

Version 1 is implemented, verified and published:
`https://github.com/mohsensalar1991-sudo/desktop-clock`.

- Core: 138 unit tests, all passing (Linux runner).
- App: builds on the Windows runner with 0 errors; publishes the single-file EXE.
- Release: **v1.0.0** with `DesktopClock.exe` (55,658,244 bytes) attached:
  https://github.com/mohsensalar1991-sudo/desktop-clock/releases/tag/v1.0.0

Nothing is left half-written.

## What to do next

1. **Copy the EXE to a Windows 11 machine and run the manual checklist**
   (`docs/TEST_REPORT.md` §6) — 30 items. That is the only verification left.
2. Record the measured idle RAM/CPU and start-up time in `TEST_REPORT.md` §4
   (currently labelled unmeasured on purpose).
3. For a new version: bump `Directory.Build.props` (or `tools/Set-Version.ps1`),
   push to `main`. The workflow re-uploads the EXE to the v1.0.0 release; change
   the version in `.github/workflows/build.yml` if you want a new tag.

## Things that will bite you if you do not know them

- **The development environment has no Windows desktop.** Nothing that needs a
  message loop can be executed here. Every claim about runtime behaviour is
  documented, not observed; `docs/TEST_REPORT.md` tags each one. Do not upgrade a
  tag without actually running it on Windows.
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
  EXE. There are no NuGet references outside the test project.

## File map, by what you would change

| To change… | Go to |
|---|---|
| Time or date text | `Core/Formatting/ClockTextFormatter.cs` (+ its tests) |
| A date format option | `Core/Formatting/EnumDisplay.cs` and the formatter |
| The look of the widget | `App/Rendering/ClockRenderer.cs` |
| Transparency, rounded card | `App/Rendering/LayeredWindow.cs`, `ClockRenderer.Build` |
| Drawing it on GDI+ | `App/Rendering/ClockRenderer.Paint` |
| Window styles, topmost, click-through | `App/Native/WindowManager.cs` |
| Monitor identity or placement | `App/Native/MonitorService.cs`, `Widget/WidgetForm.cs` |
| A settings page | `App/SettingsUi/SettingsWindow.cs` |
| Settings model / defaults | `Core/Settings/AppSettings.cs`, `DefaultSettings.cs` |
| Validation rules | `Core/Settings/SettingsValidator.cs` |
| Tray behaviour | `App/Services/TrayIcon.cs` |
| Hotkeys | `App/Native/HotkeyManager.cs`, `Core/Input/HotkeyText.cs` |
| Auto-hide | `App/Services/ForegroundWatcher.cs`, `ClockApplicationContext.cs` |
| Startup registration | `App/Services/AppEnvironment.cs` |
| Build or publish | `tools/*.ps1`, `.github/workflows/build.yml` |

## Build and verify

```powershell
dotnet build DesktopClock.sln -c Release          # needs Windows for the app
dotnet test tests/DesktopClock.Tests -c Release   # runs anywhere
powershell -File tools/Publish.ps1                # needs Windows
```

CI does all three; pushing to `main` is the fastest way to get a real compile and
a real test run.
