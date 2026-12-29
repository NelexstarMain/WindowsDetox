# Owner decisions

Binding product and design decisions of the repository owner. Every session reads this before changing anything visible; the
verifier rejects changes that undo an entry. Newest first. Added by the owner, or by the autofix release step when the owner states a
decision in an issue comment (`<owner-comment>`), always with the issue number. Only the owner removes or changes an entry.

## Design
- The look is **frosted glass over a misty mountain lake** (owner, 2026-12-29): light glass panes, dark teal-ink text and controls, Figtree
  with light figures, a round glass dial as the session clock, one smoked dark pane per page (never flat black). Widgets have one header
  without an icon and may show one large figure. In heatmaps empty cells are never lighter than the pane. Values: `docs/design/STYLE.md`.
  Supersedes every entry below about palette, accent, dark canvas, Ouroboros, Expressive shapes and badges, the scalloped clock, wavy progress,
  the heatmap colours (#13, #21), the calendar tag colours (#8), and "no data text or stat tiles in widgets" (#67). Still valid: no orange controls,
  almost no helper text, in-app dialogs, quiet update notice, the free widget grid, calm session controls, icons only where listed.
- Focus Forest is not part of the installer and is not installed by default; it stays in the repository as a separate plugin. (owner, 2026-12-29)
- Dashboard widgets are visual: no data text and no stat tiles or display-font numbers; data is drawn as progress, scenes, month
  grids and charts, and every widget grows with its card. Focus Insights keeps its 7-day bar chart. The compact second Calendar
  widget is removed. Supersedes the Ouroboros entry below for widgets; hero values elsewhere and the session clock keep it.
  (owner, 2026-12-17/18; #67)
- The dashboard is a 16-column grid: widgets move freely, a widget in the way moves to the nearest free place with its own size,
  resizing is smooth and snaps to cells. (owner, 2026-12-18; PR #95)
- Display face is Ouroboros (Velvetyne, SIL OFL), a free face close to Tan Rosebud, which the owner asked for (owner, 2026-12-13):
  hero values and the session clock use it; body text stays Segoe UI Variable. The canvas is a calm, almost flat dark neutral with
  much less colour (no visible grain or colour blobs). Light text never sits on a light fill: selected segments, nav items, chips and
  toggles use dark text on the light fill. Hero values are plain large text without a pill behind them.
- Colour is greyscale with one accent, pistachio `#C1DD91` (owner, 2026-12-12; the owner asked for the best-chosen values): neutral grey surfaces, text and tone containers (graphite,
  silver, smoke, neutral, with soft grey gradients), the canvas a barely visible grey glow, and the accent only on progress,
  the clock ring and its hour digits, the one filled button, switches when on, checkboxes, today and focus. The session clock's progress runs along
  the scalloped edge of its face, not on a separate ring. Supersedes the olive / steel / lavender tones below.
- Icons and motion follow "Expressive Glass" (owner, 2026-12-12): an in-house rounded icon set shown inside tone shape badges
  (widget headers, settings rows, plugin entries, dialogs, empty states, nav) and lively spring motion with shape morphing. This
  supersedes the "No decorative icons in plugins" entry for badges; icons on text buttons and in running text stay forbidden.
- Component language "Expressive Glass" replaces "Soft": Pixel / Material 3 Expressive shapes (cookie and flower badges, pills,
  arches, wavy progress, capsule calendar days, a scalloped session clock face) on frosted glass panels over a dark canvas with soft
  olive / steel / lavender colour blobs, across the whole app including plugin widgets. The palette is refined into Material You tonal
  roles (olive primary, steel, lavender, neutral containers); `docs/design/STYLE.md` holds the values. Earlier entries about button
  and pill shapes are superseded by it; the other colour entries below still hold. (owner, 2026-12-12)
- Forest keeps its asset graphics: every shop item shows a picture of what you buy (its model), never a name-only list. The world
  turns freely with a right-button drag, plus the quarter-turn buttons. (owner, 2026-12-02; conflicts with the name-only shop in #29)
- No orange anywhere. Warning tone is muted steel blue `#9DB1C4`; warning buttons are neutral outlines. (#15)
- Insights intensity heatmap is grey to white only: neutral `#262626` (empty) to `#F2F2F2`, interpolated in OKLab, no tint. (#13, #21)
- No decorative icons in plugins: no icons on text buttons, headings or tiles; only icon-only controls and the navigation keep them. (#20)
- Forest shows almost no helper text: no helper headers, shop titles or first-run sentences; the placing hint is "Pick a tile". (#20)
- Update notice: no green dot, no banner. One small ghost pill "Update to X" in the main window; progress, failure and "after the
  session" states sit in a faint note box. (#22)
- Every message and dialog is drawn by the app (themed in-app dialog: dimmed overlay, raised card, pill buttons). No OS-native message
  boxes; only file pickers, UAC and the tray menu stay native. (#23)
- Calendar colour tags are muted fills (Blue `#2F4156`, Green `#354A38`, Violet `#473A5C`, Red `#5A3338`, Grey `#44444B`). (#8)
- Session page is calm: small neutral pass pill, "Emergency exit" and "Break-glass code" as matching tonal buttons on one row. (#15)

## Product
- All user-report issues come from the owner: fix every bug and also implement requested features and changes (no NOT_A_BUG for a
  feature request), unless the request contradicts a decision in this file. (owner, 2026-12-17)
- Agents may add the tools and test infrastructure they need (new tools under `tools/`, test helpers, render and exploration
  scenarios), stating why in the commit; `eng/autofix` policy and CI stay protected. (owner, 2026-12-17)
- A version released from a session branch (1.6.x and 1.7.0 came from PR #60/#61) is merged into main before the next autofix run;
  the loop fixes only code on main, and reports against unmerged UI go to needs-human until then. (agent for owner, 2026-12-17; #62-#65, #67)
- During a session, app and website rules may only be changed to stricter ones (restrictiveness order in PR #89); other settings
  stay locked. Prepared as an autofix because the owner asked for it; the owner merges it. Supersedes the earlier agent entry that
  kept #69 out of the autofix loop. (owner run prompt, 2026-12-17; #69)
- Network loss while blocking (#70) needs a Windows VM or logs from "Report a problem": WFP filters were checked and only touch
  browsers; the proxy multi-address fix (PR #92) was rejected as not shown to be the reported cause. (agent for owner, 2026-12-18; #70)
- After a requested change is green, merge it and release a new version with everything asked for; do not wait for another go-ahead. (owner, 2026-12-02)
- Releases go out only from a green ci run; the version in every release file must equal the tag. (#19)
