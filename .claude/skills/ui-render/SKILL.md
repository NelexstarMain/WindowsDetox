---
name: ui-render
description: >-
  Render the real WindowsDetox Avalonia UI (main window pages, plugin pages, widgets,
  and gallery views with fake data) to PNGs on Linux with Avalonia.Headless and Skia.
  Use to inspect layout, theme, clipping, or animation strips after UI or plugin changes.
---

# UI Render Harness (`eng/render.sh`, Linux, Avalonia.Headless)

`tools/Blocker.UI.Render` runs the real `MainWindow`, pages, and view models on `StubServiceConnection` with the 4 plugins from `plugins/` (`Calendar`, `FocusForest`, `FocusInsights`, `GoalsTasks`) and a frozen clock (`Monday 2026-11-23 10:30`), rendering scenarios at 96 DPI with Avalonia.Headless + Skia (no Wine, no display server): input is injected with the headless `MouseDown/MouseMove/MouseUp/MouseWheel` extensions and frames are taken with `CaptureRenderedFrame()`. The tool targets `net10.0-windows10.0.19041.0` (it references the UI executables) but runs framework-dependent on Linux through `dotnet` (`BlockerHostTool` in its csproj switches off the win-x64 self-contained defaults).

## 1. Run
```bash
eng/render.sh                           # builds the tool, renders all shots -> artifacts/renders/<name>.png (about 2 minutes: animations run in real time)
eng/render.sh --only calendar-week,goals
eng/render.sh --out /tmp/shots
```
- Needs only the dotnet SDK (and ImageMagick `convert`/`montage` for the GIFs and filmstrips). Inter is bundled with the app, so text matches the product.
- Films are exact: a `film` step holds the frame clock (`MotionFrames`) and advances it frame by frame, so a slow PC changes nothing. `"filmed": true` also films the arrival of the window, `"motion": false` renders with Windows animations off. Stills wait for the longest motion to land.
- Transparent windows (the block notice) render on black, so only its content is meaningful.
- Open generated PNGs (downscale if large to save context) to verify theme, contrast, alignment, and absence of clipping. For `"animate": true`, review `anim/<name>-strip.png` (numbered filmstrip) rather than `.gif`.

## 2. Add or Edit Scenarios (`tools/Blocker.UI.Render/scenarios.json`)
No republish is needed when editing `scenarios.json`:
```json
{ "name": "calendar-week", "target": "plugin:calendar", "size": [1280, 1500], "session": "active",
  "steps": [ { "action": "cal-view-week" } ] }
```
- **`target`:** `main:dashboard|allowlist|setup|appLimits|plugins|settings`, `plugin:calendar|goals|insights|forest`, or `gallery:forest:...`, `notice:<kind>[:dark][:2x]`, `snackbar:<set>`, `toast:<set>[:dark]`, `motion:<control>`, `stub:blockNotice:<options>`.
- **`session`:** `idle` (default) | `active` | `pass`.
- **`steps`:** `{"action": "<UiAction id>", "kind": "click|toggle", "value": "...", "args": {...}}`, `{"click": [x, y]}`, `{"drag": [[x1, y1], [x2, y2]]}`, `{"move": [x, y]}`, `{"wheel": [x, y, delta]}` (`120` = notch up, `-120` = notch down), `{"wait": ms}`, `{"film": ms, "every": ms}` (animated shots: exact frames of `Motion` time), `{"session": "idle|active|pass"}` (the service pushes a new state), `{"record": ms}` (animated shots: saves frames back to back for that long, to film a running animation).
- Seeded data lives in `tools/Blocker.UI.Render/PluginSeeds.cs`; canned IPC replies live in `StubServiceConnection.cs`.
