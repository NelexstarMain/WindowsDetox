# Visual style rules

Palette reference: `s1.png`, `s2.png`, `s3.png`, `s4.png`. Component language **Soft** (December 2026, owner decision): the colours
stay exactly as they are; the components borrow from Pixel (Material You: tonal pill buttons, filter chips, thick rounded progress,
large shapes) and from iOS / macOS (grouped inset lists, switches, segmented controls, sidebar, large titles, soft focus ring).
Everything below is enforced in review; the component sheet (`eng/render.sh --only components`) shows every token and control on one
image, and the layout audit (`artifacts/renders/layout-audit/<shot>.txt`) lists controls in one row that differ in height or centre line.

## Tokens (the only allowed values)
Keys live in `src/Blocker.UI.Controls/Themes/Blocker.xaml`; plugin renderers (`Rendering/*`) read the same keys. A literal size,
colour or font size in XAML or a renderer that is not one of these values is a review finding.

### Colour: the palette does not change
Keep every colour value of `Blocker.xaml` as of December 2026: base `#09090B`, canvas `#0E0E10`, card `#141416`, raised `#1C1C1F`,
hairlines `#232327` / `#3A3A40`, text `#ECECEF` / `#A1A1AA` / `#85858F`, accent olive `#5F6F2E` (hover `#6E8036`, bar `#7C913D`, text
`#98AD4A`), warning `#9DB1C4`, danger, calendar tags, the grey heatmap and the chart greys. The canvas becomes solid `#0E0E10`
(the diagonal gradient goes). New keys only derive from existing colours:
| Token | Value | Use |
|-------|-------|-----|
| `Bg.Hover` | `#FFFFFF` 5 % | hover on rows, nav items, text buttons |
| `Bg.Selected` | `#FFFFFF` 10 % | selected nav pill, selected segment, tonal chip |
| `Bg.Tonal` | `Bg.Raised` `#1C1C1F` | tonal (secondary) button face, input fill, grouped-list panel |
| `Separator` | `#FFFFFF` 7 % | hairline between rows of a grouped list (inset 16 from the left) |
| `Focus.Ring` | `Accent.Text` `#98AD4A` at 55 % | 3 px soft focus ring (macOS) |
| `Scrim` | `#000000` 55 % | dialog overlay |

### Typography (one family: Segoe UI Variable; numbers tabular)
| Style | Size / line | Weight | Use |
|-------|-------------|--------|-----|
| `Text.Display` | 30 / 38 | Bold | page title (iOS large title) |
| `Text.Title` | 22 / 28 | SemiBold | dialog title, hero value |
| `Text.CardTitle` | 15 / 20 | SemiBold | heading of a panel or widget |
| `Text.Section` | 13 / 18 | SemiBold, secondary | label above a grouped list (sentence case) |
| `Text.Body` | 14 / 20 | Regular | body, row titles, control labels |
| `Text.Subtitle` | 13 / 18 | Regular, secondary | one muted line under a title |
| `Text.Caption` | 12 / 16 | Regular, secondary | captions, axis, badges |
| `Text.Clock` | 72 | Light | session clock |
No other font sizes (no 9, 10, 11, 11.5, 13.5). Buttons: 14 SemiBold (Default/Large), 13 SemiBold (Small).

### Spacing and size
- 4 px grid. Spacing steps: 4, 8, 12, 16, 20, 24, 32, 48. Every margin and padding is a sum of these steps.
- Control heights: **Small 32**, **Default 36**, **Large 44**. Every button, input, segmented control, combo, number box and chip in one
  row has the same height and is centred on the same line (the layout audit checks it).
- Page: padding 40 left/right, 32 top, 32 bottom; title to content 24; between sections 32; section label to its panel 8.
- Sidebar 240 wide, padding 12; nav items 36 high, capsule, icon 18, icon to label 12; group gap 16.
- Grouped list rows: 52 high (44 compact), padding 16, label left, value or control right, separator inset 16.
- Radius: 10 Small controls, 12 Default/Large inputs and segmented tracks, capsule for buttons, chips, toggles and nav items,
  20 panels, widgets and popovers, 28 dialogs.

