import tempfile
import unittest
from pathlib import Path
from apply_identity import apply, MENU_ANCHOR, HELP_ANCHOR, OLD_SYNC, NEW_SYNC, ABOUT_ANCHOR

class IdentityTest(unittest.TestCase):
    def test_patch_once_preserves_legacy(self):
        with tempfile.TemporaryDirectory() as d:
            root=Path(d)
            menu=root/"browser/base/content/appmenu-viewcache.inc.xhtml"
            prefs=root/"browser/locales/en-US/browser/preferences/preferences.ftl"
            about=root/"browser/base/content/aboutDialog.xhtml"
            for p in (menu,prefs,about):
                p.parent.mkdir(parents=True,exist_ok=True)
            menu.write_text(MENU_ANCHOR+"\n"+HELP_ANCHOR+'/>',encoding="utf-8")
            prefs.write_text(OLD_SYNC,encoding="utf-8")
            about.write_text(ABOUT_ANCHOR+'/>',encoding="utf-8")
            apply(root)
            apply(root)
            self.assertEqual(menu.read_text(encoding="utf-8").count('id="appMenu-wolf-profiles"'),1)
            self.assertIn(HELP_ANCHOR,menu.read_text(encoding="utf-8"))
            self.assertIn(NEW_SYNC,prefs.read_text(encoding="utf-8"))
            self.assertEqual(about.read_text(encoding="utf-8").count('id="wolf-build-identity"'),1)
            self.assertIn('WOLF Browser 0.4.8',about.read_text(encoding='utf-8'))
