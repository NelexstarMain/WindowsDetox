# Blocking off Windows uses each OS's sanctioned mechanism and degrades openly

Phones and macOS give an app no SYSTEM service, no ETW, no WFP and no IFEO. Each platform enforces Sessions, App rules and Website
rules only through the mechanism its OS vendor allows an ordinary (store-distributable) app, behind the existing `Blocker.Core`
ports (`IProcessMonitor`, `IProcessController`, `IBrowserBlocklist`) plus the ports a platform needs that Windows did not:

| | Websites | Apps | Block screen | What the user can still do |
|---|---|---|---|---|
| Android | `VpnService` local DNS filter: blocked domains answer `NXDOMAIN`, everything else is forwarded; no traffic leaves the device through us | `UsageStatsManager` foreground polling (special access "Usage access"); a blocked package is covered by our block activity and sent home. Apps cannot be killed (no permission) | Full-screen block activity; starting it from the background needs special access "Display over other apps" (`SYSTEM_ALERT_WINDOW`, Android 10+ background-start rule) | Revoke the VPN, usage or overlay access, force-stop or uninstall the app (no Device Owner) |
| iOS | `ManagedSettingsStore.webContent` / shielded `WebDomainToken`s | `FamilyControls` individual authorization; apps chosen in `FamilyActivityPicker` are opaque `ApplicationToken`s, shielded by `ManagedSettingsStore.shield`; schedules and Time pools by a `DeviceActivityMonitor` extension | `ShieldConfiguration` extension (system-drawn) | Revoke Screen Time access or delete the app; an app's bundle id is never visible to us |
| macOS | Network Extension content filter (`NEFilterDataProvider`, system extension); until it is signed: none | `libproc` process polling + `kill` for the user's own processes (`IProcessMonitor`/`IProcessController`), no privilege needed | The shell's own window | An administrator can unload the extension or kill the app, as on Windows without a driver |

ManagedSettings, DeviceActivity and the shield extensions exist only as Swift APIs and app extensions, so iOS enforcement is a small
native Swift extension target built by Xcode next to the .NET head and reached from .NET through a C ABI (`@_cdecl`); Android and
macOS enforcement are C# (Android bindings, `libproc` P/Invoke). Nothing in these mechanisms changes the system outside the OS-owned
store or tunnel, which disappears with the app, so there is no Rollback journal, no Watchdog and no break-glass rollback off Windows:
the Break-glass code ends the Session by clearing the platform store. When a mechanism is missing (permission revoked, extension not
signed) the engine keeps deciding, reports `ProtectionDegraded` with the missing part, and the shell shows it; it never claims a block
it cannot enforce.

Decisions (rules, Precedence, Verified time, Emergency pass) stay in `Blocker.Core` unchanged. App identity widens per platform:
Android package name, iOS opaque token (rules made on another device never match), macOS bundle id with install path.

## Considered options
- **Android AccessibilityService** - rejected as the primary app blocker: Play restricts it to accessibility use, and UsageStats
  sees the same foreground changes. May return as an opt-in later.
- **Android Device Owner / Device Admin** - rejected: needs provisioning on a wiped device; a self-control app must install normally.
- **macOS privileged helper (`SMAppService` daemon) with `pf` rules** - deferred: needs a signed app and edits system state that would
  need a journal again; the Network Extension filter vanishes with its extension like the WFP dynamic session does.
- **iOS VPN/DNS profile** - rejected: Apple reserves content filtering to FamilyControls/NEFilter on supervised devices.
