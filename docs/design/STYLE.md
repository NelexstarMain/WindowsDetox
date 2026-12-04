# Visual style rules

Reference: `s1.png`, `s2.png`, `s3.png`, `s4.png` (calm, near-monochrome desktop app). Everything below is enforced in review.

## Surfaces
- One canvas colour. Content sits directly on it; no stat-tile rows, no card per section.
- Borders only on floating things (popovers, flyouts, menus, the block notice) and on inputs:
  1 px hairline, surface one step lighter than the canvas, radius 12 (popover) / 8 (control).
- Glass only on floating surfaces: translucent neutral fill + hairline edge. Never tinted.
- No decorative watermarks or background logos.

## Hierarchy without colour
- Two text tones carry hierarchy: primary (near-white) and secondary (~60 % grey). A third, disabled (~35 %).
- Selection = brighter text + subtle neutral surface (+ a checkmark where it is a choice). Never a coloured border or fill.
- Lists: icon (optional) + title + one muted subtitle line at most.

## Typography
- One sans-serif family everywhere, including numbers and the session clock (tabular figures). No monospace in the UI.
- Weights: regular for body, semibold for titles only. No all-caps captions.

## Accent (green) — a signal, not a decoration
- At most one accent element in view per screen region. If two compete, drop one.
- Allowed: status dot (session running, new/unread), checkmark of the selected option, toggle thumb when on,
  keyboard focus ring, the single highlighted value in a chart (today / current), thin progress of the active item.
- Not allowed: fills of buttons, tiles, chips, avatars, chart series, backgrounds, borders of selected items, large text.
- Charts: series in neutral greys; only the current/highlighted datum uses the accent.
- Primary button: near-white fill, dark text. Everything else is neutral.

## Icons
- Monoline, rounded caps/joins, uniform stroke (1.75 at 24 px), ultra-simple silhouette, no inner details.
- Only where they help scanning: navigation, plugin entries, popover options. Not on every heading, tile or button.

## Colour palette (dark theme)
- Neutrals carry everything: canvas, one-step-lighter surfaces, hairlines, primary/secondary/disabled text.
- Accent green: only the signals listed under "Accent". Warning: muted steel blue `#9DB1C4`. Never orange, never saturated red/yellow fills.
- Data and tags: muted, dark fills (see the calendar tag colours in `.claude/autofix/DECISIONS.md`); heatmaps grey to white.

## Amount of text
- One title and at most one muted line per item. No helper paragraphs, first-run sentences, or headings that repeat what is visible.
- Labels are short verbs or nouns ("Pick a tile", "Update to 1.5.9"). Explanations go into tooltips or the docs, not the canvas.

## Dialogs and notices
- All dialogs are in-app and themed (dimmed overlay, raised card, pill buttons). No OS message boxes.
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
