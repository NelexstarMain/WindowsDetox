import subprocess
import unittest
from pathlib import Path

import layout

ROOT = Path(__file__).resolve().parents[2]


def tracked_files():
    out = subprocess.run(["git", "ls-files"], cwd=ROOT, capture_output=True, text=True, check=True).stdout
    return [p for p in out.splitlines() if (ROOT / p).exists()]


class TopLevelTests(unittest.TestCase):
    def test_unknown_top_level_entry_is_reported(self):
        self.assertEqual(layout.unknown_top_level(["src/a.cs", "scratch/x.txt", "notes.md"]), ["notes.md", "scratch"])

    def test_known_entries_pass(self):
        self.assertEqual(layout.unknown_top_level(["src/a.cs", "README.md", ".github/workflows/ci.yml"]), [])


class GeneratedOutputTests(unittest.TestCase):
    def test_build_and_session_output_is_reported(self):
        paths = ["src/A/bin/Debug/a.dll", "x/obj/y.json", ".claude/hooks/__pycache__/a.pyc",
                 ".claude/cost-ledger/s.json", "build.log", "artifacts/renders/a.png", "src/A/a.cs"]
        self.assertEqual(layout.generated_output(paths), paths[:-1])


class DesignReferenceTests(unittest.TestCase):
    def test_design_image_not_named_in_style_guide_is_reported(self):
        paths = ["docs/design/STYLE.md", "docs/design/s1.png", "docs/design/old.png"]
        self.assertEqual(layout.unreferenced_design_images(paths, "Reference: `s1.png`"), ["docs/design/old.png"])

    def test_name_inside_a_longer_name_is_not_a_reference(self):
        paths = ["docs/design/1.png"]
        self.assertEqual(layout.unreferenced_design_images(paths, "Reference: `s1.png`"), ["docs/design/1.png"])


class PluginFolderTests(unittest.TestCase):
    def test_folder_must_match_entry_type_namespace(self):
        manifests = {"Forest": "Forest.ForestPlugin", "Goals": "GoalsTasks.GoalsPlugin"}
        self.assertEqual(layout.mismatched_plugin_folders(manifests), ["Goals"])

    def test_grandfathered_calendar_is_allowed(self):
        self.assertEqual(layout.mismatched_plugin_folders({"Calendar": "CalendarPlanner.CalendarPlugin"}), [])


class RepositoryTests(unittest.TestCase):
    def test_repository_follows_the_layout_rules(self):
        self.assertEqual(layout.check(ROOT, tracked_files()), [])


if __name__ == "__main__":
    unittest.main()
