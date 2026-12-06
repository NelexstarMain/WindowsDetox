---
name: ui-render
description: >-
  Render the real WindowsDetox WPF UI (main window pages, plugin pages, widgets,
  and gallery views with fake data) to PNGs on Linux under Wine. Use to inspect
  layout, theme, clipping, or animation strips after UI or plugin changes.
---

# UI Render Harness (`eng/render.sh`, Linux + Wine)

`tools/Blocker.UI.Render` runs the real `MainWindow`, pages, and view models on `StubServiceConnection` with the 4 bundled plugins (`Calendar`, `FocusForest`, `FocusInsights`, `GoalsTasks`) and a frozen clock (`Monday 2026-11-23 10:30`), rendering scenarios at 96 DPI via `RenderTargetBitmap`.

## 1. Run
```bash
eng/render.sh                           # all shots -> artifacts/renders/<name>.png (~8 s warm)
eng/render.sh --only calendar-week,goals
eng/render.sh --out /tmp/shots
```
- Wine always runs under `env -i` inside `eng/render.sh` (a large environment crashes Wine).
- Under Wine the capture shows only the first animated value of a Freezable (e.g. a `TranslateTransform` X/Y): a slide looks frozen part-way. Verify start and end positions there; element properties such as `Opacity` do animate.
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
