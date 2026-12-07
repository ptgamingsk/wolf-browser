import tempfile
import unittest
from html.parser import HTMLParser
from pathlib import Path
from apply_home import apply

class PageParser(HTMLParser):
    def __init__(self):
        super().__init__()
        self.tags = []
    def handle_starttag(self, tag, attrs):
        self.tags.append((tag, dict(attrs)))

class HomeTest(unittest.TestCase):
    def test_static_page(self):
        base = Path(__file__).resolve().parents[1]
        parser = PageParser()
        parser.feed((base / "homepage/index.html").read_text(encoding="utf-8"))
        self.assertFalse(any(tag in ("iframe", "object") for tag, _ in parser.tags))
        self.assertEqual([attrs.get("src") for tag, attrs in parser.tags if tag == "script"], ["start.js"])
        self.assertTrue((base / "homepage/wolf-mark.png").read_bytes().startswith(b"\x89PNG\r\n\x1a\n"))
        self.assertTrue(any(tag == "form" and attrs.get("action") == "https://www.google.com/search" for tag, attrs in parser.tags))
        self.assertTrue(any(tag == "meta" and "default-src 'none'" in attrs.get("content", "") for tag, attrs in parser.tags))
        self.assertTrue((base / "homepage/style.css").is_file())
    def test_hook_once(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            main = root / "browser/base/content/browser-main.js"
            main.parent.mkdir(parents=True)
            main.write_text("// upstream", encoding="utf-8")
            script = Path(__file__).with_name("wolf-home.js")
            apply(root, script)
            apply(root, script)
            result = main.read_text()
            self.assertEqual(result.count("function initWolfHome("), 1)
            self.assertIn("prefHasUserValue(pref)", result)
            self.assertIn("prefIsLocked(pref)", result)

if __name__ == "__main__":
    unittest.main()
