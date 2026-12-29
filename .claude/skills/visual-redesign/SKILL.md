---
name: visual-redesign
description: >-
  Working rules for changing how WindowsDetox looks: review first, one visual idea, tokens before views, render every
  state, judge against the owner's references. Use before any theme, layout, widget, clock, icon or motion change.
---

# Visual redesign: how I work

`docs/design/STYLE.md` holds the values, `/ui-render` the harness, `/csharp-ui-animations` the motion rules. This skill holds the method.

## 1. Look before touching
- Open the owner's reference images and render the current screens (idle, session, pass, narrow, dialogs, block notice, filmstrips).
- Write down what is wrong as `screen -> problem -> effect on the user`. A finding without a visible effect is taste: leave it out.
- For each reference, name what is borrowed (structure, light, contrast, type) and what is not. Never copy a layout that has no matching
  feature in the app.
- Compare with `.claude/autofix/DECISIONS.md`. A change that reverses an entry is listed for the owner, who confirms it first.

## 2. Decide the direction on one screen
- Show one mock-up of the dashboard with real app data and labels, and wait for the owner before changing production code.
- One signature element per window (the session clock). Everything around it stays quiet.
- Every number, label and control on a mock-up exists in the app or is named as new work.

## 3. Build in this order
1. Tokens in `Themes/Blocker.axaml`, 2. shared controls, 3. shell and navigation, 4. dashboard and clock, 5. widgets and plugin
renderers, 6. remaining pages, 7. dialogs, block notice, installer, tray, 8. motion.
- Each step builds, passes tests and is rendered before the next one starts. One commit per step.
- No literal colour, size or duration in a view; add or change a token.
- Remove the replaced style in the same step. Two visual languages never ship together.

## 4. Quality bar for every screen
- **Hierarchy:** squint at a 25 % thumbnail; the main action and the main value are still obvious.
- **Contrast:** text at least 4.5:1, large text and control edges 3:1, measured on the real surface behind it.
- **Alignment:** shared left edge, 4 px grid, one height per control row, optical centring of digits and icons.
- **Density:** no empty band above a title, no card that is mostly empty, no text cut off at 900 px width.
- **Type:** one family, few sizes, tabular figures wherever a number changes.
- **States:** rest, hover, pressed, focus, disabled, empty, loading, error, long text, session active, session locked.
- **Motion:** explains a change, comes from `Motion`, ends in the same state when interrupted, is off with Windows animations off.

## 5. Judge honestly
- View the render at full size, then beside the references. Name the three weakest things, fix them, render again; at least two rounds.
- Compare before and after with the same scenario and window size.
- Run unit tests, layout audit and slopwatch. A test that pins the old look is updated only when the owner approved the new look.
- Report what was not checked (real Windows blur, tray, high contrast, scaling above 100 %).
