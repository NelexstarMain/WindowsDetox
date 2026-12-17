# The desktop UI is Avalonia, not WPF

`Blocker.UI`, `Blocker.Stub` and `Blocker.UI.Controls` are built on Avalonia 12 (Fluent theme, dark variant, Skia) instead of
WPF and WPF-UI. The reasons: the UI renders headless on Linux (`Avalonia.Headless` + Skia), so screenshots, render reviews and UI
tests run in the Linux container and on ubuntu CI without Wine; `Blocker.UI.Controls` becomes a portable `net10.0` library whose
tests run everywhere; and the shell no longer depends on WPF-UI, whose navigation, dialog and snackbar controls we had restyled
almost entirely anyway. The price is a one-time rewrite of every view, style and custom-drawn element, and a framework whose
Windows accessibility (UI Automation) and text rendering differ slightly from WPF.

Kept on purpose: assembly, namespace and process names (ADR 0003), the `Blocker.*` resource keys, `Motion` timings, UI
Automation names used by `tests/human`, and the `UiNode` contract (plugins never see the UI framework). Win32 interop of the agent
(foreground hook, tray icon, idle detection) stays plain P/Invoke and does not go through Avalonia.

## Considered options
- **Stay on WPF** — rejected: renders only on Windows (or Wine), so every UI review and test needs a Windows runner or Wine.
- **Avalonia with FluentAvaloniaUI** — rejected: another third-party control library to restyle, the same coupling WPF-UI had.
- **Uno / MAUI** — rejected: no first-class Linux headless rendering for tests; MAUI has no Linux desktop.

## Consequences
- Keyed WPF `Style`s become keyed `ControlTheme`s (`Theme="{StaticResource Blocker.Button.Primary}"`); storyboards become
  Avalonia animations and transitions driven by `Motion`.
- Build telemetry of Avalonia's build services is opted out with `AVALONIA_TELEMETRY_OPTOUT=1` (no licence needed).
- `Avalonia.Headless.XUnit` targets xUnit v3 3.x; tests start their own `HeadlessUnitTestSession` instead.
