# Visual review and redesign plan (2026-12)

Status: review done, plan waiting for the owner. Basis: 17 local renders of v1.7.3 (15 stills, filmstrips of page entrance and
navigation), CI screenshots, `STYLE.md`. Not reviewed: real Windows window effects, tray, installer in motion, scaling above 100 %.

## Findings
### High
1. **Dashboard:** the idle clock is a 362 px shape showing "00 00". It fills the first screen and says nothing; in the CI window
   (986 x 653) every widget is below the fold.
2. **Clock:** the display face has blob-like digits that are slow to read, hours and minutes are stacked without a separator, and the
   scalloped edge hides how much time is left.
3. **Depth:** cards barely differ from the canvas (`#151A17` on `#0C110E`, contrast 1.1:1), so every screen reads as one dark surface.
4. **Widgets:** no shared composition. Goals is half empty, Insights is two tall bars on a cut axis, Calendar opens with an unexplained
   empty bar. No widget gives its answer at a glance.
5. **App limits:** the selected app's name is cut off at the bottom; the disabled Save label is close to unreadable.
### Medium
6. **Badge shapes** (cookie, flower, burst) vary by hash, not by meaning; plugin rows show the same icon in four shapes.
7. **Two selection styles:** light grey with a check in Session setup, dark grey without one in Calendar.
8. **Hierarchy:** "Remove", "Clear" and "Edit" use the same accent as the main action. "End session" is the bright button in a dialog
   that should slow the user down.
9. **Empty band** of about 60 px above every page title.
10. **Session setup:** six control styles in one panel; the summary chips "5" and "4" have no label.
11. **Plugins:** the hover list covers the next two rows.
### Motion
12. Hover morphing of badges and the drifting progress wave run without telling the user anything; they pull attention in an app meant to
    protect it.
13. Page entrance, sliding navigation pill and reduced-motion support are sound and stay.

## Direction: Classic Ink
| Reference | Borrowed |
|-----------|----------|
| 5, 3 | floating white sidebar, black selected pill, mix of black, white and open cards, thin charts |
| 4 | calm grey light, soft edges, light large figures |
| 9 | one mist gradient (teal to sand) on the main card and at most one widget; no orange, no cartoon icons |
| 6 | the clock: an ink ring painted in strands |
| 7 | ridge line and its reflection behind the clock |

- **Clock "Eclipse":** a white disc with "1:12" in light figures; the ink stroke grows with elapsed time and ends in a dot. Idle shows the
  planned length inside a thin ring.
- **Type:** Figtree (SIL OFL), bundled, replaces Ouroboros and the system font. **Colour:** ink `#10181C`, white, fog greys.

## Plan
1. Tokens, font, `STYLE.md`, superseded entries in `DECISIONS.md`.
2. Shared controls: buttons, inputs, switches, segments, chips, menus, dialogs, icons without shape badges.
3. Shell: background, floating sidebar, title area.
4. Dashboard and the Eclipse clock (idle, session, pass, narrow).
5. Widgets and plugin renderers: Calendar, Goals, Insights, charts, heatmap.
6. Session setup, App limits, Plugins, Settings, plugin pages; findings 5, 10, 11.
7. Block notice, installer, tray icon, app icon.
8. Motion: remove morphing and the wave; ink stroke reveal, chart reveal, selection slide.
9. Forest is not packed into the installer; its source stays. Tests, README and site follow.
10. Review rounds against the references, full tests, slopwatch, layout audit.

Each step is one commit, rendered and tested. Nothing is pushed or released without the owner.

## Decisions this would replace
Dark canvas, pistachio accent, Ouroboros, "Expressive Glass" shapes and motion, widgets without figures, grey-only heatmap on dark.
Kept: no orange, little helper text, no icons on text buttons, in-app dialogs, 16-column widget grid, calm session controls.
