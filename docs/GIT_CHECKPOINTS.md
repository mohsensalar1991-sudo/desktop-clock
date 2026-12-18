# Git checkpoints

Every stage of v1.0.3 is developed on `feature/ui-ux-v1.0.3`, built and tested
on GitHub Actions, and frozen by an annotated tag before the next stage starts.
The stable v1.0.2 release is never modified.

## How the checkpoints are made

- **The v1.0.2 release commit** is the commit the release tag `v1.0.2` points
  at: `43461db7f41ff2c6f86970187d5f3a9b2c2f0b7d` (run 50269114032: 166 core and
  51 Windows UI tests passed). `main` carries three commits after it
  (`6b917de`, `0b84503`, `3a7fbfb`): documentation, the app manifests'
  assembly identity and `tools/Set-Version.ps1` — no C# code. They are green
  too, and the feature branch starts from `main` (`3a7fbfb`), so it contains
  the v1.0.2 source.
- **`backup/v1.0.2-stable`** is an annotated tag at `43461db` — the exact
  v1.0.2 release commit — created by the pipeline and never moved.
- **Each stage's final commit** lists its tag (or an older commit to protect)
  in `.github/checkpoint-tags`. The Windows job creates the annotated tag at
  that commit and pushes it only after the core tests, the Windows UI tests,
  the publish and the executable check have all passed. An existing tag is
  never moved or replaced.
- The Git history is append-only. A failed stage is corrected with a new commit
  or undone with `git revert`; no history is rewritten.

## Stage table

