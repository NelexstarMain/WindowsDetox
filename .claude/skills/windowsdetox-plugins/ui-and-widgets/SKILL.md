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
3. **Figures** — `Ui.Grid(2..4, Ui.Stat(...))` of only stat tiles directly on the page; the host draws them as large figures on glass.
   - `Label`: `<= 3` words. `Value`: number plus unit (`"1.5 hours"`, `"45 min"`, `"9 days"`); the unit is drawn small. Do not repeat these figures in the subtitle.
4. **Chart cards** — `Ui.Card(title, chart)`, one chart per card, no chart title inside; two small cards may share `Ui.Grid(2, ...)`.
5. **Lists, forms, tables** — one card per group. Never nest `UiCard` inside `UiCard`. At most **one** `Primary` button per view.

Everything sits on frosted glass: loose nodes are wrapped by the host into one shared card. `card with { Surface = UiSurface.Ink }` draws smoked
dark glass with light content: at most one card per page, for the figure or trend that matters most.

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
Host draws the glass, one header row, tap-to-open-page and edit/resize (`1x1` to `2x3` cells). The tree is `Ui.Card(children)`:
- **The first child fills the header:** a `Ui.Stat` or titled chart gives the title; an unlabelled `UiProgress` becomes a ring (`2/4` or `%`) beside
  the plugin name; a compact `UiMonthGrid` puts its month and arrows there. Otherwise the plugin name (or the card title) is the title.
- **One figure or one picture,** then at most **6** short rows (`Ui.Checkbox` for tasks). A figure may be followed by one single-series chart.
- **Must NOT contain:** `UiGlyph`, nested `UiCard`, forms, multi-series charts, several figures, or "open page" buttons.
- **Fill the card:** the chart, compact month grid or lone scene gets the card's free height and must read well from `1x1` up.
- **Empty state:** zero values (an empty ring, a flat line) or one caption such as "Nothing blocked yet".
- `UiSurface.Ink` is taken by Focus today; do not add a second dark widget.
- Keep controls sparing (one daily quick action max); use `context.Session.Remaining` / `context.Time`; prefix all ids with plugin slug + hyphens (`goals-done-12`, no dots).

## 3. UI Test Checklist
- `ctx.RenderAsync(...)` passes without `UiValidationException` for page (empty, filled, example), widget (empty, filled), and settings.
- Assert: widget has no `UiGlyph`/nested `UiCard`, at most one `UiStatTile`, the main visual fed with the right values, `<= 6` rows; page has no repeated title/`UiGlyph`; destructive settings test both clicks + expiry past 10 s via `FakeTime.Advance`.
