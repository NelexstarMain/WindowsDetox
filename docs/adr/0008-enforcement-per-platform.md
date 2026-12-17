# Blocking off Windows uses each OS's sanctioned mechanism and degrades openly

Phones and macOS give an app no SYSTEM service, no ETW, no WFP and no IFEO. Each platform enforces Sessions, App rules and Website
rules only through the mechanism its OS vendor allows an app outside a kernel driver (on phones a store app; on macOS a Developer ID app,
not the Mac App Store, whose sandbox may not terminate other apps), behind the existing `Blocker.Core`
ports (`IProcessMonitor`, `IProcessController`, `IBrowserBlocklist`) plus the ports a platform needs that Windows did not:

| | Websites | Apps | Block screen | What the user can still do |
|---|---|---|---|---|
| Android | `VpnService` local DNS filter: blocked domains answer `NXDOMAIN`, everything else is forwarded; no traffic leaves the device through us | `UsageStatsManager` foreground polling (special access "Usage access"); a blocked package is covered by our block activity and sent home. Apps cannot be killed (no permission) | Full-screen block activity; starting it from the background needs special access "Display over other apps" (`SYSTEM_ALERT_WINDOW`, Android 10+ background-start rule) | Revoke the VPN, usage or overlay access, force-stop or uninstall the app (no Device Owner) |
| iOS | `ManagedSettingsStore.webContent` / shielded `WebDomainToken`s | `FamilyControls` individual authorization; apps chosen in `FamilyActivityPicker` are opaque `ApplicationToken`s, shielded by `ManagedSettingsStore.shield`; schedules and Time pools by a `DeviceActivityMonitor` extension | `ShieldConfiguration` extension (system-drawn) | Revoke Screen Time access or delete the app; an app's bundle id is never visible to us |
| macOS | Phase 1: the existing local CONNECT/SNI proxy + PAC set with `networksetup` for every network service + Chrome/Edge/Brave/Firefox policies in `/Library/Managed Preferences` (the plist twin of `RegistryBrowserBlocklist`), all journaled; phase 2: a Network Extension content filter (system extension) that lets only the proxy through | Root `LaunchDaemon` polls processes (`libproc`) and terminates blocked ones (`kill`), as the Windows service does after ETW | The shell's block notice, started in the user session by the daemon's agent | An administrator can boot out the daemon, delete the app or boot to Recovery, as on Windows without a driver; daily use as a standard user is recommended |

ManagedSettings, DeviceActivity and the shield extensions exist only as Swift APIs and app extensions, and an extension may not carry
the .NET runtime (about 6 MB memory limit), so iOS is a delegated model: the .NET app writes the desired state (Session end, shield
selection, schedules) to an App Group, and small Swift extensions (`DeviceActivityMonitor`, `ShieldConfiguration`, `ShieldAction`)
apply and clear the shields; the app and site picker is the native SwiftUI `FamilyActivityPicker`, reached through a thin `@objc`
framework. Android and macOS enforcement are C# (Android bindings, `libproc` P/Invoke). On Android and iOS nothing changes the system
outside the OS-owned store or tunnel, which disappears with the app, so there is no Rollback journal and no Watchdog there: the
Break-glass code ends the Session by clearing the platform store. macOS changes system state (PAC, policies), so it keeps the Rollback
journal with the `BlockerOwned=<installId>` marker, and `launchd` KeepAlive takes the Watchdog's role. When a mechanism is missing (permission revoked, extension not
signed) the engine keeps deciding, reports `ProtectionDegraded` with the missing part, and the shell shows it; it never claims a block
it cannot enforce.

Decisions (rules, Precedence, Verified time, Emergency pass) stay in `Blocker.Core` unchanged. App identity widens per platform:
Android package name, iOS opaque token (rules made on another device never match), macOS bundle id with install path.

## Considered options
- **Android AccessibilityService** - rejected as the primary app blocker: Play restricts it to accessibility use, and UsageStats
  sees the same foreground changes. May return as an opt-in later.
- **Android Device Owner / Device Admin** - rejected: needs provisioning on a wiped device; a self-control app must install normally.
- **macOS engine inside the app, killing only the user's own processes** - dropped after the platform research
  (`docs/audits/2026-12-platform-research.md`): quitting the app would end every block, far below the Windows threat model.
- **macOS Endpoint Security (deny exec before start)** - deferred: Apple must grant `com.apple.developer.endpoint-security.client`.
- **macOS `pf` anchors or `/etc/hosts`** - rejected: no wildcards, ignored by DoH; the proxy + PAC design is already proven on Windows.
- **Android AccessibilityService in a direct (non-Play) build** - kept open as a later "strong mode" flavour; the Play build uses
  UsageStats + overlay, a `specialUse` foreground service and the Play VPN declaration.

## Following the platform research
`docs/audits/2026-12-platform-research.md` (owner-requested) was read after the first draft. Followed: macOS daemon + proxy/PAC first,
iOS delegated model with a native picker, Android Play-safe path, honesty over locks. Deviated: its single capability-based
`IBlockEnforcer` port replacing `IProcessMonitor` and friends is not introduced up front; each platform first implements the existing
ports where they fit (macOS fits them as Windows does), and the strength a platform can promise (hard, soft, delegated) is reported
with Protection degraded. The port is reshaped only when Android or iOS needs it (#81-#83), so Windows code does not move for a guess.
- **iOS VPN/DNS profile** - rejected: Apple reserves content filtering to FamilyControls/NEFilter on supervised devices.
