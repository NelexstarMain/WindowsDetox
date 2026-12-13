# Visual style rules

Palette origin: `s1.png`, `s2.png`, `s3.png`, `s4.png` (the earlier palette the tones below were refined from).

Component language **Expressive Glass** (December 2026, owner decision, replaces "Soft"): Pixel / Material 3 Expressive shapes
(scalloped "cookie" badges, flowers, bursts, pills, arches, wavy progress, capsule days) drawn on frosted glass surfaces that float
over a dark canvas lit by soft colour blobs. The olive / steel / lavender colour family stays; it is refined into Material You tonal
roles. Everything below is enforced in review; the component sheet (`eng/render.sh --only components`) shows every token, shape and
control on one image, and the layout audit (`artifacts/renders/layout-audit/<shot>.txt`) lists controls in one row that differ in
height or centre line.

## Tokens (the only allowed values)
Keys live in `src/Blocker.UI.Controls/Themes/Blocker.xaml`; plugin renderers (`Rendering/*`) read the same keys. A literal size,
colour or font size in XAML or a renderer that is not one of these values is a review finding. Existing keys keep their names
(plugins and views use them); only their values change.

### Colour: greyscale + one accent (owner, December 2026)
Greys carry every surface, text and tone; one pistachio accent is the only hue, at most ~10 % of the visual weight (60-30-10).
Method: a Radix-style grey ramp in OKLCH (steps 1-2 backgrounds, 3-5 fills, 6-8 lines, 9-12 text; elevation = lighter step),
sage greys (OKLCH chroma 0.010, hue 160, like Radix "sage": a cool green-grey, analogous to the accent, still read as grey), the accent tuned for dark mode
(OKLCH L 0.86, C 0.105: fresh but not neon), the light "silver" tone kept below the accent's lightness so it never competes,
and every text pair at WCAG AA or better (primary 16:1, secondary 8:1, muted 4.9:1 on cards; on-accent 10:1).
| Key | Value | Use |
|-----|-------|-----|
| `Bg.Base` / `Bg.Canvas` | `#080C0A` / `#0C110E` | window and sidebar / page canvas |
| `Bg.Card` / `Bg.Raised` | `#151A17` / `#1C211E` | opaque panel fallback / menus, dialogs, snackbars |
| `Border.Subtle` / `Border.Strong` | `#2A2F2C` / `#393F3B` | hairlines / outlines, clock track |
| `Text.Primary` / `Secondary` / `Muted` | `#E8ECEA` / `#AEB2B0` / `#818884` | text tones |
| `Accent` | `#C1DD91` | the one filled button, switch thumb when on, checkbox, today, ring head, app mark |
| `Accent.Hover` / `Accent.Bar` / `Accent.Text` | `#D0E9A7` / gradient `#D3E99E` -> `#89BC6D` / `#C7DF9E` | hover / progress, clock edge, chart highlight / links |
| `Text.OnAccent` | `#1E280F` | text and icons on `Accent` |
| `Primary.Container` (Graphite) | gradient `#353B37` -> `#272D2A`, text `#F0F5F2` | selected nav pill, switch track on, graphite tone |
| `Secondary.Container` (Silver) | gradient `#B8C0BB` -> `#A0A7A2`, text `#101512` | selected chip / segment, light tone |
| `Tertiary.Container` (Smoke) | gradient `#4B524E` -> `#3A403D`, text `#F0F5F2` | smoke tone |
| `Neutral.Container` | gradient `#202623` -> `#171D19`, text `#E1E6E3` | neutral tone |
| `Warning` / `Danger` / `Success` | `#9DB1C4` / `#F28B82` / `#BFD0B4` | status only (no orange anywhere) |
Tone gradients run top-left light to bottom-right dark (StartPoint 0,0 -> EndPoint 0.35,1). Accent surfaces are gradients too:
`Accent.Bar` `#D3E99E` -> `#89BC6D` (progress, clock edge, chart highlight), `Accent.Fill` `#D3E99E` -> `#A9D07F` (filled button),
`Clock.Hours` `#DCEFB2` -> `#93C274` and `Clock.Minutes` `#F2F5F3` -> `#9EA7A2` (session clock digits), `Clock.Face` radial
`#373F3B` -> `#171C19`. Accent never fills panels, chips, badges, other large text or backgrounds. Calendar tags, the grey heatmap and the chart greys stay as in `DECISIONS.md`.

