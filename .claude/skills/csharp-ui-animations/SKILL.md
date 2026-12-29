---
name: csharp-ui-animations
description: Principles, good practice and pitfalls for designing and implementing animations in C# (Avalonia) apps. Use when writing, reviewing or refactoring any animation, transition (Transitions, Animation, Motion.Animate), RequestAnimationFrame loop or motion resource.
---

# Animations in C# apps

When you design, write or refactor an animation, check every area below. In WindowsDetox all timings and curves come from
`src/Blocker.UI.Controls/Motion.cs` (`Blocker.Motion.*` resources in XAML); `ThemeMotionTests` enforces that for `Blocker.axaml`.

## 1. Performance and rendering (GPU vs CPU)
- **Avoid layout passes:** do not animate properties that move or resize other elements (`Width`, `Height`, `Margin`, `Padding`)
  unless unavoidable. Animate render transforms (`Scale`, `Translate`, `Rotate`) and `Opacity`, which are hardware accelerated.
- **Never block the UI thread:** helper computation around an animation must not load the UI thread, or frames drop.
- **Native mechanisms over hand-written loops:** prefer the framework's animation system (property `Transitions`
  in control themes, `Motion.Animate`, `Motion.Follow` with a `MotionSpring` for movement in space; both share `MotionFrames`) to custom timers that set properties in a loop.

## 2. Time, sync and smoothness
- **Hardware independence (delta time):** never base progress on frame counts or `Thread.Sleep`. A custom loop uses real elapsed
  time (`RenderingEventArgs.RenderingTime`, `Stopwatch`, `TimeProvider`) synced to `CompositionTarget.Rendering`.
- **Frame rate and buffering:** aim for the display refresh rate (60+ FPS); in WinForms use `DoubleBuffered` against flicker.

## 3. UX and feel
- **Easing:** avoid linear motion. Ease out for things that appear, ease in for things that leave, ease in-out for state changes.
- **Short durations:** UI transitions support navigation, they never delay it: 150-300 ms for most.
- **Purpose:** an animation informs (state change, error, direction of travel); it does not merely decorate.

## 4. Lifecycle and edge cases
- **Interruption and overlap:** expect a second click mid-animation, a closed window or a changed view. Cancel the previous
  animation cleanly (a new `Motion.Animate` on the same property replaces the running one, `Motion.Follow` also keeps its speed, `Motion.Stop`, a `CancellationToken`) before the next.
- **Leaks:** when a view closes or an animation ends, stop timers, dispose resources and detach handlers (`Completed`,
  `CompositionTarget.Rendering`, `Unloaded`).
- **Consistent end state:** after an interrupted or finished animation, visibility, position and `IsEnabled` match the logical state.

## 5. Architecture
- **Animation lives in the view only:** view models and domain code expose state or events; the view reacts with animation.

## 6. Accessibility and environment
- **Reduced motion:** honour the Windows setting (animation effects off): durations become 0 and changes are instant (`Motion.Enabled`).
- **Low-performance environments:** remote desktop, VMs and weak devices; animations must never make the app unusable when FPS drops.
