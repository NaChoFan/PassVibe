import json
from pathlib import Path
import plistlib
import runpy
import tempfile
import unittest


mac = runpy.run_path(str(Path(__file__).with_name("package-macos.py")))


class MacPackageTests(unittest.TestCase):
    def test_bundle_preserves_identity_and_permissions(self):
        with tempfile.TemporaryDirectory() as temp:
            contents = Path(temp)
            (contents / "Resources").mkdir()
            mac["write_metadata"](contents, "1.2.0")
            info = plistlib.loads((contents / "Info.plist").read_bytes())
            self.assertEqual(info["CFBundleIdentifier"], "io.github.nachofan.passvibe")
            self.assertEqual(info["CFBundleShortVersionString"], "1.2.0")
            self.assertGreater(int(info["CFBundleVersion"]), 4)
            self.assertTrue(info["NSMicrophoneUsageDescription"])
            self.assertTrue(info["NSAppleEventsUsageDescription"])
            icon = (contents / "Resources" / info["CFBundleIconFile"]).read_bytes()
            self.assertEqual(icon[:4], b"icns")
            self.assertEqual(int.from_bytes(icon[4:8], "big"), len(icon))

    def test_rejects_wrong_architecture_version_or_missing_model(self):
        with tempfile.TemporaryDirectory() as temp:
            delivery = Path(temp)
            (delivery / "licenses").mkdir()
            (delivery / "PassVibe.deps.json").write_text(json.dumps({
                "runtimeTarget": {"name": ".NETCoreApp,Version=v10.0/osx-arm64"},
                "libraries": {"PassVibe/1.2.0": {}},
            }))
            for name in ("PassVibe", "PassVibe.dll", "PassVibe.runtimeconfig.json", "silero_vad.onnx",
                         "libcoreclr.dylib", "libhostfxr.dylib", "libsherpa-onnx-c-api.dylib",
                         "libonnxruntime.dylib", "LICENSE.txt", "licenses/AtomUI-LICENSE.txt"):
                (delivery / name).write_bytes(b"data")
            validate = mac["validate"]
            validate(delivery, "1.2.0", "osx-arm64")
            with self.assertRaises(ValueError):
                validate(delivery, "1.2.0", "osx-x64")
            with self.assertRaises(ValueError):
                validate(delivery, "1.2.1", "osx-arm64")
            (delivery / "silero_vad.onnx").write_bytes(b"")
            with self.assertRaisesRegex(ValueError, "silero_vad"):
                validate(delivery, "1.2.0", "osx-arm64")


if __name__ == "__main__":
    unittest.main()
