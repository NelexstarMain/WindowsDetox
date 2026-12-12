# Visual style rules

Reference: `s1.png`, `s2.png`, `s3.png`, `s4.png` (calm, near-monochrome desktop app). Design system v2 (December 2026): the same calm
monochrome language, rebuilt on exact tokens so every screen is measured the same way. Everything below is enforced in review; the
component sheet (`eng/render.sh --only components`) shows every token and control on one image, and the layout audit
(`artifacts/renders/layout-audit/<shot>.txt`) lists rows whose controls differ in height or are not centred on one line.

## Tokens (the only allowed values)
Keys live in `src/Blocker.UI.Controls/Themes/Blocker.xaml`; plugin renderers (`Rendering/*`) read the same keys. A literal size,
colour or font size in XAML or a renderer that is not one of these values is a review finding.

### Colour (dark theme)
| Token | Value | Use |
|-------|-------|-----|
| `Bg.Base` | `#0A0A0B` | sidebar, title bar, block notice |
| `Bg.Canvas` | `#111113` | page canvas (solid, no gradient) |
| `Bg.Card` | `#161618` | rare grouped surface (settings group, widget) |
| `Bg.Raised` | `#1B1B1E` | inputs, segmented track, popovers, dialogs |
| `Bg.Hover` | `#FFFFFF` 5 % | hover on rows, nav, ghost buttons |
| `Bg.Selected` | `#FFFFFF` 8 % | selected row, nav item, segment |
| `Border.Subtle` | `#232326` | hairlines, separators, input edges |
| `Border.Strong` | `#34343A` | hovered input edge, outline buttons |
| `Text.Primary` | `#EDEDEF` | titles, values, labels |
| `Text.Secondary` | `#A1A1AA` | secondary lines, captions |
| `Text.Muted` | `#71717A` | placeholders, axis labels, disabled |
| `Accent` | `#7FA35B` | signal only (see Accent) |
| `Accent.Text` | `#A6C77F` | accent as text / thin strokes |
| `Warning` | `#9DB1C4` | muted steel blue, text and hairlines only |
| `Danger` | `#E5787A` | destructive text only, never a fill |
Calendar tags and the heatmap keep the values of `.claude/autofix/DECISIONS.md`.

### Typography (one family: Segoe UI Variable; numbers tabular)
| Style | Size / line | Weight | Use |
|-------|-------------|--------|-----|
| `Text.Display` | 28 / 36 | SemiBold | page title |
| `Text.Title` | 20 / 28 | SemiBold | dialog title, hero value |
| `Text.CardTitle` | 15 / 20 | SemiBold | section heading |
| `Text.Body` | 14 / 20 | Regular | body, list titles, control labels |
| `Text.Subtitle` | 13 / 18 | Regular, secondary | one muted line under a title |
| `Text.Caption` | 12 / 16 | Regular, secondary | captions, axis, badges |
| `Text.Clock` | 72 | Light | session clock |
No other font sizes (no 9, 10, 11, 11.5, 13.5). Buttons use 13 SemiBold (Default/Large) and 12 SemiBold (Small).

### Spacing and size
- 4 px grid. Spacing steps: 4, 8, 12, 16, 24, 32, 48. Every margin and padding is a sum of these steps.
- Control heights: **Small 28**, **Default 32**, **Large 40**. Every button, input, segmented control, combo, number box and chip in one row
  has the same height and is centred on the same line (the layout audit checks it).
- Page: padding 40 left/right, 32 top, 32 bottom; title to content 24; between sections 32; heading to its content 12; rows 8 apart.
- Sidebar 232 wide, padding 12; nav items 36 high, radius 8, icon 16, icon to label 12; group gap 16.
- Settings-style rows: 48 high, label left, control right-aligned, hairline between rows.
- List rows: 40 high (36 compact), icon 20, icon to text 12.
- Radius: 6 small controls (28), 8 inputs and nav items, capsule (height / 2) for every button and chip, 12 popovers and cards, 16 dialogs.

### Elevation
- Flat by default. Popovers, menus, dialogs and the block notice: `Bg.Raised` + `Border.Subtle` hairline + shadow
  (blur 32, depth 8, black 45 %). Nothing else casts a shadow.

## Controls
- **Buttons** (all capsules, one template): Primary = near-white fill `#EDEDEF`, dark text; Secondary = `#FFFFFF` 6 % fill + hairline;
  Ghost = no fill, secondary text, hover fill; Outline (warning/destructive confirm) = transparent + `Border.Strong`. Hover +4 % white,
  pressed +8 % and scale 0.97, disabled 40 % opacity. Label 13 SemiBold, side padding 16 (12 for Small, 20 for Large). Icon-only
  buttons are square (28 or 32), radius 8, ghost. No icons on text buttons.
