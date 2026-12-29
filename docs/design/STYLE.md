# Visual style: frosted glass over a mountain lake

Owner decision, 2026-12-29 (`.claude/autofix/DECISIONS.md`). One misty mountain lake lies behind the window; everything the user reads or
clicks sits on panes of frosted glass that blur it. Calm, classic, monochrome teal-ink. One smoked dark pane per page gives the eye an anchor.
How to work on the look: `.claude/skills/visual-redesign`. All tokens and controls on one image: render scenario `components`.
`s1.png`, `s2.png`, `s3.png`, `s4.png` are the owner's palette references of the earlier dark theme, kept as history.

## Glass
| Material (`Glass.Material`) | Look | Use |
|---|---|---|
| `Paper` | milky glass, blurred landscape + 56 % white | every panel, widget, sidebar, dialog, snackbar |
| `Mist` | clearer glass, + 50 % white | the face of the session dial |
| `Ink` | smoked blue-slate glass `#14232C` -> `#37525F`, light text | **at most one card per page**: Focus today, Focus 14 days |
| `Glass.Clear` + `SessionHaze` | clear pane, sharp landscape, white haze behind the text | the session card only |

- The frost is baked, not live: `frost-*.jpg` are blurred copies of `landscape.jpg`, and `Glass` aligns the copy with the landscape behind each
  pane. Never use a `BlurEffect` on live content. Regenerate with `eng/look/landscape.py` and `eng/look/frost.py`; the latter fails when text
  contrast on any spot drops below 4.5:1.
- Windows without a landscape (block notice, toast) use the brush `Blocker.Glass.Paper`; the installer draws both pictures itself.
- A pane has a 1 px `Glass.Rim` (lit from the top left), radius 24 and `Shadow.Card` with an inner highlight.
- Never glass inside glass: controls on a pane use `Fill`, `Glass.Button` or `Bg.Hover` (translucent white).
- No text directly on the landscape except page titles and the page's one-line subtitle.
- An ink pane switches its content to the `Dark` palette (`UiSurface.Ink`, `WidgetSurface`). It is never flat black.

## Colour
Keys are `Blocker.<key>` in `Themes/Palette.Light.axaml` (`Palette.Dark.axaml` holds the same keys for ink panes). No literal colours in views.
| Key | Value | Use |
|---|---|---|
| `Text.Primary` / `Secondary` / `Muted` | `#10181C` / `#303E46` / `#35434B` | 8.9 / 5.5 / 5.1 : 1 on the darkest spot of paper |
| `Accent`, `Primary.Container` | `#10181C`, gradient `#1D292F` -> `#10181C` | main button, selected nav item and segment, today, checked box |
| `Fill` / `Glass.Button` / `Bg.Hover` | white 45 % / 70 % / 25 % | inputs / secondary buttons / hover |
| `Bg.Selected` | ink 10 % | selected row or tile |
| `Border.Strong` | `#55666F` | control edges |
| `Chart.Bar`, `Chart.Area` | translucent slate | ordinary bars, area under a line |
| `Heat.Low` -> `Heat.High` | ink 8 % -> ink | heatmap: empty is a faint dent in the glass, more is always darker, never lighter than the pane |
| `Danger` / `Success` / `Warning` | `#A4383C` / `#33614D` / `#41575F` | status only |

No orange controls, no second accent. The peach light in the sky belongs to the picture only.

## Type
Figtree (SIL OFL, bundled), tabular figures wherever a number changes. Display 30 Medium (page title), Title 22 Medium, CardTitle 16 SemiBold,
Body 14 Medium, Subtitle 13, Caption 12. Figures: Hero 52, Figure 36, the clock, all **Light**; the unit follows in Caption size.

## Size
4 px grid. Page padding 24, gaps between panes 16, pane padding 20 (widgets 24). Control heights 32 / 40 / 44. Radius: 10 small, 12 inputs,
16 menus, 24 panes, 28 dialogs, capsules for buttons and switches.

## Session dial (`GlassDial`)
The signature of the app: a round pane of mist glass, white bezel, 60 fine ticks, an ink arc from twelve o'clock with a bead at its end,
hours:minutes in light figures, seconds underneath. Idle it shows the planned length and no arc.

## Widgets
- One header row drawn by the host (`WidgetHeader`): the widget's title and at most one extra on the right. A leading `UiStatTile` or titled
  chart gives the title, a leading unlabelled `UiProgress` becomes a ring, a leading `UiMonthGrid` puts its month and arrows there. No icon.
- One figure or one picture per widget, then short rows. Charts in widgets have no axis; values stand on the bars.
- One widget on the dashboard is ink.

## Pages
- The host wraps loose nodes of a plugin page into a shared pane; every section with its own title is a `Ui.Card`.
- A grid of only `UiStatTile`s becomes a row of large figures (Insights). Do not repeat those figures in the subtitle.
- Section titles are inside their pane, above the content.

## Icons
Outline, 24 px grid, stroke 2, round caps; filled when selected in the sidebar. The app mark is a crescent; `app.ico` comes from `eng/look/icon.py`.
No icons on text buttons, headings or in running text.

## Text
One title and at most one muted line per item. No helper paragraphs or headings that repeat what is visible. Explanations go into tooltips.

## Dialogs and notices
Dialogs are in-app paper panes over `Scrim`, buttons right-aligned, main one ink. Notices are small quiet panes, never coloured banners.

## Motion
Timings and curves come from `Motion` (`Blocker.Motion.*`): fades 120 ms, moves 180 ms, emphasis 240 ms, exits 160 ms; spatial moves use the
soft spring. Panes rise and fade in with a 30 ms stagger; the dial's arc sweeps in; digits roll; the nav pill and segment thumb slide.
Nothing loops while idle. With Windows animations off everything lands at once.

## Judging appearance requests (agents)
A report about looks ("ugly", "remove the orange", "remove all icons") is a design request, not a bug. Decide in this order:
1. It contradicts `.claude/autofix/DECISIONS.md` -> do not change it; answer with the decision (`NOT_A_BUG: conflicts with decision ...`).
2. It follows from this file or a decision (removes colour, icons, text, banners; makes something calmer or more neutral) -> implement
   it as the smallest change, keep automation names, add a test that pins the new look (theme token value, removed element, render
   scenario) and describe the before/after in the pull request.
3. It asks for something this file forbids (more colour, decorative icons, more text) or is ambiguous about what or where -> ask the
   reporter one concrete question on the issue (`autofix:needs-info`), never guess.
