"""Add an isolated WOLF Sync settings preview to pinned Gecko. No data or network access."""
from pathlib import Path
import argparse

PREFS = "browser/components/preferences"
NAV_ANCHOR = '      <html:moz-page-nav-button id="category-home"'
NAV = '''      <html:moz-page-nav-button id="category-wolf-sync"
        view="paneWolfSync"
        iconsrc="chrome://browser/skin/sync.svg"
        data-l10n-id="wolf-sync-nav">
      </html:moz-page-nav-button>
'''
PANE_ANCHOR = "\n  sync: {\n"
PANE = '''
  wolfSync: {
    l10nId: "wolf-sync-heading",
    iconSrc: "chrome://browser/skin/sync.svg",
    groupIds: ["wolfSyncStatus"],
    module: "chrome://browser/content/preferences/config/wolf-sync.mjs",
  },
'''
JAR_ANCHOR = "   content/browser/preferences/config/account-sync.mjs"
JAR = "   content/browser/preferences/config/wolf-sync.mjs                  (config/wolf-sync.mjs)\n"
MODULE = '''// WOLF Sync lab: only a local status preview; no sync is performed.
import { Preferences } from "chrome://global/content/preferences/Preferences.mjs";
import { SettingGroupManager } from "chrome://browser/content/preferences/config/SettingGroupManager.mjs";

Preferences.addSetting({ id: "wolfSyncConnectionStatus" });
Preferences.addSetting({ id: "wolfSyncDataScope" });
SettingGroupManager.registerGroup("wolfSyncStatus", {
  l10nId: "wolf-sync-group",
  headingLevel: 2,
  card: "always",
  items: [
    {
      id: "wolfSyncConnectionStatus",
      control: "moz-box-item",
      l10nId: "wolf-sync-connection",
      iconSrc: "chrome://global/skin/icons/info.svg",
    },
    {
      id: "wolfSyncDataScope",
      control: "moz-box-item",
      l10nId: "wolf-sync-scope",
    },
  ],
});
'''
LOCALES = {
    "en-US": ("Connection", "Not connected — experimental preview",
              "WOLF Sync does not send or modify any data in this build.",
              "Planned: bookmarks", "Cloud connection and manual synchronization are not available yet."),
    "sk": ("Pripojenie", "Nepripojené — experimentálna verzia",
           "WOLF Sync v tomto zostavení neposiela ani nemení žiadne údaje.",
           "Pripravujeme: záložky", "Cloudové pripojenie a ručná synchronizácia ešte nie sú dostupné."),
    "cs": ("Připojení", "Nepřipojeno — experimentální verze",
           "WOLF Sync v tomto sestavení neodesílá ani nemění žádná data.",
           "Připravujeme: záložky", "Cloudové připojení a ruční synchronizace zatím nejsou dostupné."),
}

def translations(locale):
    group, status, description, scope, scope_description = LOCALES[locale]
    return f"""
# WOLF Sync lab; independent from Mozilla accounts.
wolf-sync-nav = WOLF Sync
    .title = WOLF Sync
wolf-sync-heading =
    .heading = WOLF Sync
wolf-sync-group =
    .label = {group}
wolf-sync-connection =
    .label = {status}
    .description = {description}
wolf-sync-scope =
    .label = {scope}
    .description = {scope_description}
"""

def insert(text, anchor, addition):
    if addition in text:
        if text.count(addition) != 1:
            raise RuntimeError("Duplicate WOLF patch")
        return text
    if text.count(anchor) != 1:
        raise RuntimeError(f"Unexpected upstream anchor: {anchor}")
    return text.replace(anchor, addition + anchor, 1)

def apply(source, l10n):
    base = source / PREFS
    paths = {
        base / "preferences.xhtml": (NAV_ANCHOR, NAV),
        base / "preferences.js": (PANE_ANCHOR, PANE),
        base / "jar.mn": (JAR_ANCHOR, JAR),
    }
    # Prepare and validate everything before modifying the checkout.
    output = {p: insert(p.read_text(encoding="utf-8"), a, v)
              for p, (a, v) in paths.items()}
    for locale in LOCALES:
        p = (source / "browser/locales/en-US/browser/preferences/preferences.ftl"
             if locale == "en-US" else
             l10n / locale / "browser/browser/preferences/preferences.ftl")
        content = p.read_text(encoding="utf-8")
        block = translations(locale)
        if "wolf-sync-nav =" in content and block not in content:
            raise RuntimeError(f"Unexpected existing WOLF translation: {locale}")
        output[p] = content if block in content else content.rstrip("\n") + "\n" + block
    module = base / "config/wolf-sync.mjs"
    if module.exists() and module.read_text(encoding="utf-8") != MODULE:
        raise RuntimeError("Unexpected existing WOLF Sync module")
    output[module] = MODULE
    for p, content in output.items():
        p.write_text(content, encoding="utf-8", newline="\n")

if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("source", type=Path)
    p.add_argument("l10n", type=Path)
    a = p.parse_args()
    apply(a.source, a.l10n)
