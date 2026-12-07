"""Package a static WOLF start page in Gecko's existing safe about-page path."""
from pathlib import Path
import argparse
import base64

ANCHOR = "  get defaultURL() {\n"
CACHE = """      let cacheChannel = AboutHomeStartupCacheChild.maybeGetCachedPageChannel(
        uri,
        loadInfo
      );"""
JAR = "        content/browser/blanktab.html"
MARK = "// WOLF static new tab"
LOCALES = {
    "sk": {},
    "cs": {"lang=\"sk\"": "lang=\"cs\"", "Vyhľadávanie Google": "Vyhledávání Google",
           "Čo hľadáš?": "Co hledáš?", "Hľadať": "Hledat", "Rýchle odkazy": "Rychlé odkazy",
           "Lokálna domovská stránka": "Místní domovská stránka", "Vývojová verzia": "Vývojová verze"},
}
GETTER = """    // WOLF static new tab
    if (Services.prefs.getBoolPref("wolf.newtab.enabled", true)) {
      const language = Services.locale.appLocaleAsBCP47.startsWith("cs") ? "cs" : "sk";
      return "chrome://browser/content/wolf-newtab-" + language + ".html";
    }
"""
def apply(root: Path, homepage: Path, icon: Path):
    redirect = root / "browser/components/newtab/AboutNewTabRedirector.sys.mjs"
    jar = root / "browser/base/jar.mn"
    content = root / "browser/base/content"
    source = redirect.read_text(encoding="utf-8")
    jar_text = jar.read_text(encoding="utf-8")
    html = (homepage / "index.html").read_text(encoding="utf-8")
    css = (homepage / "style.css").read_text(encoding="utf-8")
    if "<script" in html.lower() or "</style" in css.lower():
        raise RuntimeError("Only static WOLF page assets are allowed")
    if MARK not in source:
        if source.count(ANCHOR) != 1 or source.count(CACHE) != 1:
            raise RuntimeError("Unexpected upstream redirector")
        source = source.replace(ANCHOR, ANCHOR + GETTER).replace(
            CACHE, '      let cacheChannel = Services.prefs.getBoolPref("wolf.newtab.enabled", true)\n'
                   '        ? null\n'
                   '        : AboutHomeStartupCacheChild.maybeGetCachedPageChannel(uri, loadInfo);')
    if jar_text.count(JAR) != 1:
        raise RuntimeError("Unexpected jar manifest")
    data = "data:image/x-icon;base64," + base64.b64encode(icon.read_bytes()).decode("ascii")
    html = html.replace("style-src 'self'; img-src 'self'", "style-src 'unsafe-inline'; img-src data:")
    html = html.replace('<link rel="stylesheet" href="style.css">', "<style>\n" + css + "\n</style>")
    html = html.replace('href="wolf.ico"', 'href="' + data + '"').replace('src="wolf.ico"', 'src="' + data + '"')
    html = html.replace("<main>", '<main id="wolf-start-page">')
    for locale, translations in LOCALES.items():
        page = html
        for a, b in translations.items():
            page = page.replace(a, b)
        name = f"wolf-newtab-{locale}.html"
        (content / name).write_text(page, encoding="utf-8", newline="\n")
        entry = f"        content/browser/{name} (content/{name})\n"
        if entry.strip() not in jar_text:
            jar_text = jar_text.replace(JAR, entry + JAR)
    redirect.write_text(source, encoding="utf-8", newline="\n")
    jar.write_text(jar_text, encoding="utf-8", newline="\n")

if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("source", type=Path)
    p.add_argument("homepage", type=Path)
    p.add_argument("icon", type=Path)
    a = p.parse_args()
    apply(a.source, a.homepage, a.icon)
