"""WOLF visible identity. Keep upstream security, updates and sync intact."""
from pathlib import Path
import argparse

MENU_ANCHOR = '      <toolbarseparator id="appMenu-fxa-separator" class="proton-zap"/>'
HELP_ANCHOR = '      <toolbarbutton id="appMenu-help-button2"'
PROFILE = '''      <toolbarbutton id="appMenu-wolf-profiles"
                     class="subviewbutton"
                     label="WOLF Profiles" hidden="true"/>
'''
SUPPORT = '''      <toolbarbutton id="appMenu-wolf-support"
                     class="subviewbutton"
                     label="WOLF Browser — project and support"/>
'''
OLD_SYNC = 'pane-account-sync-title2 = Account and sync\n    .title = Account and sync'
NEW_SYNC = 'pane-account-sync-title2 = Mozilla account and sync (legacy)\n    .title = Mozilla account and sync (legacy)'
ABOUT_ANCHOR = '          <description class="text-blurb" id="currentChannelText"'
ABOUT = '''          <description class="text-blurb" id="wolf-build-identity">WOLF Browser 0.4.7 — PTGamingSK. Experimental Gecko-based build. WOLF Update and manual bookmark synchronization are experimental.</description>
'''

def insert(text, anchor, addition):
    if addition in text:
        return text
    if text.count(anchor) != 1:
        raise RuntimeError("Unexpected upstream identity anchor: " + anchor)
    return text.replace(anchor, addition + anchor, 1)

def apply(root):
    menu = root / "browser/base/content/appmenu-viewcache.inc.xhtml"
    prefs = root / "browser/locales/en-US/browser/preferences/preferences.ftl"
    about = root / "browser/base/content/aboutDialog.xhtml"
    original = menu.read_text(encoding="utf-8")
    updated = insert(insert(original, MENU_ANCHOR, PROFILE), HELP_ANCHOR, SUPPORT)
    pref = prefs.read_text(encoding="utf-8")
    if NEW_SYNC not in pref:
        if pref.count(OLD_SYNC) != 1:
            raise RuntimeError("Unexpected sync preference label")
        pref = pref.replace(OLD_SYNC, NEW_SYNC, 1)
    about_text = insert(about.read_text(encoding="utf-8"), ABOUT_ANCHOR, ABOUT)
    for path, content in ((menu, updated), (prefs, pref), (about, about_text)):
        path.write_text(content, encoding="utf-8", newline="\n")

if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("source", type=Path)
    apply(parser.parse_args().source)
