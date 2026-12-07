"""Add WOLF quick settings to Gecko's native settings architecture."""
from pathlib import Path
import argparse
import json

PREFS = "browser/components/preferences"
NAV_ANCHOR = '      <html:moz-page-nav-button id="category-home"'
NAV = '''      <html:moz-page-nav-button id="category-wolf-settings"
        view="paneWolfSettings"
        iconsrc="chrome://browser/skin/preferences/category-general.svg"
        data-l10n-id="wolf-settings-nav">
      </html:moz-page-nav-button>
'''
PANE_ANCHOR = "\n  sync: {\n"
PANE = '''
  wolfSettings: {
    l10nId: "wolf-settings-heading",
    iconSrc: "chrome://browser/skin/preferences/category-general.svg",
    groupIds: ["wolfMemory", "wolfQuickLinks"],
    module: "chrome://browser/content/preferences/config/wolf-settings.mjs",
  },
'''
JAR_ANCHOR = "   content/browser/preferences/config/account-sync.mjs"
JAR = "   content/browser/preferences/config/wolf-settings.mjs              (config/wolf-settings.mjs)\n"
MODULE = '''// Native WOLF settings; no change to default performance or security policy.
import { Preferences } from "chrome://global/content/preferences/Preferences.mjs";
import { SettingGroupManager } from "chrome://browser/content/preferences/config/SettingGroupManager.mjs";

Preferences.addAll([
  { id: "browser.tabs.unloadOnLowMemory", type: "bool" },
  { id: "browser.tabs.remote.warmup.enabled", type: "bool" },
]);
Preferences.addSetting({ id: "wolfMemoryUnload", pref: "browser.tabs.unloadOnLowMemory" });
Preferences.addSetting({ id: "wolfMemoryWarmup", pref: "browser.tabs.remote.warmup.enabled" });
SettingGroupManager.registerGroup("wolfMemory", {
  l10nId: "wolf-memory-heading", headingLevel: 2, card: "always",
  items: [
    { id: "wolfMemoryUnload", control: "moz-checkbox", l10nId: "wolf-memory-unload" },
    { id: "wolfMemoryWarmup", control: "moz-checkbox", l10nId: "wolf-memory-warmup" },
  ],
});
const links = [
  ["wolfUnloads", "wolf-link-unloads", "about:unloads"],
  ["wolfProcesses", "wolf-link-processes", "about:processes"],
  ["wolfPasswords", "wolf-link-passwords", "about:logins"],
  ["wolfDownloads", "wolf-link-downloads", "about:downloads"],
  ["wolfTranslation", "wolf-link-translation", "about:preferences#general-translations"],
  ["wolfDownloadSettings", "wolf-link-download-settings", "about:preferences#general"],
];
for (const [id] of links) Preferences.addSetting({ id });
Preferences.addSetting({ id: "wolfQuickLinksGroup" });
SettingGroupManager.registerGroup("wolfQuickLinks", {
  l10nId: "wolf-links-heading", headingLevel: 2,
  items: [{
    id: "wolfQuickLinksGroup", control: "moz-box-group",
    items: links.map(([id, l10nId, href]) => ({
      id, l10nId, control: "moz-box-link", controlAttrs: { href },
    })),
  }],
});
'''
LOCALES = {
 "sk": ["WOLF nastavenia", "Výkon a pamäť", "Uvoľňovať karty pri nedostatku pamäte", "Predbežne pripravovať karty na rýchle prepínanie", "Natívne nástroje prehliadača", "Uvoľnenie kariet", "Využitie pamäte a procesory", "Správca hesiel", "Stiahnuté súbory", "Nastavenia prekladu stránok", "Nastavenia sťahovania"],
 "cs": ["WOLF nastavení", "Výkon a paměť", "Uvolňovat karty při nedostatku paměti", "Předběžně připravovat karty pro rychlé přepínání", "Nativní nástroje prohlížeče", "Uvolnění karet", "Využití paměti a procesory", "Správce hesel", "Stažené soubory", "Nastavení překladu stránek", "Nastavení stahování"],
 "en-US": ["WOLF Settings", "Performance and memory", "Unload tabs when memory is low", "Warm up tabs for faster switching", "Native browser tools", "Unload tabs", "Memory and processes", "Password manager", "Downloads", "Website translation settings", "Download settings"],
}
def translations(locale):
    title, memory, unload, warmup, links, *labels = LOCALES[locale]
    ids = ["unloads", "processes", "passwords", "downloads", "translation", "download-settings"]
    return (
        "\n# WOLF quick settings\n"
        f"wolf-settings-nav = {title}\n    .title = {title}\n"
        f"wolf-settings-heading =\n    .heading = {title}\n"
        f"wolf-memory-heading =\n    .label = {memory}\n"
        f"wolf-memory-unload =\n    .label = {unload}\n"
        f"wolf-memory-warmup =\n    .label = {warmup}\n"
        f"wolf-links-heading =\n    .label = {links}\n"
        + "".join(f"wolf-link-{id} =\n    .label = {label}\n" for id, label in zip(ids, labels))
    )
def insert(text, anchor, addition):
    if addition in text:
        if text.count(addition) != 1: raise RuntimeError("Duplicate patch")
        return text
    if text.count(anchor) != 1: raise RuntimeError("Unexpected upstream anchor: " + anchor)
    return text.replace(anchor, addition + anchor, 1)
def apply(source, l10n):
    base = source / PREFS
    paths = {
        base / "preferences.xhtml": (NAV_ANCHOR, NAV),
        base / "preferences.js": (PANE_ANCHOR, PANE),
        base / "jar.mn": (JAR_ANCHOR, JAR),
    }
    output = {p: insert(p.read_text(encoding="utf-8"), a, v) for p,(a,v) in paths.items()}
    for locale in LOCALES:
        p = (source / "browser/locales/en-US/browser/preferences/preferences.ftl" if locale == "en-US"
             else l10n / locale / "browser/browser/preferences/preferences.ftl")
        text = p.read_text(encoding="utf-8")
        block = translations(locale)
        if "wolf-settings-nav =" in text and block not in text: raise RuntimeError("Unexpected translation")
        output[p] = text if block in text else text.rstrip("\n") + "\n" + block
    module = base / "config/wolf-settings.mjs"
    if module.exists() and module.read_text(encoding="utf-8") != MODULE: raise RuntimeError("Unknown WOLF module")
    output[module] = MODULE
    for p, content in output.items(): p.write_text(content, encoding="utf-8", newline="\n")

if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("source", type=Path)
    parser.add_argument("l10n", type=Path)
    args = parser.parse_args()
    apply(args.source, args.l10n)
