# On phones the engine runs inside the app; macOS keeps a daemon

macOS gets what Windows has: the Service runs as a root `LaunchDaemon` (`BlockerServiceApp`, `IpcServer` on a Unix domain socket with a
peer-credential check instead of the pipe DACL), and the shell talks to it with the existing `ServiceConnection`. Phones have no such
daemon, so the Android head hosts the same engine (`BlockerServiceApp` and its handlers in `Blocker.Core`) in a `specialUse`
foreground service of the app process and gives the shell an in-process `IServiceConnection` that sends the same `IpcMethods` and DTOs
straight to the handlers. On iOS the engine in the app only edits the desired state; the OS keeps shields in force through the
extensions while the app is not running (ADR 0008). The shell does not know which connection it has.
Until a platform's engine exists, its head uses the `PreviewServiceConnection`: it keeps what the user saves for the run, lists no
apps and no plugins, and refuses to start a Session with the reason that nothing can block yet (the window title says "preview").
Such a build is not released. The render tool's Windows-styled sample data stays in the tool: it is a review aid, not product data.

Plugins: runtime compilation (Roslyn emit + `AssemblyLoadContext.LoadFromStream`) is impossible on iOS (no JIT; App Store rule 2.5.2)
and against Play's rule on downloaded executable code, so off Windows only the Bundled plugins run, compiled into the head at build
time (as `tools/Blocker.UI.Render` already does) and executed in-process; installing third-party plugins stays a Windows feature.
macOS runs `Blocker.PluginHost` as a restricted child process like Windows (a sandbox profile instead of the low-integrity token).

## Considered options
- **macOS engine inside the app** - dropped: see ADR 0008 (quitting the app would end every block).
- **Android remote process with the Unix-socket `IpcServer`** - rejected: a second process of the same app gives no extra protection
  on a device where the user can force-stop the whole app.

## Consequences
- macOS registers the daemon with `SMAppService` (macOS 13+, user approval in Login Items), which needs a Developer ID signed app; until
  the owner has one, the daemon can only be installed by an administrator script for testing.
