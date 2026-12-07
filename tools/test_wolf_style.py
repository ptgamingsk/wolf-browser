import tempfile
import unittest
from pathlib import Path
from apply_wolf_style import apply, ANCHOR, JAR_ANCHOR, MARKER

class WolfStyleTest(unittest.TestCase):
    def test_brand_packaging_idempotent(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            chrome = root / "browser/base/content"
            chrome.mkdir(parents=True)
            markup = chrome / "navigator-toolbox.inc.xhtml"
            markup.write_text(ANCHOR + ' removable="false"/>', encoding="utf-8")
            jar = root / "browser/base/jar.mn"
            jar.write_text(JAR_ANCHOR + " (content/blanktab.html)\n", encoding="utf-8")
            style = root / "browser/themes/shared/browser-shared.css"
            style.parent.mkdir(parents=True)
            style.write_text("/* upstream */", encoding="utf-8")
            icon = root / "wolf.ico"
            icon.write_bytes(b"\x00\x00\x01\x00test")
            apply(root, icon)
            apply(root, icon)
            self.assertEqual(markup.read_text().count(MARKER), 1)
            self.assertEqual(jar.read_text().count("content/browser/wolf-brand.ico"), 1)
            self.assertEqual(style.read_text().count("/* WOLF EDITION visual identity */"), 1)
            self.assertEqual((chrome / "wolf-brand.ico").read_bytes(), icon.read_bytes())
    def test_unknown_anchor_rejected_before_change(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            chrome = root / "browser/base/content"
            chrome.mkdir(parents=True)
            markup = chrome / "navigator-toolbox.inc.xhtml"
            markup.write_text("unknown", encoding="utf-8")
            (root / "browser/base/jar.mn").write_text(JAR_ANCHOR, encoding="utf-8")
            style = root / "browser/themes/shared/browser-shared.css"
            style.parent.mkdir(parents=True)
            style.write_text("/* upstream */", encoding="utf-8")
            icon = root / "wolf.ico"
            icon.write_bytes(b"\x00\x00\x01\x00test")
            with self.assertRaises(RuntimeError):
                apply(root, icon)
            self.assertEqual(markup.read_text(), "unknown")

if __name__ == "__main__":
    unittest.main()
