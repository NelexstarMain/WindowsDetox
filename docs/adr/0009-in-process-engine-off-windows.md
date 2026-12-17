# Off Windows the engine runs inside the app, behind IServiceConnection

There is no Windows service to talk to, so a platform head hosts the same decision engine (`BlockerServiceApp` and its IPC handlers
in `Blocker.Core`) in its own process and gives the shell an in-process `IServiceConnection` that sends the same `IpcMethods` with the
same DTOs (`Blocker.Contracts`) straight to the handlers, without a pipe. The shell does not know which one it has. On Android the
engine lives in a foreground service of the app process (kept alive by the OS, restarted at boot); on iOS in the app plus the
`DeviceActivityMonitor` extension (the OS keeps shields in force while the app is not running); on macOS in the app process.
Until a platform's engine exists, its head uses the `PreviewServiceConnection`: it keeps what the user saves for the run, lists no
apps and no plugins, and refuses to start a Session with the reason that nothing can block yet (the window title says "preview").
Such a build is not released. The render tool's Windows-styled sample data stays in the tool: it is a review aid, not product data.

Plugins: runtime compilation (Roslyn emit + `AssemblyLoadContext.LoadFromStream`) is impossible on iOS (no JIT; App Store rule 2.5.2)
and against Play's rule on downloaded executable code, so off Windows only the Bundled plugins run, compiled into the head at build
time (as `tools/Blocker.UI.Render` already does) and executed in-process; installing third-party plugins stays a Windows feature.
macOS may later run `Blocker.PluginHost` as a child process; that needs no decision now.

## Considered options
- **A per-user daemon (LaunchAgent / Android remote process) with the Unix-socket `IpcServer`** - deferred: `IpcServer` already
  works on Unix domain sockets, but a second process adds lifecycle and signing work (macOS `SMAppService`) with no gain in
  protection on platforms where the user owns every process anyway.
