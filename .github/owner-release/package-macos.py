"""Package a self-contained macOS publish on the macOS runner, without credentials."""
import json
import os
from pathlib import Path
import platform
import plistlib
import shutil
import struct
import subprocess
import sys
import tempfile


ARCHITECTURES = {"osx-x64": "x86_64", "osx-arm64": "arm64"}


def validate(delivery, version, rid):
    deps = json.loads((delivery / "PassVibe.deps.json").read_text(encoding="utf-8-sig"))
    if (rid not in ARCHITECTURES or not deps["runtimeTarget"]["name"].endswith("/" + rid)
            or "PassVibe/" + version not in deps["libraries"]):
        raise ValueError("The published application does not match the release RID and version")
    for name in ("PassVibe", "PassVibe.dll", "PassVibe.runtimeconfig.json", "silero_vad.onnx",
                 "libcoreclr.dylib", "libhostfxr.dylib", "libsherpa-onnx-c-api.dylib", "libonnxruntime.dylib",
                 "LICENSE.txt", "licenses/AtomUI-LICENSE.txt"):
        if not (delivery / name).is_file() or not (delivery / name).stat().st_size:
            raise ValueError(f"Missing or empty file: {name}")


def write_metadata(contents, version):
    # Reuse the PNG frames embedded in the Windows icon without resampling.
    ico = (Path(__file__).resolve().parents[2] / "src/PassVibe/Views/PassVibe.ico").read_bytes()
    chunks = bytearray()
    for index in range(struct.unpack_from("<H", ico, 4)[0]):
        size, length, offset = struct.unpack_from("<B7xII", ico, 6 + index * 16)
        kind = {128: b"ic07", 0: b"ic08"}.get(size)
        if kind and ico[offset:offset + 4] == b"\x89PNG":
            chunks += struct.pack(">4sI", kind, 8 + length) + ico[offset:offset + length]
    if not chunks:
        raise ValueError("No suitable PNG frames in PassVibe.ico")
    (contents / "Resources/PassVibe.icns").write_bytes(struct.pack(">4sI", b"icns", 8 + len(chunks)) + chunks)

    (contents / "Info.plist").write_bytes(plistlib.dumps({
        "CFBundleIdentifier": "io.github.nachofan.passvibe",
        "CFBundleName": "PassVibe",
        "CFBundleDisplayName": "PassVibe",
        "CFBundleExecutable": "PassVibe",
        "CFBundleIconFile": "PassVibe.icns",
        "CFBundlePackageType": "APPL",
        "CFBundleInfoDictionaryVersion": "6.0",
        "CFBundleShortVersionString": version,
        # v1.1.1 was build 4, before this workflow handled packaging.
        "CFBundleVersion": str(4 + int(os.environ.get("GITHUB_RUN_NUMBER", "1"))),
        "NSHighResolutionCapable": True,
        "NSAppleEventsUsageDescription": "PassVibe adjusts the volume of the music player you select.",
        "NSMicrophoneUsageDescription": "PassVibe detects speech locally to lower the music volume while you speak.",
    }))


def bundle(delivery, app, version, arch):
    contents = app / "Contents"
    mac, resources, frameworks = (contents / name for name in ("MacOS", "Resources", "Frameworks"))
    for directory in (mac, resources, frameworks):
        directory.mkdir(parents=True)
    for file in delivery.iterdir():
        name = file.name
        if name in ("PassVibe", "createdump") or file.suffix == ".dylib":
            target = (frameworks if file.suffix == ".dylib" else mac) / name
            shutil.copyfile(file, target)
            target.chmod(0o755)
            subprocess.run(["lipo", target, "-verify_arch", arch], check=True)
            # Preserve valid publisher signatures on runtime binaries. Sign only unsigned or
            # modified dependencies locally; the app host is signed with the bundle below.
            if name != "PassVibe" and subprocess.run(
                    ["codesign", "--verify", "--strict", target], stderr=subprocess.PIPE).returncode:
                subprocess.run(["codesign", "--force", "--timestamp=none", "--sign", "-", target], check=True)
            if target.parent == frameworks:
                # .NET resolves app-local libraries beside the host or the resolved assembly.
                for folder in (mac, resources):
                    (folder / name).symlink_to(Path("../Frameworks") / name)
        elif name == "LICENSE.txt":
            shutil.copyfile(file, resources / "LICENSE")
        else:
            (shutil.copytree if file.is_dir() else shutil.copyfile)(file, resources / name)
            if name != "licenses":
                (mac / name).symlink_to(Path("../Resources") / name)
    write_metadata(contents, version)
    subprocess.run(["codesign", "--force", "--timestamp=none", "--sign", "-", app], check=True)


def package(delivery, output, version, rid):
    validate(delivery, version, rid)
    output.mkdir(parents=True, exist_ok=True)
    archive = output / f"PassVibe-{version}-{rid}.zip"
    with tempfile.TemporaryDirectory() as stage:
        app = Path(stage) / "PassVibe.app"
        bundle(delivery, app, version, ARCHITECTURES[rid])
        # Round-trip the actual archive to catch lost execute bits, signatures or relative links.
        subprocess.run(["ditto", "-c", "-k", "--keepParent", app, archive], check=True)
        unpacked = Path(stage) / "unpacked"
        subprocess.run(["ditto", "-x", "-k", archive, unpacked], check=True)
        restored = unpacked / app.name
        subprocess.run(["codesign", "--verify", "--deep", "--strict", restored], check=True)
        executable = restored / "Contents/MacOS/PassVibe"
        if not os.access(executable, os.X_OK) or not (executable.parent / "silero_vad.onnx").is_file():
            raise ValueError("Archive did not preserve executable permissions or model link")
        if platform.machine() == ARCHITECTURES[rid]:
            subprocess.run([executable, "--probe", Path(stage) / "probe.json"], check=True, timeout=60)


if __name__ == "__main__":
    package(Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[3], sys.argv[4])
