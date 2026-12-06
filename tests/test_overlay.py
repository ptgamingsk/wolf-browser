import importlib.util
from pathlib import Path
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("overlay", ROOT / "tools/apply_overlay.py")
overlay = importlib.util.module_from_spec(spec)
spec.loader.exec_module(overlay)

class OverlayTests(unittest.TestCase):
    def make_tree(self, root):
        for name, changes in overlay.PATCHES.items():
            file = root / overlay.BRANDING / name
            file.parent.mkdir(parents=True, exist_ok=True)
            file.write_text("# upstream license\n" + "\n".join(changes) + "\n", encoding="utf-8")
        for name in ("firefox.ico", "firefox64.ico"):
            (root / overlay.BRANDING / name).write_bytes(b"fixture")

    def test_check_does_not_change_source(self):
        with tempfile.TemporaryDirectory() as d:
            root = Path(d)
            self.make_tree(root)
            path = root / overlay.BRANDING / "configure.sh"
            before = path.read_bytes()
            overlay.apply(root, check_only=True, fixture=True)
            self.assertEqual(before, path.read_bytes())
            self.assertFalse((root / "mozconfig").exists())

    def test_overlay(self):
        with tempfile.TemporaryDirectory() as d:
            root = Path(d)
            self.make_tree(root)
            overlay.apply(root, fixture=True)
            for name, changes in overlay.PATCHES.items():
                text = (root / overlay.BRANDING / name).read_text(encoding="utf-8")
                self.assertIn("# upstream license", text)
                for new in changes.values():
                    self.assertIn(new, text)
            self.assertEqual((root / overlay.BRANDING / "firefox.ico").read_bytes(), (ROOT / "assets/wolf.ico").read_bytes())
            self.assertTrue((root / "mozconfig").is_file())

    def test_unexpected_source_fails_before_write(self):
        with tempfile.TemporaryDirectory() as d:
            root = Path(d)
            self.make_tree(root)
            path = root / overlay.BRANDING / "configure.sh"
            before = path.read_bytes()
            (root / overlay.BRANDING / "locales/en-US/brand.ftl").write_text("changed", encoding="utf-8")
            with self.assertRaises(ValueError):
                overlay.apply(root, fixture=True)
            self.assertEqual(before, path.read_bytes())

if __name__ == "__main__":
    unittest.main()
