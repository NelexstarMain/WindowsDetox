---
name: windowsdetox-plugins-authoring
description: >-
  End-to-end workflow for creating, testing, and bundling a WindowsDetox plugin
  (plugins/<PascalName>/ or standalone ZIP). Covers plugin.json, capabilities,
  BLKxxx static rules, storage, FakePluginContext tests, and BundledPluginTests.
---

# Plugin Authoring, Testing & Bundling

## 1. Layout & Package Limits
- **Bundled plugin (`plugins/<PascalName>/`):** keep files flat (no subfolders — `eng/build-installer.sh` zips top-level `.cs`, `.json`, `.md` files into `bundled-plugins/<id>.zip`, except folders in `NOT_BUNDLED` of `eng/bundle-plugins/bundle_plugins.py`):
  - `plugin.json` — manifest
  - `<X>Plugin.cs` — `IBlockerPlugin` entry + page/widget/settings classes + shared `abstract class XContribution : IUiContribution` storing `IUiSurface` and re-rendering on `store.Changed`
  - `<X>Store.cs` — bounded persisted records, in-memory cache, write-through persistence
  - `<X>View.cs` — pure aggregation/formatting (no state, no I/O)
  - `<X>Tests.cs` — public class, parameterless ctor, namespace `<X>.Tests`
  - `README.md` — stored keys, UI surfaces, capabilities, files
- **Standalone ZIP limits (`PluginPackageReader`):** `<= 5 MB` ZIP, `<= 50` entries, `<= 2 MB` unpacked, compression ratio `<= 100`, UTF-8, `.cs`/`.json`/`.md` only, path depth `<= 3` (`.claude/` ignored on upload).
- **Compiler globals:** ONLY `System`, `System.Collections.Generic`, `System.Linq`, `System.Threading`, `System.Threading.Tasks`. Add every other `using` explicitly (`System.Globalization`, `System.Text.Json`, `Blocker.Sdk`, ...). No NuGet packages.

## 2. Manifest (`plugin.json`, `<= 16 KB`, no unknown/duplicate keys)
Required: `id`, `name`, `version`, `author`, `sdkVersion`, `entryType`, `capabilities` (`[]` if none). Optional: `description`, `icon`.
- `id`: `^[a-z][a-z0-9-]*(\.[a-z][a-z0-9-]*){1,4}$` (2–5 segments, `<= 128`). Bundled plugins use `com.windowsdetox.<slug>`. Never rename `id` after release (it namespaces storage & IPC).
- `name` & `author`: `1–64` chars, no control chars. `description`: `<= 500` chars plain text.
- `version`: `major.minor.patch` (digits only). `sdkVersion`: `"1.0"`.
- `entryType`: `Namespace.Class`, public, implements `IBlockerPlugin`, public parameterless constructor.
- `icon`: SVG path data — mandatory when using `ui.page`, unique across bundled plugins (see [icon](../icon/SKILL.md)).

## 3. Capabilities (`PluginCapabilities`) — Minimum Necessary Only
`events.session`, `events.process`, `events.window`, `events.window.title` (privacy-sensitive, avoid), `events.idle`, `events.custom`, `intercept.process`, `intercept.window`, `tick`, `lockpolicy`, `ipc`, `ui.page`, `ui.dashboard`, `ui.settings`, `ui.blockscreen`, `network`, `session.start` (`context.Sessions`), `notify` (`context.Notifier`).
- Missing capability fails at compile time (`BLK008`) and runtime (`PluginCapabilityException`).
- Declared-but-unused capabilities fail `BundledPluginTests` assertions.

