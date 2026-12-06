# Motion and interaction audit (2026-12)

Source review only: Wine was not available, so no render or filmstrip was inspected. Verify with
`eng/render.sh --only anim-shell-nav,anim-settings-click,anim-cal-views,anim-goals-interact,forest-select,forest-move,dialog-confirm-closed`.
All durations and curves below come from `Motion`; nothing adds colour, icons or text (DECISIONS.md, STYLE.md).

Already good: one `Motion` set of durations and curves, reduced motion honoured, VSM transitions on buttons and toggles, skeleton sweep, widget reflow lift.

## High
1. Forest creatures jump a whole tile every 2 s step (`ForestLife.cs:220-250`, page redrawn at 1 Hz, `ForestPlugin.cs:329-333`). Send previous and next X/Z/heading and tween in `SceneElement` (~1.6 s, sine in-out; heading by shortest arc, ~240 ms).
2. Walk frames are sampled once per second (`ForestLife.cs:118` 20 fps clock vs 1 Hz redraw), which reads as flicker. Run the frame clock in `SceneElement` at 8-12 fps while visible.
3. The whole Forest scene is rebuilt each tick (`UiNodeView.cs:70-78`). Patch creatures only and reuse the projection.
4. Forest yaw drag stops dead on release (`SceneElement.cs:238-262`). Add inertia (exponential decay, tau ~120 ms) and keep free turning.
5. Forest hover highlight pops (`SceneElement.cs:250-258`). Ease hover alpha in over 120 ms and out over 160 ms, including on mouse leave.
6. The Forest scene has no keyboard focus or focus visual. Make it focusable, draw the focus ring, use arrows for the tile cursor and Q/E to turn.
7. Page transitions are enter-only (`MainWindow.xaml.cs:33-37`). Fade the outgoing page over 120-160 ms (ease-in) and start the incoming one ~60 ms later.
8. The navigation selection fades instead of sliding (`Blocker.xaml` ~790-799). Use one shared pill that translates over 180 ms with ease-out.

## Medium
9. Press-in is 120 ms, the same as release (`Blocker.xaml:356-369, 437-450, 771-784`). Use 60 ms in and 120-160 ms out.
10. Check `RenderTransformOrigin="0.5,0.5"` on every press-scaled element. Use ~0.92 scale for small round icon buttons.
11. Toggle thumb: stay shrunk while pressed and land at 1.0 on arrival. Use 140 ms ease-in for off (`Blocker.xaml:955-969`).
12. Checkbox: border and fill at 120 ms, tick dash 60 ms later, uncheck at 120 ms (`Blocker.xaml:1127-1135`).
13. Dialog close has no exit animation (`Blocker.xaml:693-706`). Use `Exit` 160 ms ease-in fade, scale to 0.98 and a 4 px drop. Make `dialog-confirm-closed` an animated render.
14. In the dialog entrance, card opacity (180 ms) finishes before the scale (240 ms). Align the two.
15. Snackbar: rise 8 px and fade in over 240 ms, dismiss with a 160 ms fade, pause the timer on hover or focus.
16. Busy-off replays an 8 px rise on every refresh (`Motion.OnBusyChanged`). Only fade, and keep the rise for first load.
17. Stagger the first 6-8 children by 25-30 ms on first arrival only (`UiNodeView.cs:88`).
18. Skeleton to content: cross-fade over 180 ms, keep the footprint, and show the skeleton for at least ~250 ms.
19. Chart reveal: stagger bars by 15 ms (300 ms cap) and grow them from the baseline (`ChartReveal.cs:22,41`).
20. Chart hover: ease the brightness over 120 ms. Show the tooltip after ~150 ms and fade it out over 160 ms.
21. Calendar view switch: cross-fade 120 ms out and 180 ms in, with an 8 px slide in the direction of travel.
22. Calendar drag: snap to the slot over 120-180 ms. Esc cancel returns over 180 ms with ease-out.
23. Widget drop: ease the shadow and scale down over 160 ms. Settle after the reflow (`WidgetGridPanel.cs:129-132, 345-350`).
24. Goals: checkbox fill, then text fade and a left-to-right strike over 180 ms. Reflow move over 180 ms, progress width over 240 ms.
25. Smooth wheel scrolling: ~140 ms ease-out per notch, with accumulated delta.

## Low
26. The focus ring appears instantly (`Blocker.xaml:195-206`). Use a VSM `Focus` border with a 120 ms fade.
27. Use one focus ring style (2 px accent ring, 2 px gap) everywhere, and check high-contrast mode.
28. Tooltips: 500 ms initial delay, 120 ms fade, `BetweenShowDelay` 400 ms.
29. Disabled state snaps to 0.4 opacity (`Blocker.xaml:373, 454`). Use a 120 ms transition.
30. After a save, show an in-button check (120 ms cross-fade, reverts after ~1.5 s, no extra text).
31. Dialog start scale 0.98 instead of 0.96 for large cards (a taste call).
32. Update pill: progress width over 180 ms ease-out, state text cross-fade over 120 ms.
33. Reduced motion: stop Forest clouds and creature frames, and react to `SystemEvents.UserPreferenceChanged`.
34. Pause skeleton, clouds and creatures while minimised or hidden (`IsVisibleChanged`).
35. Unsubscribe `SceneElement`'s `CompositionTarget.Rendering` on `Unloaded` (`SceneElement.cs:154,175`).
36. `TurnTo` restarts from zero velocity when retargeted (`SceneElement.cs:147-148`). Continue with ease-out and make the duration proportional to the angle.
37. Reset the cursor to Arrow after a turn drag followed by mouse leave.
38. Block notice expand: height over 180 ms ease-out, extra rows fade in 60 ms later.
39. Settings armed state: 180 ms outline cross-fade.
40. Add a test that rejects `Duration` literals and easing functions outside the shared Motion resources in `Blocker.xaml`.

## Status (PR #58)
Done: 1, 2 (walk cycle steps once per redraw, calm activities breathe), 3 (redraws held while a button is pressed), 4, 5, 6 (arrows move a tile
cursor, Enter/Space click or pick, Q/E turn; cursor and focus survive redraws), 7 (incoming page rises from 0.3; a snapshot ghost was tried and dropped), 8, 9-12, 13 (FadingContentDialog), 14, 15
(PausableCountdown), 16-18, 25, 26, 29, 33-36, 40. Remote Desktop and the live Windows animation setting are honoured (`Motion.Enabled`).
Rules for new motion: `.claude/skills/csharp-ui-animations`.
