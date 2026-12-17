---
name: windowsdetox-plugins-icon
description: >-
  Design and validate SVG path data for a WindowsDetox plugin.json "icon"
  (sidebar 16 px, widget header 14 px, picker rail 24 px). Includes preview_icon.py
  for local rasterization, syntax checks, and uniqueness comparison.
---

# Plugin Icon (`plugin.json` -> `"icon"`)

The manifest `icon` is a single-colour filled SVG path data string (`UiTreeValidator.IsValidPathData`). Every plugin with `ui.page` requires a unique icon.

## 1. Host Rules & Rendering (`src/Blocker.UI.Shell/Views/PluginPathIcon.cs`)
- **Characters:** `1–4096` chars, non-whitespace, only digits, space, `, . - + e E`, and commands `M m L l H h V v C c S s Q q T t A a Z z`. No `<svg>`/`<path>`, no `F0`/`F1` fill-rule prefix, no `;`.
- **Drawing:** `Geometry.Parse(pathData)` + `Stretch.Uniform` at `0.85` opacity (`Fill` = item foreground brush for light/dark themes):
  1. **Fill only** (no strokes — draw closed outline polygons).
  2. **Even-odd fill rule:** overlapping subpaths punch holes; keep solid shapes disjoint.
  3. **`Stretch.Uniform`** scales the bounding box to fit, so center the geometry itself around `(50, 50)` inside the `4..96` safe area (`0..100` box, 1–2 decimals max).
- **18 px legibility & house style:**
  - Outlines `>= 10` units thick (`8` absolute minimum), gaps `>= 8`, holes `>= 12`, max ~3 simple shapes (`M L H V A Z`, currently `136–242` chars across the 4 bundled plugins, aim `< 400`).
  - House style: one distinct symbol centered inside a ring (`~8–10` units wide, outer radius `~46` around `(50,50)`, gap `>= 8`, preferably distinct ring gap + silhouette).

## 2. Validate & Preview Locally
Run from the repository root (`stdlib` only):
```bash
python3 .claude/skills/windowsdetox-plugins/icon/preview_icon.py plugins/<Folder>/plugin.json --out /tmp/icon-preview
python3 .claude/skills/windowsdetox-plugins/icon/preview_icon.py "M10 10 H90 V90 H10 Z"
```
- Writes `icon.svg`, `icon-18.png`, `icon-24.png`, `icon-96.png`, and `icon-sheet.png` (light, dark, 18 px zoomed 8x). Inspect `icon-sheet.png` to judge 18 px clarity.
- Compares raster overlap against `plugins/*/plugin.json` (existing 4 bundled icons overlap `62%–67%`; stay well below `75%` and ensure `BundledPluginTests` asserts uniqueness).