### Glass and canvas
| Key | Value | Use |
|-----|-------|-----|
| `Glass.Fill` | `#FFFFFF` 5 % | panels, widgets, grouped lists, sidebar (3 %) |
| `Glass.FillStrong` | `#FFFFFF` 9 % | inputs, tonal buttons, segmented track, chips on glass |
| `Glass.Stroke` | vertical gradient `#FFFFFF` 16 % (top) -> 4 % (bottom), 1 px | edge of every glass surface (lit from above) |
| `Glass.Shadow` | blur 32, depth 12, `#000000` 35 % | floating glass (widgets, dialogs, menus) |
| `Bg.Hover` / `Bg.Selected` | `#FFFFFF` 6 % / 11 % | hover / neutral selection |
| `Separator` | `#FFFFFF` 7 % | between grouped rows, inset 16 |
| `Focus.Ring` | `Accent` at 60 % | 3 px focus ring |
| `Scrim` | `#000000` 55 % | dialog overlay |
**Canvas glow** (`Canvas.Blobs`, a static `DrawingBrush`, no live blur): `Bg.Canvas` plus three white radial gradients (6 %, 4 %, 3 %) fading to transparent, so the canvas is a barely visible grey gradient; formerly tinted:
olive `#5F6F2E` 10 % centred top-left (radius 60 % of the width), steel `#3E5568` 8 % centred right at 40 % height (radius 55 %),
lavender `#4A3D63` 7 % centred bottom at 35 % width (radius 50 %). The main window, the block window and dialogs' owner pages use
it; the blobs are barely visible (owner: "almost invisible"), a whisper of tint behind the glass. Never a `BlurEffect` on live content (cost).

### Shapes (Material 3 Expressive shape library, `ExpressiveShape`)
Generated geometry (`ShapeGeometry.Create(kind, size)` in `Blocker.UI.Controls`), always smooth, never pointed:
| Shape | Outline |
|-------|---------|
| `Circle`, `Pill`, `Squircle` | circle; capsule; superellipse n = 4 |
| `Cookie4`, `Cookie6`, `Cookie9`, `Cookie12` | circle with k soft scallops: r(θ) = R·(1 − d·(1 − cos kθ)/2), d = 0.16 / 0.12 / 0.09 / 0.07 |
| `Flower` | 8 deep lobes, d = 0.22 |
| `SoftBurst` | 10 rounded points, d = 0.14 with sharper peaks (|cos|^0.6) |
| `Arch` | top corners fully round, bottom radius 12 |
| `Blob` | organic: r(θ) = R·(1 + 0.06 sin 2θ + 0.05 sin 3θ + 0.03 cos 5θ), normalised to the box |
`ShapeBadge` (control): a shape filled with a tone container and centred content (icon 18, or a short value).

### Tones (one per widget and per plugin entry)
Four tones: Olive (`Primary.Container`), Steel (`Secondary.Container`), Lavender (`Tertiary.Container`), Neutral. A widget's tone is
fixed by a stable hash (FNV-1a) of its key modulo 4, so it never changes when widgets move. Each tone carries its badge shape and
hero shape: Olive = `Cookie9` / `Pill`, Steel = `Flower` / `Arch`, Lavender = `SoftBurst` / `Squircle`, Neutral = `Cookie4` / `Pill`.

### Typography (Segoe UI Variable; the clock alone uses Detox Clock, a fat-face display font; numbers tabular)
| Style | Size / line | Weight | Use |
|-------|-------------|--------|-----|
| `Text.Display` | 32 / 40 | Bold | page title |
| `Text.Hero` | 40 / 44 | **Detox Clock**, figures only (`HeroNumber`: "1 h 30 min" -> "1:30"; unit words sit beside the shape in `Text.Subtitle`) | widget and plugin hero value |
| `Text.Title` | 22 / 28 | SemiBold | dialog title |
| `Text.CardTitle` | 15 / 20 | SemiBold | heading of a panel or widget |
| `Text.Section` | 13 / 18 | SemiBold, secondary | label above a grouped list |
| `Text.Body` | 14 / 20 | Regular | body, row titles, control labels |
| `Text.Subtitle` | 13 / 18 | Regular, secondary | one muted line under a title |
| `Text.Caption` | 12 / 16 | Regular, secondary | captions, axis, badges |
| `Text.Clock` | 120 / 98 on the dashboard | **Detox Clock** (own digits-only face derived from Bodoni Moda, SIL OFL; generated by `eng/clock-font`, bundled in `Blocker.UI.Controls/Fonts`) | session clock, the one display face |
No other font sizes. Buttons: 14 SemiBold (Default/Large), 13 SemiBold (Small).

### Spacing and size
- 4 px grid. Spacing steps: 4, 8, 12, 16, 20, 24, 32, 48. Every margin and padding is a sum of these steps.
- Control heights: **Small 32**, **Default 40**, **Large 48**. Every button, input, segmented control, combo, number box and chip in
  one row has the same height and is centred on the same line (the layout audit checks it).