- **Inputs**: Default height, radius 8, `Bg.Raised`, 1 px `Border.Subtle`; hover `Border.Strong`; focus 1 px `Text.Secondary` edge;
  placeholder `Text.Muted`; text padding 12.
- **Segmented control**: track `Bg.Raised` with hairline, inner padding 2, capsule; selected segment `Bg.Selected` + 1 px hairline,
  primary text; others secondary text. Count badges inside a segment are Caption in `Text.Muted`.
- **Toggle**: 40 × 22 capsule, thumb 16. Off: track `Bg.Raised` + `Border.Strong` edge, thumb `Text.Secondary`. On: track `Accent`,
  thumb white.
- **Checkbox**: 18 square, radius 5; checked = `Text.Primary` fill with a dark check.
- **Stepper** (number with − / +): one bordered Default-height field with the value and two square ghost buttons inside, never three
  separate boxes.
- **Chips / tags**: Small height capsules, `#FFFFFF` 6 % fill, Caption-size text; removable chips carry a 12 px ×.
- **Focus ring**: 2 px `Accent.Text` at 2 px outside the control, following its radius.
- **Scrollbar**: 6 px thumb, `#FFFFFF` 18 %, no track, widens to 8 on hover.

## Surfaces
- One canvas colour. Content sits directly on it; no stat-tile rows, no card per section.
- Borders only on floating things (popovers, flyouts, menus, the block notice) and on inputs.
- Glass only on floating surfaces: translucent neutral fill + hairline edge. Never tinted.
- No decorative watermarks or background logos.

## Hierarchy without colour
- Two text tones carry hierarchy: primary and secondary. A third, muted, for placeholders and disabled.
- Selection = brighter text + subtle neutral surface (+ a checkmark where it is a choice). Never a coloured border or fill.
- Lists: icon (optional) + title + one muted subtitle line at most.

## Accent (green) — a signal, not a decoration
- At most one accent element in view per screen region. If two compete, drop one.
- Allowed: status dot (session running, new/unread), checkmark of the selected option, toggle track when on,
  keyboard focus ring, the single highlighted value in a chart (today / current), thin progress of the active item.
- Not allowed: fills of buttons, tiles, chips, avatars, chart series, backgrounds, borders of selected items, large text.
- Charts: series in neutral greys; only the current/highlighted datum uses the accent.

## Icons
- Monoline, rounded caps/joins, uniform stroke (1.75 at 24 px), ultra-simple silhouette, no inner details.
- Only where they help scanning: navigation, plugin entries, popover options. Not on every heading, tile or button.

## Amount of text
- One title and at most one muted line per item. No helper paragraphs, first-run sentences, or headings that repeat what is visible.
- Labels are short verbs or nouns ("Pick a tile", "Update to 1.5.9"). Explanations go into tooltips or the docs, not the canvas.

## Dialogs and notices
- All dialogs are in-app and themed (dimmed overlay `#000000` 55 %, raised card radius 16, padding 24, pill buttons right-aligned,
  8 apart). No OS message boxes.
- Notices are quiet: a small ghost pill or a faint note box, never a banner, coloured dot or toast with colour.

## Motion
- Every animation takes its timing and curve from `Motion` (`Blocker.Motion.*` in XAML): fades 120 ms, moves 180 ms, entrances 240 ms,
  exits 160 ms, a scene turn 320 ms; long-tailed ease-out for arriving, ease-in for leaving, ease-in-out for turning. No bounce, no overshoot.
- Movement is a nudge: pages and loaded content rise 12 px while fading in, dialogs grow from 96 %, pressed buttons sink to 97 %.
- Control states (hover, press, on/off, ticked) animate through VisualStateManager transitions, never trigger setters, so a re-rendered
  control lands in its state without replaying; plugin toggles keep their control across re-renders so the change itself animates.
- Loading lists show faint placeholder shapes with one soft sweeping light (`SkeletonPlaceholder`), not a spinner; refreshed content dims
  while busy and settles back in (`Motion.Busy`). With Windows animations off everything lands at once.

## Judging appearance requests (agents)
A report about looks ("ugly", "remove the orange", "remove all icons") is a design request, not a bug. Decide in this order:
1. It contradicts `.claude/autofix/DECISIONS.md` -> do not change it; answer with the decision (`NOT_A_BUG: conflicts with decision ...`).
2. It follows from this file or a decision (removes colour, icons, text, banners; makes something calmer or more neutral) -> implement
   it as the smallest change, keep automation names, add a test that pins the new look (theme token value, removed element, render
   scenario) and describe the before/after in the pull request.
3. It asks for something this file forbids (more colour, decorative icons, more text) or is ambiguous about what or where -> ask the
   reporter one concrete question on the issue (`autofix:needs-info`), never guess.
