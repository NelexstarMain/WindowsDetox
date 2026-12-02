# Focus Forest

First-party Blocker plugin (`com.windowsdetox.forest`, version 1.2.0). Every finished detox session grows a small isometric forest.
It was split out of Focus Insights 1.1.0; no data migration is needed because the forest had shipped only hours earlier.

## How it works

* A session that runs to its planned end earns 1 coin per minute and plants one tree or bush of the species chosen under "Planting next" (default oak). The stage follows the real session length: under 25 min sapling, 25-49 young, 50-89 mature, 90+ majestic.
* A session ended with break-glass earns no coins and plants a withered plant of that species; it can be removed for 10 coins. Other ends change nothing.
* Shop: trees and bushes are unlocked once with coins and then selectable; decorations are bought per piece; buying one starts placing it ("Pick a tile"), and an owned piece is placed with "Place".
* New plants take the free tile nearest to the centre. Click a plant or decoration to pick it up, then click an empty tile to put it there (a moved object is pinned); click it again or Cancel to put it down.
* The field starts at 6x6 and grows by 2 (up to 16x16) when it is 75% full; objects stay centred. A full 16x16 field plants nothing more (coins are still earned).

## What it shows

* Page "Forest": the big forest scene and one compact shop (tabs Trees, Bushes, Decorations; a grid of names; one short line and one button for the selected entry: Plant next, Planting, Unlock, Buy or Place). An empty forest shows a small preview instead of the scene.
* While an object is picked up or a decoration is being placed, one row under the scene reads "Pick a tile" with Cancel, plus "Put away" for a decoration or "Remove (10 coins)" for a withered plant.
* Dashboard widget (small): plants, coins and a mini forest; tapping it opens the page.
* Settings "Focus Forest": "Reset forest" (asks for a second click within 10 seconds) starts a fresh forest.

## Data

Plugins are isolated, so the forest tracks sessions itself: the running session (id, start, planned length) is stored with the forest, survives a restart, and the actual length is the time between the start and end events. An end without a matching start (plugin installed mid-session) is ignored. Everything lives under the storage key `forest` (versioned compact JSON, at most 256 objects); an unreadable document is kept once under `forest-unreadable`, and a newer format version is shown read-only.

## Capabilities

`events.session`, `ui.page`, `ui.dashboard`, `ui.settings`. No network, no process or window events.

## Files

`plugin.json`, `ForestPlugin.cs` (entry point, logo, page, widget, settings), `ForestStore.cs` (game rules, session tracking, persistence), `ForestSpecies.cs` (catalogue, stages), `ForestModels.cs` and `ForestMeshes.cs` (scene models), `ForestLayout.cs` (page body, sample forest), `ForestTests.cs`, `ForestUiTests.cs` and `ForestModelsTests.cs` (run by Blocker before installing). The folder is zipped flat; `BundledPluginTests` runs it through package, policy, compile and plugin tests.
