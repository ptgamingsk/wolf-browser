"""Add the WOLF profile menu to the pinned Gecko browser chrome."""
from pathlib import Path
import argparse
import xml.etree.ElementTree as ET

MARKER = 'id="wolf-profile-menu"'
ANCHOR = '    <toolbaritem id="PanelUI-button"'
MENU = '''    <toolbaritem id="wolf-profile-container" skipintoolbarset="true" removable="false" overflows="false">
    <toolbarbutton id="wolf-profile-menu"
                   class="toolbarbutton-1 chromeclass-toolbar-additional"
                   type="menu" label="Profiles" hidden="true"
                   skipintoolbarset="true" image="chrome://browser/content/wolf-brand.ico"
                   removable="false" overflows="false">
      <menupopup id="wolf-profile-popup">
        <menuitem id="wolf-profile-default" type="radio" name="wolf-profiles"
                  label="Default profile"/>
        <menuitem id="wolf-profile-creator" type="radio" name="wolf-profiles"
                  label="PTGamingSK"/>
      </menupopup>
    </toolbarbutton>
    </toolbaritem>

'''
CSS = '''
/* WOLF local profile selector */
#wolf-profile-menu {
  border-radius: 18px;
  margin-inline: 4px;
  color: #53fc18;
}
#wolf-profile-menu .toolbarbutton-icon { width: 18px; height: 18px; }
#wolf-profile-menu .toolbarbutton-text {
  display: -moz-box !important;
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