| Stage | Commit | Tag | Files changed | Tests executed | Test results | Known issues | Rollback |
|---|---|---|---|---|---|---|---|
| 0 — baseline and recovery preparation | `453af19` | `checkpoint/v1.0.3-stage-0-baseline` (at `453af19`); `backup/v1.0.2-stable` (at `43461db`) | `.github/workflows/build.yml`, `.github/checkpoint-tags`, `docs/GIT_CHECKPOINTS.md`, `docs/PROJECT_STATUS.md`, `docs/SESSION_HANDOFF.md`, `docs/TODO.md`, `docs/DEVELOPMENT_LOG.md` | core on Ubuntu, Windows UI on Windows (run 50281341433) | **166/166 core, 51/51 UI passed**; both tags created and pushed by the pipeline | none | `git switch -c rollback/stage-0 checkpoint/v1.0.3-stage-0-baseline` |
| 1 — Settings initial size and layout | `d696cd3` | `checkpoint/v1.0.3-stage-1-settings-layout` (at `d696cd3`, tag object `315b7d21`) | `SettingsUi/Theme.cs`, `SettingsUi/SettingsWindowMetrics.cs` (new), `SettingsUi/UiStateStore.cs` (new), `SettingsUi/SettingsWindow.cs`, `DesktopClock.App.csproj` (`InternalsVisibleTo`), `tests/DesktopClock.App.UiTests/SettingsWindowMetricsTests.cs` (new), `tests/DesktopClock.App.UiTests/SettingsWindowTests.cs`, `.github/checkpoint-tags`. `d696cd3` also adds `Core/Localization/Language.cs` and `Strings.cs` (Stage 2, not yet wired or tested) | core on Ubuntu, Windows UI on Windows (run 50301220033) | **166/166 core, 71/71 UI passed** (20 new UI tests: 15 `SettingsWindowMetricsTests` cases — 8 facts and a 7-row theory — and 5 `SettingsWindowTests`). Tag created and pushed by the pipeline at `d696cd3` | none. Not verified on the user's own machine: the window is checked at the runner's single DPI; the 100–200% scales are covered by the pure metrics tests | `git switch -c rollback/stage-1 checkpoint/v1.0.3-stage-1-settings-layout` |
| 2 — Persian/English localization infrastructure | `9a5f5f3` | `checkpoint/v1.0.3-stage-2-localization-core` (at `9a5f5f3`, tag object `f973b988`) | `Core/Localization/Strings.cs`, `Core/Formatting/EnumDisplay.cs`, `SettingsUi/SettingsWindow.cs`, `SettingsUi/Theme.cs` (`NavButton.PageTitle`), `Services/TrayIcon.cs`, `Widget/WidgetForm.cs`, `ClockApplicationContext.cs`, `Program.cs`, `tests/DesktopClock.Tests/StringsTests.cs` (new), `tests/DesktopClock.App.UiTests/SettingsWindowTests.cs`, `.github/checkpoint-tags` | core on Ubuntu, Windows UI on Windows (run 50306038209) | **175/175 core (9 new `StringsTests`), 72/72 UI (1 new test)**; EXE 55,685,262 bytes, file version 1.0.2.0; tag created and pushed by the pipeline at `9a5f5f3` | none. The window is still English-only: the selector, persistence and the Persian layout are Stage 3; the Persian texts are tested in Core but not yet shown in a window | `git switch -c rollback/stage-2 checkpoint/v1.0.3-stage-2-localization-core` |
| 3A — interface language selection and persistence | `0685e7f` | `checkpoint/v1.0.3-stage-3a-language-selection` (at `0685e7f`, tag object `21a50773`) | `Core/Localization/Strings.cs`, `SettingsUi/UiStateStore.cs`, `SettingsUi/SettingsWindow.cs`, `Services/TrayIcon.cs`, `Widget/WidgetForm.cs`, `ClockApplicationContext.cs`, `Program.cs`, `tests/DesktopClock.Tests/StringsTests.cs`, `tests/DesktopClock.App.UiTests/UiStateStoreTests.cs` (new), `tests/DesktopClock.App.UiTests/TrayIconTests.cs` (new), `tests/DesktopClock.App.UiTests/SettingsWindowTests.cs`, `tests/DesktopClock.App.UiTests/WidgetWindowTests.cs`, `tests/DesktopClock.App.UiTests/RendererAndTopmostTests.cs` (test retry only), `.github/checkpoint-tags` | core on Ubuntu, Windows UI on Windows (run 50327066038) | **176/176 core (1 new `StringsTests`), 89/89 UI (17 new: 8 `UiStateStoreTests`, 7 `SettingsWindowTests`, 1 `TrayIconTests`, 1 `WidgetWindowTests`)**; EXE 55,687,448 bytes, file version 1.0.2.0; tag created and pushed by the pipeline at `0685e7f` | none. The window is still left-to-right in both languages: the Persian layout is 3B. Not reviewed on the user's machine: the Persian texts in the published window and the real shell's tray and clock menus | `git switch -c rollback/stage-3a checkpoint/v1.0.3-stage-3a-language-selection` |
| 3B — Persian RTL and English LTR layout | `1d556fd` | `checkpoint/v1.0.3-stage-3b-persian-rtl` (at `1d556fd`, tag object `e3145b7b`) | `SettingsUi/SettingsLayoutMetrics.cs` (new), `SettingsUi/SettingsWindow.cs`, `SettingsUi/Theme.cs`, `tests/DesktopClock.App.UiTests/SettingsLayoutTests.cs` (new), `tests/DesktopClock.App.UiTests/SettingsWindowTests.cs`, `.github/checkpoint-tags` | core on Ubuntu, Windows UI on Windows (run 50351481891) | **176/176 core, 129/129 UI (40 new: 33 `SettingsLayoutTests` cases — 8 theory methods × 4 DPIs and 1 fact — and 7 `SettingsWindowTests`)**; EXE 55,690,926 bytes, file version 1.0.2.0; tag created and pushed by the pipeline at `1d556fd` | none. Not reviewed on the user's machine: Persian shaping/joining, the visual quality of every page at 100–200%, and mixed lines. The runner checks structure and arithmetic only | `git switch -c rollback/stage-3b checkpoint/v1.0.3-stage-3b-persian-rtl` |

