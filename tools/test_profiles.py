import tempfile
import unittest
from pathlib import Path
from apply_profiles import apply, ANCHOR, MARKER

class ProfilePatchTest(unittest.TestCase):
    def test_patch_once(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            chrome = root / "browser/base/content"
            chrome.mkdir(parents=True)
            markup = chrome / "navigator-toolbox.inc.xhtml"
            markup.write_text(ANCHOR + ' removable="false"/>', encoding="utf-8")
            main = chrome / "browser-main.js"
            main.write_text("// upstream", encoding="utf-8")
            css = root / "browser/themes/shared/browser-shared.css"
            css.parent.mkdir(parents=True)
            css.write_text("/* upstream */", encoding="utf-8")
            script = Path(__file__).with_name("wolf-profiles.js")
            apply(root, script)
            apply(root, script)
            self.assertEqual(markup.read_text(encoding="utf-8").count(MARKER), 1)
            self.assertEqual(main.read_text(encoding="utf-8").count("function initWolfProfileMenu("), 1)
            self.assertEqual(css.read_text(encoding="utf-8").count("/* WOLF local profile selector */"), 1)
            self.assertIn("Profile-PTGamingSK", main.read_text(encoding="utf-8"))
            self.assertIn('if (!ev.isTrusted', main.read_text(encoding="utf-8"))
            self.assertIn("panel.insertBefore(button,mainMenu)", main.read_text(encoding="utf-8"))
            self.assertIn("wolf-profile-add", main.read_text(encoding="utf-8"))
            self.assertIn("wolf-last-profile.txt", main.read_text(encoding="utf-8"))
            self.assertIn("await rememberProfile(leaf)", main.read_text(encoding="utf-8"))
            self.assertIn("fxa-toolbar-menu-button", css.read_text(encoding="utf-8"))
            self.assertIn("26px", css.read_text(encoding="utf-8"))
    def test_bad_anchor(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            with self.assertRaises(FileNotFoundError):
                apply(root, Path(__file__).with_name("wolf-profiles.js"))

if __name__ == "__main__":
    unittest.main()