## Components (Soft)
- **Buttons** (Material 3 + iOS): capsules, one template. Filled = `Text.Primary` face, dark text (the one main action of a view).
  Tonal = `Bg.Tonal` face, primary text, no border (everything else). Text = no face, `Text.Secondary`, hover `Bg.Hover`.
  Outlined (warning, destructive confirm) = 1 px `Border.Strong`, no face, primary text. Hover adds a 6 % white layer, pressed
  10 % and scale 0.97, disabled 38 % opacity. Side padding 20 (16 Small, 24 Large). No icons on text buttons.
- **Icon buttons**: circles 36 (32 Small), text-button states.
- **Inputs** (iOS filled field): `Bg.Tonal` fill, no border, radius 12, Default height, padding 14; focus = 3 px `Focus.Ring` outside;
  placeholder `Text.Muted`. Search fields carry a 16 px magnifier inside on the left.
- **Stepper** (iOS): a radius-12 tonal track holding − | + (each 32 wide, flush right, text padding 12 left) with a hairline between; the value is shown left of it.
- **Segmented control** (iOS): `Bg.Tonal` track radius 12, padding 3; the selected segment is a radius-9 `Bg.Selected` thumb with a
  soft shadow (blur 4, black 30 %) that slides between segments; labels 13 SemiBold, others `Text.Secondary`.
- **Switch** (iOS): 44 × 26 capsule; thumb 22 white `#ECECEF` circle with a shadow (blur 4, black 35 %). Off track `#3A3A40`,
  on track `Accent.Bar` `#7C913D`; the thumb slides 18 px.
- **Checkbox** (macOS): 18 square, radius 5; off: 1.5 px `Border.Strong` edge; on: `Accent` face with a white check.
- **Radio choices** (Material filter chips): height 32, radius 8, 1 px `Border.Strong` outline; selected = `Bg.Selected`
  face, no outline, a leading 16 px check.
- **Nav sidebar** (macOS + Pixel rail): `Bg.Base`; items are capsules; selected = `Bg.Selected` pill with primary text and the icon in
  `Text.Primary`; others secondary text; hover `Bg.Hover`.
- **Grouped list** (iOS Settings): rows inside one `Bg.Card` panel (radius 20, no border), separators inset 16, `Text.Section` label
  above the panel. Settings, plugin list and app lists use it.
- **Widgets / panels**: `Bg.Card` face, radius 20, no border, padding 20. Never panels inside panels.
- **Progress** (Pixel): 8 px capsule track `Bg.Raised`, fill `Accent.Bar`; the session clock carries a 10 px ring of the same kind.
- **Focus ring**: 3 px `Focus.Ring`, 2 px outside the control, following its shape.
- **Menus and popovers** (macOS): `Bg.Raised` radius 14, 6 px padding, items 32 high radius 8; shadow blur 24, depth 8, black 45 %.
- **Dialogs** (Material 3): radius 28, padding 24, `Text.Title`, buttons right-aligned 8 apart, Filled for the main action, Text
  for cancel; `Scrim` behind.
- **Snackbar** (Material): `Bg.Raised` radius 14, padding 14 16, one line + optional text action.
- **Scrollbar** (macOS overlay): 6 px thumb `#FFFFFF` 20 %, no track, 8 px on hover.

## Hierarchy without colour
- Two text tones carry hierarchy: primary and secondary. A third, muted, for placeholders and disabled.
- Selection = brighter text + neutral selected surface (+ a check where it is a choice). Never a coloured border.

## Accent (green) — a signal
- Allowed: switch track when on, checkbox face, progress fill and the session ring, focus ring, status dot, the highlighted
  datum of a chart, today in calendars.
- Not allowed: button faces, chip faces, backgrounds, large text, chart series.

## Icons
- Monoline, rounded caps/joins, uniform stroke (1.75 at 24 px), ultra-simple silhouette, no inner details.
- Only where they help scanning: navigation, plugin entries, popover options. Not on every heading, tile or button.

## Amount of text
- One title and at most one muted line per item. No helper paragraphs, first-run sentences, or headings that repeat what is visible.
- Labels are short verbs or nouns ("Pick a tile", "Update to 1.5.9"). Explanations go into tooltips or the docs, not the canvas.

## Dialogs and notices
- All dialogs are in-app and themed (`Scrim` overlay, raised card radius 28, padding 24, capsule buttons right-aligned,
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