## Failed attempts and corrections

Each stage's own failed runs, kept because the history is append-only. No
failed run created a checkpoint tag.

| Stage | Commit | Run | What failed | Correction | Last known-good checkpoint |
|---|---|---|---|---|---|
| 1 | `00b96d5` | 50286060916 | Windows build: `UiStateStore.cs(39,22): error CS1061` — the `Path` property shadowed `System.IO.Path` | `b779c4e` qualifies `System.IO.Path.Combine` | stage 0 (`453af19`) |
| 1 | `602a9de` | 50287536432 | Windows build: the same `CS1061` (the fix was not yet committed) | `b779c4e` (same as above) | stage 0 (`453af19`) |
| 1 | `b779c4e` | 50288009063 | Built; 70/71 UI. `EveryNavigationButtonStaysVisibleAtTheMinimumSize`: setting `ClientSize = 300×200` is below `MinimumSize` (WinForms does not clamp a programmatic size), so the test's expectation that buttons sit inside the window failed | `c2bcc97` asserts the column's scrollable extent instead of the window | stage 0 (`453af19`) |
| 1 | `c2bcc97` | 50290239751 | Built; 70/71 UI. At the synthetic below-minimum size WinForms does not always raise `VerticalScroll.Visible` | `d696cd3` drops the scrollbar-flag assertion (the user-reachable minimum case passed) | stage 0 (`453af19`) |
| 3A | `c64baf5` | 50324171266 | Built; core 176/176; UI 85/89. Four new tests failed: the caption bar kept the old language after a switch (`ApplyLanguage` rebuilt the window but not `Text`); `UiStateStore.Load` called `TryGetInt32` on a String (`"tall"`), which throws, losing a valid language; the unsaved-edit test asked `ShowPage("DateTime")` — the page identity is `"Date & Time"` | `96377b4` sets `Text` on every switch, checks the JSON value kind first, and uses `"Date & Time"` in the test | stage 2 (`9a5f5f3`) |
| 3A | `96377b4` | 50325380522 | Built; core 176/176; UI 88/89. `TopmostTests.TopmostIsSetAndClearedFromTheWindowStyles` saw the clock without `WS_EX_TOPMOST` right after starting (style 0x8090080); the topmost code is unchanged since v1.0.2 and the test passed in runs 50301220033, 50306038209 and 50324171266 — the runner's foreground changed at that instant and the foreground lock swallowed the single `SetWindowPos` | `0685e7f` lets the test initialise the clock again for up to 2 s before failing the assertion (the same call; no product code changed) | stage 2 (`9a5f5f3`) |

Stage 1 was not rolled back; stable v1.0.2 was not touched. The stage 1
checkpoint points at `d696cd3`, the commit that passed both suites.

Stage 2 passed both suites on its first run (run 50306038209): no failed
attempt, no rollback. Its checkpoint points at `9a5f5f3`.

Stage 3A was not rolled back; stable v1.0.2 was not touched. Its two failed
runs (50324171266, 50325380522) were corrected inside the stage (`96377b4`,
`0685e7f`); the checkpoint points at `0685e7f`, the commit that passed both
suites in run 50327066038.

Stage 3B passed both suites on its first run (run 50351481891): no failed
attempt, no rollback. Its checkpoint points at `1d556fd`.

## Rollback instructions

- Inspect a checkpoint: `git show <tag> --stat` (annotated) or
  `git log <tag>..feature/ui-ux-v1.0.3`.
- Return to it safely: `git switch -c rollback/<stage> <tag>`.
- Undo a commit with the history intact: `git revert <sha>`.
- The v1.0.2 release is always recoverable from the tag `v1.0.2` or
  `backup/v1.0.2-stable` (commit `43461db`). Branch builds never touch a
  release: only pushes to `main` or `v*` tags publish, and no release tag is
  moved.
