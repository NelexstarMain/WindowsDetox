import json
import tempfile
import unittest
import zipfile
from pathlib import Path

import bundle_plugins

ROOT = Path(__file__).resolve().parents[2]


class BundleTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.source = Path(temp.name) / "plugins"
        self.target = Path(temp.name) / "out"
        self.source.mkdir()
        self.target.mkdir()

    def add_plugin(self, folder, plugin_id, *files):
        (self.source / folder).mkdir()
        (self.source / folder / "plugin.json").write_text(json.dumps({"id": plugin_id}), encoding="utf-8")
        for name in files:
            (self.source / folder / name).write_text("x", encoding="utf-8")

    def test_package_is_named_by_id_and_holds_only_plugin_files(self):
        self.add_plugin("Goals", "com.test.goals", "Goals.cs", "README.md", "notes.txt")
        (self.source / "NotAPlugin").mkdir()

        self.assertEqual(bundle_plugins.bundle(self.source, self.target), ["com.test.goals"])

        with zipfile.ZipFile(self.target / "com.test.goals.zip") as package:
            self.assertEqual(package.namelist(), ["Goals.cs", "README.md", "plugin.json"])

    def test_repository_ships_every_plugin_except_focus_forest(self):
        bundled = bundle_plugins.bundle(ROOT / "plugins", self.target)

        self.assertEqual(sorted(bundled), [
            "com.windowsdetox.calendar", "com.windowsdetox.goals", "com.windowsdetox.insights"])
        self.assertEqual(sorted(p.name for p in self.target.iterdir()), sorted(f"{i}.zip" for i in bundled))


if __name__ == "__main__":
    unittest.main()
