"""Add the WOLF profile menu to the pinned Gecko browser chrome."""
from pathlib import Path
import argparse
import xml.etree.ElementTree as ET

MARKER = 'id="wolf-profile-menu"'
ANCHOR = '    <toolbaritem id="PanelUI-button"'
MENU = '''    <toolbarbutton id="wolf-profile-menu"
                   class="toolbarbutton-1"
                   type="menu" label="Profiles" hidden="true"
                   skipintoolbarset="true" image="chrome://browser/content/wolf-brand.ico"
                   removable="false" overflows="false">
      <menupopup id="wolf-profile-popup"/>
    </toolbarbutton>

'''
CSS = '''
/* WOLF local profile selector */
#wolf-profile-menu {
  border-radius: 18px;
  margin-inline: 4px;
  flex: 0 0 auto;
  min-width: 32px;
  color: #53fc18;
}
#wolf-profile-menu .toolbarbutton-icon {
  display: block !important;
  visibility: visible !important;
  flex: 0 0 26px !important;
  width: 26px !important;
  height: 26px !important;
  min-width: 26px !important;
  min-height: 26px !important;
  max-width: 26px !important;
  max-height: 26px !important;
  border-radius: 50%;
  object-fit: cover;
  list-style-image: var(--wolf-profile-avatar, url("chrome://browser/content/wolf-brand.ico")) !important;
}
:root[wolf-profiles-active="true"] #nav-bar #fxa-toolbar-menu-button {
  display: none !important;
}
:root[wolf-profiles-active="true"] :is(#appMenu-fxa-status2, #appMenu-fxa-signed-out-row,
  #appMenu-nova-fxa-label, #appMenu-fxa-sign-in-promo, #appMenu-create-profile-button,
  #appMenu-profiles-button, #PanelUI-history-sync-promo, #PanelUI-bookmarks-sync-promo) {
  display: none !important;
}
#PanelUI-button > #wolf-profile-menu:not([hidden]) { display: flex !important; visibility: visible !important; }
#wolf-profile-menu .toolbarbutton-text {
  display: flex !important;
  visibility: visible !important;
  max-width: 140px;
  padding-inline: 5px;
}
'''

def apply(root: Path, script: Path):
    markup = root / "browser/base/content/navigator-toolbox.inc.xhtml"
    main = root / "browser/base/content/browser-main.js"
    css = root / "browser/themes/shared/browser-shared.css"
    original = markup.read_text(encoding="utf-8")
    main_text = main.read_text(encoding="utf-8")
    css_text = css.read_text(encoding="utf-8")
    js = script.read_text(encoding="utf-8")
    ET.fromstring(MENU.strip())
    if MARKER not in original:
        if original.count(ANCHOR) != 1:
            raise RuntimeError("Unexpected toolbar anchor")
        markup.write_text(original.replace(ANCHOR, MENU + ANCHOR), encoding="utf-8", newline="\n")
    if "function initWolfProfileMenu(" not in main_text:
        main.write_text(main_text + "\n" + js, encoding="utf-8", newline="\n")
    if "/* WOLF local profile selector */" not in css_text:
        css.write_text(css_text + "\n" + CSS, encoding="utf-8", newline="\n")

if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("source", type=Path)
    p.add_argument("script", type=Path)
    args = p.parse_args()
    apply(args.source, args.script)
