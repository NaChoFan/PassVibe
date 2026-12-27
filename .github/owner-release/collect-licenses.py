"""Collect notices for the actual self-contained publish, without network access."""
import json
import os
from pathlib import Path
import shutil
import sys


def collect(delivery):
    root = Path(__file__).resolve().parents[2]
    notices = delivery / "licenses"
    shutil.copyfile(root / "LICENSE", delivery / "LICENSE.txt")
    shutil.copytree(root / "licenses", notices, dirs_exist_ok=True)

    # Use the resolved RID and versions, including the runtime pack and transitive dependencies.
    packages = Path(os.environ.get("NUGET_PACKAGES") or Path.home() / ".nuget" / "packages")
    manifest = json.loads((delivery / "PassVibe.deps.json").read_text(encoding="utf-8-sig"))
    for key, entry in manifest["libraries"].items():
        if entry["type"] not in ("package", "runtimepack"):
            continue
        package, version = key.removeprefix("runtimepack.").split("/")
        source = packages / package.lower() / version.lower()
        target = notices / f"{package}-{version}"
        for file in source.iterdir():
            if file.is_file() and file.stem.lower() in ("license", "licence", "third-party-notices", "notice"):
                target.mkdir(exist_ok=True)
                shutil.copyfile(file, target / file.name)
        if entry["type"] == "runtimepack" and not target.is_dir():
            raise ValueError(f"Missing runtime notices for {key}")


if __name__ == "__main__":
    collect(Path(sys.argv[1]))
