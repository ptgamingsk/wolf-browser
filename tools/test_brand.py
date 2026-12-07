import tempfile
import unittest
from pathlib import Path
from apply_brand import apply, MARKER

class BrandingTest(unittest.TestCase):
    def test_patch_and_repeat(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            brand = root / "browser/branding/unofficial"
            (brand / "locales/en-US").mkdir(parents=True)
            ftl = brand / "locales/en-US/brand.ftl"
            ftl.write_text("\n".join(f"-brand-{x} = Nightly" for x in ["shorter-name","short-name","shortcut-name","full-name","product-name"]) + "\n-vendor-short-name = Mozilla\n")
            props = brand / "locales/en-US/brand.properties"
            props.write_text("brandShorterName=Nightly\nbrandShortName=Nightly\nbrandFullName=Nightly\n")
            (brand / "configure.sh").write_text("MOZ_APP_DISPLAYNAME=Nightly\n")
            css = root / "browser/themes/shared/browser-shared.css"
            css.parent.mkdir(parents=True)
            css.write_text("/* upstream */\n")
            icon = root / "wolf.ico"
            icon.write_bytes(b"\x00\x00\x01\x00" + b"test")
            apply(root, icon)
            apply(root, icon)
            self.assertEqual(ftl.read_text().count("WOLF Browser"), 5)
            self.assertIn("-vendor-short-name = Mozilla", ftl.read_text())
            self.assertEqual(css.read_text().count(MARKER), 1)
            self.assertEqual(css.read_text().count("WOLF horizontal tab cards 0.2.8"), 1)
            self.assertIn("--wolf-tab-card-style: 1", css.read_text())
            self.assertIn("prefers-reduced-motion: no-preference", css.read_text())
            self.assertIn("forced-colors: none", css.read_text())
            self.assertEqual((brand / "firefox.ico").read_bytes(), icon.read_bytes())
    def test_reject_unknown_layout(self):
        with tempfile.TemporaryDirectory() as temp:
            with self.assertRaises((FileNotFoundError, RuntimeError)):
                apply(Path(temp), Path(temp) / "missing.ico")
if __name__ == "__main__":
    unittest.main()
