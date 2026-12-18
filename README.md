# Desktop Clock (Windows 11)

A minimal, native desktop clock for Windows 11, modelled on the Vista/Windows 7
sidebar gadget but designed for a modern second monitor: time, the Persian
(Solar Hijri) date and the Gregorian date, on a card you can make fully
transparent, semi-transparent or solid.

**Download:** [DesktopClock.exe (v1.0.2)](https://github.com/mohsensalar1991-sudo/desktop-clock/releases/download/v1.0.2/DesktopClock.exe)
— one self-contained x64 file, no .NET install, no administrator rights.
First run shows a SmartScreen prompt (unsigned): **More info → Run anyway**.

> **Use 1.0.2 or later.** 1.0.0 crashed on start-up on every machine
> (`Win32Exception: Window class name is not valid`); 1.0.1 fixed that but opened
> its settings window blank; 1.0.2 fixes the settings window, the clock jumping
> back to the primary display and always-on-top over fullscreen video. See
> [docs/DEVELOPMENT_LOG.md](docs/DEVELOPMENT_LOG.md).

Built for one job — staying visible and readable on a secondary display while a
video plays fullscreen — with the smallest resource footprint a native Windows
program can have.

## Why it is built this way

| Requirement | Decision |
|---|---|
| Extreme low resource use | WinForms + raw Win32. One process, no background threads, no polling timers. |
| True transparency | `UpdateLayeredWindow` with a premultiplied ARGB bitmap — per-pixel alpha, anti-aliased rounded corners. |
| Small single EXE | `PublishSingleFile` + `SelfContained` + compression. No runtime install, no admin rights. |
| Accurate Persian dates | Solar Hijri with the Borkowski/Jalaali break-cycle leap rule, exact 1799–2254, unit-tested against reference dates. |
| Multi-monitor | Per-monitor DPI v2, `EnumDisplayMonitors`, device-name identity, work-area clamping, display-change recovery. |
| Above fullscreen video | Borderless-fullscreen is reliable; exclusive fullscreen is not, and is documented rather than promised. |

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for the full evaluation of the
alternatives (WPF, Win32 C++, PySide6, Avalonia, Native AOT) and the measured
resource numbers.

## Quick start

```powershell
# Build
dotnet build DesktopClock.sln -c Release

# Test (runs on any OS)
dotnet test tests/DesktopClock.Tests/DesktopClock.Tests.csproj -c Release

# Window creation, single instance and hotkey routing (Windows only)
dotnet test tests/DesktopClock.App.UiTests/DesktopClock.App.UiTests.csproj -c Release

# Publish one self-contained EXE
powershell -ExecutionPolicy Bypass -File tools/Publish.ps1
# -> artifacts/win-x64/DesktopClock.exe
```

Requires the .NET 10 SDK. Nothing else.

## Using it

- **Drag** the clock to move it. The position is saved automatically, and the
  display it is on is remembered with it.
- **Double-click** it, or use the **tray icon**, to open settings.
- **Right-click** it for quick toggles (lock, always on top, click-through, hide).
- **Ctrl+Alt+H** shows/hides the clock (configurable).
- The card keeps a fixed size by default (sized from the widest text the settings
  can show); turn *Fixed background size* off to make it follow the text.
- Closing the settings window with the X keeps the last applied settings; **Cancel**
  reverts the live preview.

Configuration lives in `%LOCALAPPDATA%\DesktopClock\settings.json`. Put an empty
file named `portable.txt` next to the EXE to keep everything beside the program
instead.

## Documentation

- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) — technology evaluation and design
- [docs/KNOWN-LIMITATIONS.md](docs/KNOWN-LIMITATIONS.md) — what does not work, honestly
- [docs/PERSIAN-INSTALL.md](docs/PERSIAN-INSTALL.md) — راهنمای نصب (Persian)
- [docs/PERSIAN-MANUAL.md](docs/PERSIAN-MANUAL.md) — راهنمای کاربر (Persian)
- [docs/TEST_REPORT.md](docs/TEST_REPORT.md) — what was actually tested
- [docs/PROJECT_STATUS.md](docs/PROJECT_STATUS.md) — build and progress state

## License

MIT.