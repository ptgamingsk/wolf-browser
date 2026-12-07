"""Package WOLF start-page assets in Gecko's existing safe about-page path."""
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
           "Lokálna domovská stránka": "Místní domovská stránka", "Vývojová verzia": "Vývojová verze",
           "Prispôsobiť": "Přizpůsobit", "Prispôsobenie stránky": "Přizpůsobení stránky",
           "Pozadie": "Pozadí", "Názov odkazu": "Název odkazu", "Pridať odkaz": "Přidat odkaz",
           "Obnoviť predvolené": "Obnovit výchozí", "Adresa HTTPS alebo HTTP": "Adresa HTTPS nebo HTTP"},
    "en": {"lang=\"sk\"": "lang=\"en\"", "Vyhľadávanie Google": "Google search",
           "Čo hľadáš?": "What are you looking for?", "Hľadať": "Search", "Rýchle odkazy": "Quick links",
           "Lokálna domovská stránka": "Local start page", "Vývojová verzia": "Development version",
           "Prispôsobiť": "Customize", "Prispôsobenie stránky": "Customize page", "Pozadie": "Background",
           "Názov odkazu": "Link name", "Adresa HTTPS alebo HTTP": "HTTPS or HTTP address",
           "Pridať odkaz": "Add link", "Obnoviť predvolené": "Restore defaults", "Hotovo": "Done"},
}
GETTER = """    // WOLF static new tab
    if (Services.prefs.getBoolPref("wolf.newtab.enabled", true)) {
      const code = Services.locale.appLocaleAsBCP47.split("-")[0];
      const language = code === "sk" || code === "cs" ? code : "en";
      return "chrome://browser/content/wolf-newtab-" + language + ".html";
    }
"""

