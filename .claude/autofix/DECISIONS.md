# Owner decisions

Binding product and design decisions of the repository owner. Every session reads this before changing anything visible; the
verifier rejects changes that undo an entry. Newest first. Added by the owner, or by the autofix release step when the owner states a
decision in an issue comment (`<owner-comment>`), always with the issue number. Only the owner removes or changes an entry.

## Design
- On macOS the window buttons (minimize, maximize, close) sit at the top right, drawn by the app as small icon buttons; the
  system traffic lights are hidden because they covered the logo. (owner, 2026-12-17)
- Widgets are not redesigned into visual-only (no data text); hero numbers keep the Ouroboros display face decided on 2026-12-13.
  (agent for owner, 2026-12-17; #67)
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
- WindowsDetox also runs on macOS, Android and iOS (owner asked for the port, 2026-12-17). The agent decided, recording each choice:
  views move into the portable `Blocker.UI.Shell` and every platform is a thin head (ADR 0007); blocking uses only each OS's
  sanctioned mechanism and shows "protection degraded" instead of pretending (ADR 0008); off Windows the engine runs in the app
  process on phones while macOS keeps a root daemon like Windows, and phones run only the Bundled plugins, compiled in (ADR 0009);
  the owner-requested platform research (`docs/audits/2026-12-platform-research.md`) was followed except for its up-front enforcer
  port (ADR 0008); platform builds live in their own workflow, unsigned, never
  released until the owner adds Apple/Play credentials (ADR 0010). Windows behaviour and the installer stay unchanged.
  (agent for owner, 2026-12-17)
- The product keeps the name WindowsDetox on every platform; a rename is the owner's call (ADR 0003). (agent for owner, 2026-12-17)
- Off-Windows heads run as a preview until their engine exists: empty, in-memory data, a "(preview)" title, and a Session start
  that is refused with "Blocking is not available on this platform yet"; a preview build is never published as a release.
  (agent for owner, 2026-12-17)
- A version released from a session branch (1.6.x and 1.7.0 came from PR #60/#61) is merged into main before the next autofix run;
  the loop fixes only code on main, and reports against unmerged UI go to needs-human until then. (agent for owner, 2026-12-17; #62-#65, #67)
- Restricting settings to "only stricter" changes (#69) and the network loss under full blocking (#70) change enforcement (Policy, WFP):
  they get their own owner session with a Windows VM, never an autofix. (agent for owner, 2026-12-17)
- After a requested change is green, merge it and release a new version with everything asked for; do not wait for another go-ahead. (owner, 2026-12-02)
- Releases go out only from a green ci run; the version in every release file must equal the tag. (#19)