- Page: padding 40 left/right, 32 top, 32 bottom; title to content 24; between sections 32; section label to its panel 8.
- Sidebar 240 wide, padding 12; nav items 40 high, capsule, icon 20, icon to label 12; group gap 16.
- Grouped list rows: 56 high (48 compact), padding 20, separator inset 20.
- Radius: 10 Small, 14 inputs and tracks, capsule for buttons, chips, switches and nav items, 24 panels, 28 widgets and dialogs,
  16 menus.

## Components (Expressive Glass)
- **Glass panel** (`Blocker.Panel`, `Blocker.Glass`): `Glass.Fill`, 1 px `Glass.Stroke`, radius 24, padding 20. Widgets radius 28 with
  `Glass.Shadow`. Never glass inside glass: content inside a panel uses tone containers or `Glass.FillStrong` only.
- **Buttons**: capsules. Filled = `Accent` face, `Text.OnAccent` text (the one main action of a view). Tonal = `Glass.FillStrong`
  face, `Glass.Stroke` edge, primary text (everything else). Text = no face, `Accent.Text`, hover `Bg.Hover`. Outlined (warning,
  destructive confirm) = 1 px `Border.Strong`. Hover adds 6 % white, pressed 10 % and scale 0.96, disabled 38 %. Side padding 24
  (16 Small, 28 Large).
- **Icon buttons**: circles 40 (32 Small); toggled icon buttons become `Cookie9` in `Primary.Container`.
- **Inputs**: `Glass.FillStrong`, `Glass.Stroke` edge, radius 14, padding 16; focus = 3 px `Focus.Ring` outside.
- **Stepper**: a radius-14 `Glass.FillStrong` track holding − | + (each 36 wide, flush right) with a hairline between.
- **Segmented control** (Material 3 Expressive button group): `Glass.FillStrong` track radius 14, padding 4; the selected segment is
  a capsule thumb in `Secondary.Container` with `On.Secondary.Container` text and a leading check 14, sliding between segments.
- **Switch** (Material 3): 52 × 32 capsule. Off: `Glass.FillStrong` track, 2 px `Text.Muted` outline, 16 thumb `Text.Muted`.
  On: `Primary.Container` track, 24 thumb `Accent` carrying a 14 check in `Text.OnAccent`. The thumb grows and slides.
- **Checkbox**: 20 square, radius 6; off: 2 px `Text.Muted` edge; on: `Accent` face, `Text.OnAccent` check. Task toggles in plugins use
  the round variant (`Circle`, 22).
- **Chips** (radio choices): height 32, radius 10, `Glass.FillStrong`; selected = `Secondary.Container` face + leading check.
- **Nav sidebar**: `Glass.Fill` at 3 % over the blobs, no right border; selected = `Primary.Container` pill, `On.Primary.Container`
  icon and text; hover `Bg.Hover`. The app mark sits in a 28 `Cookie9` `Accent` badge.
- **Grouped list**: rows in one glass panel; each row may lead with a 32 `ShapeBadge` (tone by section) holding its icon where the
  row already has an icon; no new icons are added.
- **Widgets**: glass radius 28, padding 20. Header: icon in a 32 badge (widget tone and badge shape) + `Text.CardTitle`. The first
  `UiStat` is the hero: caption label, then the value in `Text.Hero` inside the tone's hero shape (container colour, height 56,
  padding 20 sides, `On.*.Container` text), then the detail line. Further stats are compact rows.
- **Progress** (Material 3 Expressive): active part a wave (stroke 4, amplitude 3, wavelength 28, round caps) in `Accent.Bar`,
  a 4 px gap, then a flat 4 px track `Glass.FillStrong` with a 4 px stop dot at the end. Indeterminate = the wave drifts.
- **Session clock**: hours stacked above minutes in `Text.Clock` ("18" over "02", idle "00" over "00"), seconds as a tabular
  `Text.Caption` line under them. One `Cookie12` face (`SessionRing`, 362, face `Glass.FillStrong`); its scalloped outline IS the progress
  track (8 px, `Border.Strong`): the `Accent.Bar` stroke starts at the top and runs clockwise along the edge, ending in a 14
  `Accent` head dot. Idle = no fill. No separate ring around the face.
- **Calendar month** (widget and page): days are 32 circles; today = `Cookie9` in `Accent` with `Text.OnAccent`; selected =
  `Primary.Container` circle; days with events carry a 4 dot below; weekday headers `Text.Caption`.