## 4. Hard Rules & Performance (`BLK001–BLK041`)
- Register extensions in `InitializeAsync` via `context.Extensions.Add(...)`; flush in `ShutdownAsync`. Separate classes if two interfaces share `RenderAsync` (e.g. `ISettingsSectionPlugin` + `IBlockScreenPlugin`).
- **Clock (`BLK025`):** ONLY `context.Time` (`GetUtcNow()`, `GetTimestamp()`, `GetElapsedTime`, `LocalTimeZone`). Never `DateTime.Now`/`UtcNow`/`Today`, `DateTimeOffset.Now`/`UtcNow`, `Stopwatch`, or `TimeProvider.System`.
- **Storage (`context.Storage`):** string values, keys `^[a-z0-9_-][a-z0-9._-]*$` `<= 128`, bounded retention/items, handle `PluginStorageException` over `QuotaBytes` (`Logger.Warn`). Load once at start, sanitize corrupt stored values, write through on change; **never** read storage in `RenderAsync`.
- **Denied APIs:** file system (`BLK020`), `Process` (`BLK010`), `Environment` except `NewLine` (`BLK022`), `Thread`/blocking waits (`BLK023`/`BLK024`), reflection invoke (`BLK012`), `Console` (`BLK041`), `dynamic` (`BLK006`), `async void` (`BLK007`), `unsafe`/P/Invoke (`BLK001`/`BLK013`), raw sockets (`BLK030`).
- **50 ms budget (`BlockerSdk.CallbackBudgetMilliseconds`):** render only from cached snapshots; slow work belongs in `ITickListener` or `InitializeAsync` (`1 s` warm-up budget).
- **Action & IPC validation:** Action ids `^[A-Za-z][A-Za-z0-9_-]{0,63}$` (unique per tree, slug-prefixed, hyphenated, NO dots/spaces). Parse suffixes with `NumberStyles.None, CultureInfo.InvariantCulture`. IPC methods `^[a-z][A-Za-z0-9]{0,63}$`, untrusted payloads `<= 64 KiB`. After mutations, raise `Changed` and call `IUiSurface.RequestRender()`.

## 5. Mandatory Plugin Tests (`FakePluginContext`)
`using Xunit; using Blocker.Plugin.Testing;`
- Only `[Fact]` and `[Theory]` + `[InlineData]` (no `Skip`, `Explicit`, `MemberData`, fixtures, or `async void`). Timeout: `5 s`/test, `60 s` total.
- Use `new FakePluginContext(pluginId, capabilities)` (`FakeTime.Advance`, `FakeSession.Current`, `Storage`, `Logger.Entries`, `PublishAsync`, `InvokeIpcAsync`, `TickAsync`, `RenderAsync`, `SendActionAsync`, `RenderRequests`, `PluginTestData`).
- Cover: missing capability (`PluginCapabilityException`), registration list, storage round-trip & corrupt data sanitization, all valid/invalid actions, empty & limit states, day rollover, UI tree validation.

## 6. Bundling & CI Verification
1. Add the new id to the shipped list in `eng/bundle-plugins/test_bundle_plugins.py`, then update `tests/Blocker.Core.Tests/Plugins/BundledPluginTests.cs`:
   - Extend `Assert.Equal(["Calendar", "FocusForest", "FocusInsights", "GoalsTasks"], folders)` in ordinal order.
   - Add `<Name>_passes_every_install_stage_and_all_of_its_tests` verifying `Ready` stage, exact capabilities, unique valid icon, and minimum passed test count (`Calendar >= 330`, `FocusForest >= 60`, `GoalsTasks >= 25`, `FocusInsights >= 20` as baselines).
   - Note: on first service start, `InstallBundledPluginsAsync` records installed zip filenames in `%ProgramData%\WindowsDetox\bundled-plugins.txt` and never reinstalls an already-recorded zip filename.
2. Add a CI screenshot in `eng/screenshots.ps1` (`-Phase app`, before `Stop-Process $ui`; use the next number not yet used in `docs/screenshots`, currently `24-<slug>`):
   ```powershell
   if (Click-Named $main '<Navigation.Title>') { Start-Sleep -Seconds 3; Shot $main '24-<slug>' }
   ```
3. Verify:
   ```bash
   dotnet build WindowsDetox.slnx -c Release
   dotnet test --project tests/Blocker.Core.Tests -c Release --filter-class "*BundledPluginTests"
   dotnet test --solution WindowsDetox.slnx -c Release --no-build --filter-not-trait "Category=WindowsOnly"
   dotnet tool restore && dotnet slopwatch analyze -d . --fail-on warning
   python3 .claude/skills/windowsdetox-plugins/icon/preview_icon.py plugins/<Folder>/plugin.json
   ```
