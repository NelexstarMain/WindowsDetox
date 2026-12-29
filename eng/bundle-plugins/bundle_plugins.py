"""Packs plugin source folders into the installer's bundled-plugins zips. Usage: bundle_plugins.py <plugins dir> <output dir>."""
import json
import sys
import zipfile
from pathlib import Path

NOT_BUNDLED = {"FocusForest"}


def bundle(source, target):
    bundled = []
    for folder in sorted(Path(source).iterdir(), key=lambda p: p.name):
        manifest = folder / "plugin.json"
        if folder.name in NOT_BUNDLED or not manifest.is_file():
            continue
        plugin_id = json.loads(manifest.read_text(encoding="utf-8"))["id"]
        with zipfile.ZipFile(Path(target) / f"{plugin_id}.zip", "w", zipfile.ZIP_DEFLATED) as package:
            for file in sorted(folder.iterdir(), key=lambda p: p.name):
                if file.name.endswith((".cs", ".json", ".md")):
                    package.write(file, file.name)
        bundled.append(plugin_id)
    return bundled


if __name__ == "__main__":
    for plugin in bundle(sys.argv[1], sys.argv[2]):
        print("  " + plugin)