- **Charts**: bars are capsules (full radius), donut segments capsule-ended, the highlighted datum `Accent.Bar`, others the greys.
- **Menus and popovers**: `Bg.Raised` at 96 %, `Glass.Stroke`, radius 16, padding 6, items 36 high radius 10, `Glass.Shadow`.
- **Dialogs** (Material 3): `Bg.Raised`, `Glass.Stroke`, radius 28, padding 24, `Text.Title`; buttons right-aligned 8 apart (Filled
  main, Text cancel); `Scrim` behind.
- **Snackbar**: `Bg.Raised`, `Glass.Stroke`, radius 16, padding 14 20.
- **Scrollbar**: 6 px thumb `#FFFFFF` 20 %, no track, 8 px on hover.

## Hierarchy
- Text tones carry hierarchy: primary and secondary; muted for placeholders and disabled.
- Colour comes from tone containers on shapes (badges, hero values, selected states), never from large coloured backgrounds,
  coloured borders or coloured body text. `Accent` faces only on the one filled button, switch thumbs, checkboxes, today and the
  ring head.

## Icons (Expressive set)
- One in-house set, drawn for this style: 24 px grid, stroke 2 with round caps and joins, soft geometry (corner radius >= 2 on every
  turn, circles and capsules as building blocks), one optional filled accent dot or blob per icon, no inner detail lines. Active / selected
  icons switch to the filled variant (the same silhouette filled, details knocked out).
- Icons live in `ShapeBadge`s: widget headers, grouped-list rows, plugin entries, dialog heads, empty states, snackbars and the nav
  (selected item). Badge = tone container + `On.*.Container` icon at 18 (badge 32) or 24 (badge 44).
- Still never on text buttons, inside running text, or as decoration without meaning.

## Amount of text
- One title and at most one muted line per item. No helper paragraphs, first-run sentences, or headings that repeat what is visible.
- Labels are short verbs or nouns ("Pick a tile", "Update to 1.5.9"). Explanations go into tooltips or the docs, not the canvas.

## Dialogs and notices
- All dialogs are in-app and themed (`Scrim` overlay, raised card radius 28, padding 24, capsule buttons right-aligned,
  8 apart). No OS message boxes.
- Notices are quiet: a small ghost pill or a faint note box, never a banner, coloured dot or toast with colour.

## Motion (Expressive)
- Timings and curves come from `Motion` (`Blocker.Motion.*` in XAML): fades 120 ms, moves 180 ms, entrances 280 ms, exits 160 ms,
  scene turns 320 ms. Two families: **effects** (opacity, colour) use plain ease-out; **spatial** (position, size, scale, shape) use the
  Expressive spring: critically damped feel with one small overshoot (<= 4 %, settles within the duration). No multi-bounce.
- Entrances: pages rise 16 px and fade in; their panels and widgets follow in a stagger of 30 ms each (at most 8 staggered); dialogs grow
  from 92 % with the spring; menus unfold from their anchor (scale Y 0.9 -> 1).
- Shapes are alive: a `ShapeBadge` morphs to its next shape on hover (cookie -> flower, pill -> squircle; the polar radius functions
  are interpolated, 280 ms spring) and back on leave; pressed buttons squash to 0.96 and their corner radius tightens; toggled icon
  buttons morph circle -> `Cookie9`. wavy progress
  drifts its wave while active; today's cookie in calendars turns 30° on hover.
- Selection moves: the nav pill, the segmented thumb and the switch thumb slide with the spring; a ticked checkbox draws its check
  (stroke reveal, 180 ms); numbers in hero values and the clock roll (each changed digit slides up 8 px while cross-fading).
- Control states animate through VisualStateManager transitions, never trigger setters, so a re-rendered control lands in its state
  without replaying; plugin toggles keep their control across re-renders so the change itself animates.
- Loading lists show placeholder shapes with one soft sweeping light (`SkeletonPlaceholder`), not a spinner; refreshed content dims
  while busy and settles back in (`Motion.Busy`). Continuous motion (clock rotation, wave drift) pauses when the window is hidden or
  minimised. With Windows animations off everything lands at once and nothing loops.

## Judging appearance requests (agents)
A report about looks ("ugly", "remove the orange", "remove all icons") is a design request, not a bug. Decide in this order:
1. It contradicts `.claude/autofix/DECISIONS.md` -> do not change it; answer with the decision (`NOT_A_BUG: conflicts with decision ...`).
2. It follows from this file or a decision (removes colour, icons, text, banners; makes something calmer or more neutral) -> implement
   it as the smallest change, keep automation names, add a test that pins the new look (theme token value, removed element, render
   scenario) and describe the before/after in the pull request.
3. It asks for something this file forbids (more colour, decorative icons, more text) or is ambiguous about what or where -> ask the
   reporter one concrete question on the issue (`autofix:needs-info`), never guess.
