---
name: windowsdetox-plugins
description: >-
  End-to-end WindowsDetox plugin engineering: creating bundled or standalone ZIP
  plugins, manifest/capabilities/BLKxxx policy, declarative pages/settings/widgets,
  and SVG path icon design. Use when adding or modifying a plugin ("wtyczka",
  "plugin.json", widget, plugin page, settings section, or plugin icon).
---

# WindowsDetox Plugin Engineering

Source of truth is the code (`src/Blocker.SDK`, `src/Blocker.UI.SDK`, `src/Blocker.Plugin.Testing`) and `templates/PluginStarter/AGENT_INSTRUCTIONS.md` + `STYLE_GUIDE.md`. Reference bundled plugins: `plugins/GoalsTasks` (small), `plugins/FocusInsights` (events + charts), `plugins/Calendar` (tick + notify + month grid), `plugins/FocusForest` (session state + custom visuals).

Load ONLY the subskill(s) matching the task:

- **Lifecycle, `plugin.json`, capabilities, storage, BLK001–BLK041 rules, `FakePluginContext` tests, bundling in `BundledPluginTests` & CI screenshots:**
  Read [authoring](./authoring/SKILL.md)
- **Plugin pages (`IUiPagePlugin`), settings (`ISettingsSectionPlugin`), dashboard widgets (`IDashboardWidgetPlugin`), `UiNode` blocks, limits, empty/example states, confirm-before-destructive:**
  Read [ui-and-widgets](./ui-and-widgets/SKILL.md)
- **Sidebar / widget SVG path data `"icon"` design & validation (`preview_icon.py`):**
  Read [icon](./icon/SKILL.md)
