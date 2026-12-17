# Other platforms are thin heads over one portable UI shell

The views, view models, behaviors and window-mode services move out of `Blocker.UI` into a portable `net10.0` library,
`src/Blocker.UI.Shell`, which keeps the `Blocker.UI.*` namespaces (so XAML `using:` lines, UI Automation names and `tests/human`
stay valid) and grants the same `InternalsVisibleTo` as before. `Blocker.UI` keeps its assembly name (ADR 0003) and becomes the
Windows head: `Program`, `App`, the agent (`Agent/`, `Native/`) and the named-pipe connection. Each other platform gets a head
project that only picks the Avalonia lifetime and the `IServiceConnection`: `src/Blocker.App.macOS` (plain `net10.0`,
`Avalonia.Desktop`, no workload, so it stays in `WindowsDetox.slnx` and builds on Linux and Windows), `src/Blocker.App.Android`
(`net10.0-android`) and `src/Blocker.App.iOS` (`net10.0-ios`). The two mobile heads need SDK workloads (and Xcode for iOS), so they
are not in `WindowsDetox.slnx`: `.github/workflows/platforms.yml` builds them by path, and `dotnet build WindowsDetox.slnx` keeps
working on a machine without workloads. Mobile single-view lifetimes host the shell's content as a `UserControl`; `MainWindow` stays
the desktop host.

## Considered options
- **Multi-target `Blocker.UI` (`net10.0-windows` + `net10.0`) with the Windows files excluded** - rejected: a WinExe with two
  target frameworks breaks `dotnet publish -r win-x64` in `eng/build-installer.sh` and mixes heads in one project.
- **Link the view files into each head (`Compile Include=..\Blocker.UI\Views\**`)** - rejected: XAML resources (`avares://`) are
  per assembly, and four compilations of one source tree drift.
- **A separate repository or MAUI** - rejected by ADR 0006 (one Avalonia UI, rendered headless on Linux).

## Consequences
- `avares://Blocker.UI/Resources/Shared.axaml` becomes `avares://Blocker.UI.Shell/Resources/Shared.axaml` (render tool, UI tests).
- A test of shell logic can now be portable; `tests/Blocker.UI.Tests` stays Windows-targeted until it is split.
- The product keeps the name WindowsDetox on every platform until the owner decides otherwise (renaming is an ADR 0003 question).
