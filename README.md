# Windows Detox

Distraction blocker for Windows 10/11. You choose an allowlist of apps and websites and start a **detox session**:
until the timer reaches zero, everything else is blocked, and the session cannot be shortened or cancelled.
Emergency passes (X minutes, Y per day) pause blocking briefly.

Website: <https://nelexstarmain.github.io/WindowsDetox/>

| Session | Session setup |
| --- | --- |
| ![Session](docs/screenshots/19-session-widgets-in-use.png) | ![Session setup](docs/screenshots/04-session-setup.png) |
| **Insights** | **Calendar** |
| ![Insights](docs/screenshots/09-insights.png) | ![Calendar](docs/screenshots/21-calendar-in-use.png) |

Screenshots are taken from the real installed app by CI and refreshed on every commit.

## Install
1. Download [`WindowsDetox-Setup.exe`](https://github.com/NelexstarMain/WindowsDetox/releases/download/latest-build/WindowsDetox-Setup.exe)
   from the [latest-build release](https://github.com/NelexstarMain/WindowsDetox/releases/tag/latest-build) (CI publishes it after the
   install/uninstall checks pass), or build it yourself (below).
2. Run it and approve the administrator prompt. It installs to `C:\Program Files\WindowsDetox`, registers two
   services (`WindowsDetoxService` and `WindowsDetoxWatchdog`), and adds a Start-menu shortcut.
3. Open **Windows Detox** from the Start menu. Build an allowlist, then start a session from **Setup**.

Uninstall from **Settings → Apps → Installed apps → Windows Detox**, or run
`C:\Program Files\WindowsDetox\Blocker.Setup.exe --uninstall`. Both are refused while a session is running.
Uninstalling undoes every change the app made.

> The installer is not code-signed, so Windows SmartScreen may warn. Choose *More info → Run anyway*.
> Try the app in a VM first: see [docs/VM_TESTING.md](docs/VM_TESTING.md).

## Build
Requires the .NET 10 SDK. Works on Windows, or on Linux with bash and python3:

```bash
eng/build-installer.sh Release
```

The output is `out/WindowsDetox-Setup.exe`. Building with `Debug` instead produces a developer build in which
`Blocker.Service.exe --dev-abort` can end a session.

```bash
dotnet build WindowsDetox.slnx
```

```bash
dotnet test --solution WindowsDetox.slnx
```

## Docs
- [Architecture and security decisions](docs/ARCHITECTURE.md)
- [Safe testing in a VM](docs/VM_TESTING.md)
- Plugin authoring: download the starter template from the **Plugins** page.
- [Focus Forest](plugins/FocusForest/README.md) is not included in the installer. To add it, zip the files inside
  `plugins/FocusForest` (not the folder itself) and install that ZIP on the **Plugins** page.
