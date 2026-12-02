"""Mechanical checks for .claude/rules/06-repo-structure.md. Usage: python3 eng/layout/layout.py (exit 1 on violations)."""
import json
import re
import subprocess
import sys
from pathlib import Path

ALLOWED_TOP_LEVEL = {
    ".claude", ".claude-plugin", ".config", ".github", ".slopwatch", "docs", "eng", "plugins", "site", "src",
    "templates", "tests", "tools", ".editorconfig", ".gitignore", "CLAUDE.md", "GLOSSARY.md", "README.md", "WindowsDetox.slnx",
    "Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props", "global.json",
}
GENERATED = re.compile(r"(^|/)(bin|obj|__pycache__)/|^\.claude/cost-ledger/|^artifacts/|^out/|\.log$")
DESIGN_IMAGE = re.compile(r"^docs/design/[^/]+\.(png|jpg|gif|svg)$")
GRANDFATHERED_PLUGIN_FOLDERS = {"Calendar": "CalendarPlanner"}
ADR_NAME = re.compile(r"^docs/adr/(\d{4})-[a-z0-9]+(-[a-z0-9]+)*\.md$")


def unknown_top_level(paths):
    return sorted({p.split("/", 1)[0] for p in paths} - ALLOWED_TOP_LEVEL)


def generated_output(paths):
    return [p for p in paths if GENERATED.search(p)]


def unreferenced_design_images(paths, style_text):
    return [p for p in paths if DESIGN_IMAGE.match(p) and not re.search(rf"(?<![\w.-]){re.escape(Path(p).name)}", style_text)]


def mismatched_plugin_folders(entry_types):
    return sorted(folder for folder, entry in entry_types.items()
                  if entry.split(".", 1)[0] not in (folder, GRANDFATHERED_PLUGIN_FOLDERS.get(folder)))


def adr_violations(adrs):
    named = {p: ADR_NAME.match(p) for p in sorted(adrs)}
    numbers = sorted(int(m.group(1)) for m in named.values() if m)
    return ([f"ADR name must be NNNN-slug.md: {p}" for p, m in named.items() if not m]
            + [f"ADR has no '# ' title on its first line: {p}" for p, m in named.items() if m and not adrs[p].startswith("# ")]
            + ([f"ADR numbers must run 0001.. without gaps or repeats: {numbers}"] if numbers != list(range(1, len(numbers) + 1)) else []))


def check(root, paths):
    style = (root / "docs/design/STYLE.md").read_text(encoding="utf-8")
    entry_types = {p.split("/")[1]: json.loads((root / p).read_text(encoding="utf-8"))["entryType"]
                   for p in paths if re.match(r"^plugins/[^/]+/plugin\.json$", p)}
    return ([f"unknown top-level entry {p} (add it to the rule first)" for p in unknown_top_level(paths)]
            + [f"generated output tracked: {p}" for p in generated_output(paths)]
            + [f"design image not referenced in docs/design/STYLE.md: {p}" for p in unreferenced_design_images(paths, style)]
            + [f"plugin folder {f} does not match its entryType namespace" for f in mismatched_plugin_folders(entry_types)]
            + adr_violations({p: (root / p).read_text(encoding="utf-8") for p in paths if p.startswith("docs/adr/")}))


def main():
    root = Path(__file__).resolve().parents[2]
    out = subprocess.run(["git", "ls-files"], cwd=root, capture_output=True, text=True, check=True).stdout
    violations = check(root, [p for p in out.splitlines() if (root / p).exists()])
    print("\n".join(violations))
    return 1 if violations else 0


if __name__ == "__main__":
    sys.exit(main())
