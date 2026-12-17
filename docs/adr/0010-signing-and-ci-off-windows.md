# Platform builds run in their own workflow and ship unsigned until the owner has credentials

`.github/workflows/platforms.yml` builds the off-Windows heads; `ci.yml` (Windows build, tests, installer, releases) is unchanged, so a
platform failure can never block a Windows release. Jobs: `macos` (macos-latest: build, portable tests, bundle an ad-hoc signed
`.app`, launch it and screenshot the window), `ios` (macos-latest + `ios` workload: simulator build, no signing), `android`
(ubuntu-latest + `android` workload + the runner's Android SDK: APK signed with the build's debug key). The Android job launches the APK on an emulator
(`reactivecircus/android-emulator-runner`, the one non-`actions/*` action, it uses no secrets) and the iOS job in the simulator, each
with a screenshot. Artifacts are uploaded for review; nothing is published as a release.

Shipping needs what the repository does not have: an Apple Developer account (Developer ID signing and notarization for macOS,
provisioning profiles for iOS devices), Apple's approval of the `com.apple.developer.family-controls` distribution entitlement and
the `com.apple.developer.networking.networkextension` (`content-filter-provider`) entitlement, and a Play upload key with Play App
Signing. They will be GitHub secrets read only by a future release job; until then no job uses secrets.
