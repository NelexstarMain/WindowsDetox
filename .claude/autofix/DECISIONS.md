# Owner decisions

Binding product and design decisions of the repository owner. Every session reads this before changing anything visible; the
verifier rejects changes that undo an entry. Newest first. Added by the owner, or by the autofix release step when the owner states a
decision in an issue comment (`<owner-comment>`), always with the issue number. Only the owner removes or changes an entry.

## Design
- Widgets stay as they are: one tabular number in the UI sans-serif plus one muted label; no redesign into visual-only widgets.
  Only the wrong-looking number font is a bug. (agent for owner, 2026-12-17; #67)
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
- Session page is calm: small neutral pass pill, "Emergency exit" and "Break-glass code" as matching pills on one row. (#15)

## Product
- A version released from a session branch (1.6.x and 1.7.0 came from PR #60/#61) is merged into main before the next autofix run;
  the loop fixes only code on main, and reports against unmerged UI go to needs-human until then. (agent for owner, 2026-12-17; #62-#65, #67)
- Restricting settings to "only stricter" changes (#69) and the network loss under full blocking (#70) change enforcement (Policy, WFP):
  they get their own owner session with a Windows VM, never an autofix. (agent for owner, 2026-12-17)
- After a requested change is green, merge it and release a new version with everything asked for; do not wait for another go-ahead. (owner, 2026-12-02)
- Releases go out only from a green ci run; the version in every release file must equal the tag. (#19)
