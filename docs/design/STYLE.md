# Visual style rules

Reference: `s1.png`–`s4.png` (calm, near-monochrome desktop app). Everything below is enforced in review.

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