# Only the two explicitly allowed internal start pages can request this
# fixed, validated profile preference. Never expose a generic pref writer.
WOLF_PARENT_CASES = '''      case "WOLF:ReadStartSettings":
      case "WOLF:WriteStartSettings":
      case "WOLF:ReadFavicon": {
        const wg = this.manager;
        const uri = wg?.documentURI?.spec;
        if (!Services.prefs.getBoolPref("wolf.newtab.enabled", true) ||
            !["about:newtab", "about:home"].includes(uri) ||
            this.browsingContext !== this.browsingContext.top ||
            !wg.documentPrincipal ||
            wg.documentPrincipal.originAttributes.privateBrowsingId !== 0) {
          return null;
        }
        if (message.name === "WOLF:ReadFavicon") {
          const raw = message.data;
          if (typeof raw !== "string" || raw.length > 2048) return null;
          try {
            const uri = Services.io.newURI(raw);
            if (!(uri.schemeIs("https") || uri.schemeIs("http")) ||
                !uri.host || uri.userPass) return null;
            // Do not expose arbitrary history lookups; only saved quick links.
            const saved = JSON.parse(Services.prefs.getStringPref("wolf.start.settings.v1", "null"));
            if (!Array.isArray(saved?.links) || !saved.links.some(link => link.url === uri.spec)) return null;
            const { PlacesUtils } = ChromeUtils.importESModule("resource://gre/modules/PlacesUtils.sys.mjs");
            const favicon = await PlacesUtils.favicons.getFaviconForPage(uri, 32);
            const data = favicon?.dataURI?.spec;
            if (typeof data !== "string" || data.length > 100000 ||
                !/^data:image\/(?:png|jpeg|gif|webp|x-icon|vnd\.microsoft\.icon|svg\+xml)[;,]/i.test(data)) return null;
            return data;
          } catch {
            return null;
          }
        }
        const key = "wolf.start.settings.v1";
        if (message.name === "WOLF:ReadStartSettings") {
          return Services.prefs.getStringPref(key, "null");
        }
        const raw = message.data;
        if (typeof raw !== "string" || raw.length > 48000 || Services.prefs.prefIsLocked(key)) {
          return false;
        }
        try {
          const value = JSON.parse(raw);
          if (!value || !["wolf", "dark", "ice"].includes(value.theme) ||
              !Array.isArray(value.links) || value.links.length > 16) {
            return false;
          }
          const links = [];
          for (const item of value.links) {
            if (!item || typeof item.name !== "string" ||
                !item.name.trim() || item.name.length > 40 ||
                typeof item.url !== "string" || item.url.length > 2048) {
              return false;
            }
            const uri = Services.io.newURI(item.url);
            if (!(uri.schemeIs("https") || uri.schemeIs("http")) ||
                !uri.host || uri.userPass) {
              return false;
            }
            links.push({name: item.name, url: uri.spec});
          }
          Services.prefs.setStringPref(key, JSON.stringify({theme: value.theme, links}));
          return true;
        } catch {
          return false;
        }
      }
'''
def patch_storage(root: Path):
    access = root / "toolkit/modules/RemotePageAccessManager.sys.mjs"
    parent = root / "browser/actors/AboutNewTabParent.sys.mjs"
    child = root / "browser/actors/AboutNewTabChild.sys.mjs"
    # Unit-test fixtures can exercise the page patch independently.
    a = access.read_text(encoding="utf-8")
    b = parent.read_text(encoding="utf-8")
    c = child.read_text(encoding="utf-8")
    for page in ("about:newtab", "about:home"):
        anchor = '    "' + page + '": {\n'
        entry = anchor + '      RPMSendQuery: ["WOLF:ReadStartSettings", "WOLF:WriteStartSettings", "WOLF:ReadFavicon"],\n'
        if entry not in a:
            if a.count(anchor) != 1:
                raise RuntimeError("Unexpected about page allowlist")
            a = a.replace(anchor, entry)
    anchor = "    switch (message.name) {\n"
    if 'case "WOLF:ReadStartSettings":' not in b:
        if b.count(anchor) != 1:
            raise RuntimeError("Unexpected newtab parent actor")
        b = b.replace(anchor, anchor + WOLF_PARENT_CASES)
    # Do not inject Firefox's activity stream scripts over the custom document.
    anchor = '    } else if (event.type == "DOMContentLoaded") {\n'
    guard = '      if (this.document.getElementById("wolf-start-page")) return;\n'
    if guard not in c:
        if c.count(anchor) != 1:
            raise RuntimeError("Unexpected newtab child actor")
        c = c.replace(anchor, anchor + guard)
    for path, data in ((access, a), (parent, b), (child, c)):
        path.write_text(data, encoding="utf-8", newline="\n")

def apply(root: Path, homepage: Path, icon: Path):
    redirect = root / "browser/components/newtab/AboutNewTabRedirector.sys.mjs"
    jar = root / "browser/base/jar.mn"
    content = root / "browser/base/content"
    source = redirect.read_text(encoding="utf-8")
    jar_text = jar.read_text(encoding="utf-8")
    html = (homepage / "index.html").read_text(encoding="utf-8")
    css = (homepage / "style.css").read_text(encoding="utf-8")
    script = (homepage / "start.js").read_text(encoding="utf-8")
    tag = '<script src="start.js" defer></script>'
    if html.count(tag) != 1 or "<script" in html.replace(tag, "").lower() or "</style" in css.lower():
        raise RuntimeError("Unexpected WOLF page scripts")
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
    mark = "data:image/png;base64," + base64.b64encode((homepage / "wolf-mark.png").read_bytes()).decode("ascii")
    html = html.replace("style-src 'self'; img-src 'self' data:; script-src 'self'", "style-src 'unsafe-inline'; img-src data:; script-src chrome://browser/content/wolf-start.js")
    html = html.replace(tag, '<script src="chrome://browser/content/wolf-start.js" defer></script>')
    html = html.replace('href="wolf-mark.png"', 'href="' + mark + '"').replace('src="wolf-mark.png"', 'src="' + mark + '"')
    (content / "wolf-start.js").write_text(script, encoding="utf-8", newline="\n")
    entry = "        content/browser/wolf-start.js (content/wolf-start.js)\n"
    if entry.strip() not in jar_text:
        jar_text = jar_text.replace(JAR, entry + JAR)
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
    patch_storage(a.source)
