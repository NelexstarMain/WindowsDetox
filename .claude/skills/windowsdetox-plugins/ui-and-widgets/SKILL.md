---
name: windowsdetox-plugins-ui-and-widgets
description: >-
  Design rules for WindowsDetox plugin pages (IUiPagePlugin), settings sections
  (ISettingsSectionPlugin), and dashboard widgets (IDashboardWidgetPlugin) using
  Blocker.UI.SDK declarative blocks.
---

# Plugin Pages, Settings & Dashboard Widgets

Blocks live in `src/Blocker.UI.SDK/UiNodes.cs`, factories in `Ui.cs`, limits in `UiTreeValidator.cs` (`UiLimits.Default`, `UiJson.MaxDocumentBytes`). Reference plugins: `plugins/FocusInsights`, `plugins/GoalsTasks`, `plugins/Calendar`, `plugins/FocusForest`.

## 1. Standard Page Layout (`IUiPagePlugin`, `ui.page`)

![Standard plugin page](example-page.png)

`UiNavigationItem(title /*1-32 printable chars, unique in sidebar*/, icon)`. Host renders `UiPage` title and subtitle — **never** repeat the title, plugin name, `UiGlyph` logo, or welcome header inside content.

Top-to-bottom order:
1. **Header** — host-drawn `Ui.Page(title, subtitle, ...)` (title = plugin/noun; subtitle = one calm sentence).
2. **Optional note/action row** — e.g. `"Example data — your own stats appear after your first session."` + `"Hide example"`.
3. **Stat tile grid** — `Ui.Grid(2..4, Ui.Stat(...))` directly on page (never inside a card, max 4 tiles/grid).
   - `Label`: `<= 2` words + `UiIcon` + semantic `UiTone` (`Neutral`, `Accent`, `Success`, `Warning`, `Danger`).
   - `Value`: `<= 6` chars (`"13.1 h"`, `"45 min"`, `"3 / 5"`, never `"13 h 05 min"`). `Caption`: one short scope line.
4. **Chart cards** — `new UiCard([chart], title, subtitle)` (one chart per card; pass `null` chart title when the card has one; two small cards may share `Ui.Grid(2, ...)`).
5. **Lists, forms, tables** — one card per group (form + list + actions together in one card; `UiTable` in its own card). Never nest `UiCard` inside `UiCard`. At most **one** `Primary` button per view.

### Charts & Tables Limits (`UiTreeValidator`)
- Tree budget: depth `<= 16`, nodes `<= 2000` (fields/points/rows count as nodes), text `1–2000` chars (no control chars except `\n`/`\t`), serialized tree `<= 512 KiB`. Invalid tree = nothing rendered (`UiValidationException` in tests).
- `UiBarChart`: `<= 500` points (aim 7–12). `UiLineChart`: `1–6` series, `<= 500` points in x order. `UiDonutChart`: `1–6` slices (`>= 0`). `UiHeatmap`: rows `1–12`, cols `1–24`, finite `>= 0`.
- `UiTable`: `1–12` cols, `<= 500` rows, `Monospace` + right-aligned numbers. `UiProgress`: `max > 0`, `0 <= value <= max`.
- `UiMonthGrid`: exactly `7` weekday labels, `7–42` cells, unique cell ids, day `1–31`, markers `0–99`, `isCompact` for widgets.

### Empty, Example & Settings Sections (`ISettingsSectionPlugin`, `ui.settings`)
- Every data card needs a calm caption empty state. Event-driven pages offer `"Show example"` using the **same** pure layout function (`Volatile` in-memory toggle, never persisted).
- Settings `RenderAsync` returns `Ui.Column(...)` (NOT `UiPage`). Destructive actions (clear/reset) require a **second click within 10 s** (`Time.GetTimestamp()` / `Time.GetElapsedTime`, arm button to `"Click again to confirm"` with `UiButtonVariant.Warning` + `UiIcon.Warning`; still `RequestRender()` when empty so it disarms).
- Keyboard: a button labelled `Remove` or `Delete`, or with `UiIcon.Delete`, is clicked by the Delete key while focus is in its `Ui.Row` (or in a time grid whose card shows it). Keep one such button per row; arm destructive deletes as above.

## 2. Dashboard Widgets (`IDashboardWidgetPlugin`, `ui.dashboard`)
Host draws the card chrome, manifest `icon` (14 px), plugin title, tap-to-open-page, and edit/resize (`1x1` to `2x3` cells). Therefore a widget tree (`Ui.Card(children)`):
- **Widgets are visual (owner, #67):** no data text and no `Ui.Stat(...)`/`UiStatTile` or display-font numbers. Show the data as a
  picture: `UiProgress`, `UiScene`, compact `UiMonthGrid`, or a single-series chart; short titles and user-typed task names are fine.
  Focus Insights is the one widget that keeps a 7-day `UiBarChart` (axis numbers allowed there by the owner).
- **Must NOT contain:** `UiCard` title/subtitle/icon, `UiGlyph`, nested `UiCard`, plugin name text, `UiStatTile`, `UiText` with
  digits, forms, multi-series charts, or "open page" buttons.
- **Fill the card:** the host gives a flat widget card's chart, compact month grid or lone scene the card's free height; design
  the tree so its main visual can grow from `1x1` (~260×140 px) up to large cards and still read well when small.
- **Order:** the main visual first (progress, scene, month grid or chart), then at most **3** concise toggle/list rows; an empty
  state is a visual too (an empty progress bar, an empty scene), not a sentence.
- Keep controls sparing (one daily quick action max); use `context.Session.Remaining` / `context.Time`; prefix all ids with plugin slug + hyphens (`goals-done-12`, no dots).

## 3. UI Test Checklist
- `ctx.RenderAsync(...)` passes without `UiValidationException` for page (empty, filled, example), widget (empty, filled), and settings.
- Assert: widget card has `Title`/`Subtitle`/`Icon == null`, zero `UiGlyph`/nested `UiCard`, zero `UiStatTile` and no `UiText` with digits, at least one visual node fed with the right values, `<= 3` rows; page has no repeated title/`UiGlyph`; destructive settings test both clicks + expiry past 10 s via `FakeTime.Advance`.
