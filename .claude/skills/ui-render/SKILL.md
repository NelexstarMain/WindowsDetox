---
name: ui-render
description: >-
  Render the real WindowsDetox Avalonia UI (main window pages, plugin pages, widgets,
  and gallery views with fake data) to PNGs on Linux with Avalonia.Headless and Skia.
  Use to inspect layout, theme, clipping, or animation strips after UI or plugin changes.
---

# UI Render Harness (`eng/render.sh`, Linux, Avalonia.Headless)

`tools/Blocker.UI.Render` runs the real `MainWindow`, pages, and view models on `StubServiceConnection` with the 4 bundled plugins (`Calendar`, `FocusForest`, `FocusInsights`, `GoalsTasks`) and a frozen clock (`Monday 2026-11-23 10:30`), rendering scenarios at 96 DPI with Avalonia.Headless + Skia (no Wine, no display server): input is injected with the headless `MouseDown/MouseMove/MouseUp/MouseWheel` extensions and frames are taken with `CaptureRenderedFrame()`. The tool targets `net10.0-windows10.0.19041.0` (it references the UI executables) but runs framework-dependent on Linux through `dotnet` (`BlockerHostTool` in its csproj switches off the win-x64 self-contained defaults).

## 1. Run
```bash
eng/render.sh                           # builds the tool, renders all shots -> artifacts/renders/<name>.png (about 2 minutes: animations run in real time)
eng/render.sh --only calendar-week,goals
eng/render.sh --out /tmp/shots
```
- Needs only the dotnet SDK (and ImageMagick `convert`/`montage` for the GIFs and filmstrips). Inter is bundled with the app, so text matches the product.
- Animations run on the real clock (`Motion.Animate` uses a `DispatcherTimer`); stills wait for the longest motion to land, filmstrip frames are captured while it runs.
- Transparent windows (the block notice) render on black, so only its content is meaningful.
- Open generated PNGs (downscale if large to save context) to verify theme, contrast, alignment, and absence of clipping. For `"animate": true`, review `anim/<name>-strip.png` (numbered filmstrip) rather than `.gif`.

## 2. Add or Edit Scenarios (`tools/Blocker.UI.Render/scenarios.json`)
No republish is needed when editing `scenarios.json`:
```json
{ "name": "calendar-week", "target": "plugin:calendar", "size": [1280, 1500], "session": "active",
  "steps": [ { "action": "cal-view-week" } ] }
```
- **`target`:** `main:dashboard|allowlist|setup|appLimits|plugins|settings`, `plugin:calendar|goals|insights|forest`, or `gallery:forest:...`.
- **`session`:** `idle` (default) | `active` | `pass`.
- **`steps`:** `{"action": "<UiAction id>", "kind": "click|toggle", "value": "...", "args": {...}}`, `{"click": [x, y]}`, `{"drag": [[x1, y1], [x2, y2]]}`, `{"move": [x, y]}`, `{"wheel": [x, y, delta]}` (`120` = notch up, `-120` = notch down), `{"wait": ms}`, `{"record": ms}` (animated shots: saves frames back to back for that long, to film a running animation).
- Seeded data lives in `tools/Blocker.UI.Render/PluginSeeds.cs`; canned IPC replies live in `StubServiceConnection.cs`.

## 3. Random usage explorer (`--explore`)
`eng/render.sh --explore 1-50 300` (or `dotnet run --project tools/Blocker.UI.Render -- --explore --seeds 1-50 --steps 300 [--shot-every 10] [--out dir]`) drives the real main window like a seeded monkey: sidebar navigation to every page, clicks, toggles, typing of rule-generated text (domains, wildcards, duplicates, empty, 300 chars, emoji, out-of-range numbers), keys, dialogs, resizes, time passing and "work" macros (add 20 websites, run a session). Nothing leaves the process.
- Output in `artifacts/explore/`: `<seed>/NNN-<action>.png` (every N steps and after every navigation, dialog change and resize, plus `VIOLATION` shots), `<seed>/actions.log` (replayable action log), `report.md` (violations grouped by distinct cause; notices are only worth a look). `eng/render.sh --explore` runs one process per seed, `EXPLORE_JOBS` (default 3) at a time, skips seeds that already have a `result.json` (an interrupted run resumes) and joins the results; a seed that freezes the UI thread for 120 s is recorded as a `hang` violation with its action log. Screenshots do not change the random sequence, so a fixed seed replays the same actions in `RandomUsageTests`. Review the shots as contact sheets: `montage -label '%d/%t' <12 shots> -resize 480x -tile 4x -geometry +4+4 sheet.png`.
- Invariants (`tools/Blocker.UI.Render/Explore/ExploreAudit.cs`, `RandomExplorer.cs`): no unhandled exception, no overlapping or clipped interactive controls, no blank page, dialogs close with Escape, and Delete never hits the parent-chain loop of `KeyShortcuts.TryDelete` (the explorer skips that key and records `freeze-on-key`). `tests/Blocker.UI.Tests/RandomUsageTests.cs` runs a few fixed seeds (about 90 s in Debug) as a unit test; keep seeds that hit a real bug out of that list.
- Agents may extend the explorer (actions, invariants, stub answers) when a bug class needs it.
