import tempfile
import unittest
from pathlib import Path
from apply_wolf_settings import apply, PREFS, NAV_ANCHOR, PANE_ANCHOR, JAR_ANCHOR, MODULE, translations, ABOUT_GROUPS, ABOUT_IMPORT, ABOUT_GECKO_LABEL

class WolfSettingsPatchTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.source = self.root / "source"
        self.l10n = self.root / "l10n"
        self.base = self.source / PREFS
        fixtures = {
            self.base / "preferences.xhtml": NAV_ANCHOR + " existing menu",
            self.base / "preferences.js": PANE_ANCHOR + "existing Mozilla sync\n" + ABOUT_GROUPS,
            self.base / "config/about-firefox.mjs": ABOUT_IMPORT + "\n" + ABOUT_GECKO_LABEL,
            self.base / "jar.mn": JAR_ANCHOR + " existing path",
            self.source / "browser/locales/en-US/browser/preferences/preferences.ftl": "original = Original\n",
            **{self.l10n / loc / "browser/browser/preferences/preferences.ftl": "original = Original\n" for loc in ("sk","cs")},
        }
        (self.base / "config").mkdir(parents=True)
        for p, value in fixtures.items():
            p.parent.mkdir(parents=True,exist_ok=True)
            p.write_text(value,encoding="utf-8")

    def snapshot(self):
        return {p.relative_to(self.root):p.read_bytes() for p in self.root.rglob("*") if p.is_file()}

    def test_patch_preserves_mozilla_and_is_idempotent(self):
        apply(self.source,self.l10n)
        first = self.snapshot()
        apply(self.source,self.l10n)
        self.assertEqual(first,self.snapshot())
        self.assertIn("existing Mozilla sync",(self.base/"preferences.js").read_text(encoding="utf-8"))
        self.assertIn('view="paneWolfSettings"',(self.base/"preferences.xhtml").read_text(encoding="utf-8"))
        self.assertIn("wolfAboutUpdate",(self.base/"preferences.js").read_text(encoding="utf-8"))
        self.assertIn("wolf-gecko-update-heading",(self.base/"config/about-firefox.mjs").read_text(encoding="utf-8"))
        self.assertIn("wolfMemory",(self.base/"preferences.js").read_text(encoding="utf-8"))
        self.assertEqual(MODULE,(self.base/"config/wolf-settings.mjs").read_text(encoding="utf-8"))
        for locale in ("en-US","sk","cs"):
            self.assertIn("wolf-memory-unload",translations(locale))
            self.assertIn("wolf-update-check",translations(locale))
            self.assertIn("0.4.8",translations(locale))
            self.assertIn("wolf-gecko-update-heading",translations(locale))
            self.assertIn(translations(locale).encode(),b"".join(first.values()))

    def test_changed_anchor_fails_before_writing(self):
        (self.base/"jar.mn").write_text("unexpected",encoding="utf-8")
        before=self.snapshot()
        with self.assertRaises(RuntimeError):
            apply(self.source,self.l10n)
        self.assertEqual(before,self.snapshot())

if __name__ == "__main__":
    unittest.main()
