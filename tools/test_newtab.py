import tempfile
import unittest
from pathlib import Path
from apply_newtab import apply, ANCHOR, CACHE, JAR, MARK

class NewTabTest(unittest.TestCase):
    def test_patch_and_static_pages(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            content = root / "browser/base/content"
            content.mkdir(parents=True)
            redir = root / "browser/components/newtab/AboutNewTabRedirector.sys.mjs"
            redir.parent.mkdir(parents=True)
            redir.write_text(ANCHOR + CACHE, encoding="utf-8")
            jar = root / "browser/base/jar.mn"
            jar.write_text(JAR, encoding="utf-8")
            assets = Path(__file__).resolve().parents[1]
            apply(root, assets / "homepage", assets / "branding/wolf.ico")
            apply(root, assets / "homepage", assets / "branding/wolf.ico")
            self.assertEqual(redir.read_text().count(MARK), 1)
            for loc in ("sk", "cs", "en"):
                name = f"wolf-newtab-{loc}.html"
                page = (content / name).read_text(encoding="utf-8")
                self.assertIn('id="wolf-start-page"', page)
                self.assertIn('data:image/x-icon;base64,', page)
                self.assertIn('lang="' + loc + '"', page)
                self.assertIn("default-src 'none'", page)
                self.assertIn("data:image/png;base64,", page)
                self.assertEqual(page.lower().count("<script"), 1)
                self.assertIn('src="chrome://browser/content/wolf-start.js"', page)
                self.assertIn("script-src chrome://browser/content/wolf-start.js", page)
                self.assertEqual(jar.read_text().count("content/browser/" + name), 1)
    def test_no_privilege_change(self):
        script = Path(__file__).with_name("apply_newtab.py").read_text()
        self.assertNotIn("getURIFlags", script)
        self.assertNotIn("systemPrincipal", script)
if __name__ == "__main__":
    unittest.main()
