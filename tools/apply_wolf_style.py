"""Package original WOLF icon and add an accessible, chrome-only visual identity."""
from pathlib import Path
import argparse
import shutil
import xml.etree.ElementTree as ET

MARKER = 'id="wolf-brand-badge"'
ANCHOR = '    <toolbaritem id="PanelUI-button"'
JAR_ANCHOR = '        content/browser/blanktab.html'
RESOURCE = '        content/browser/wolf-brand.ico                (content/wolf-brand.ico)\n'
BADGE = '''    <toolbarbutton id="wolf-brand-badge" class="toolbarbutton-1"
          label="WOLF" image="chrome://browser/content/wolf-brand.ico"
          skipintoolbarset="true" removable="false" overflows="false"
          tooltiptext="WOLF Browser — Home"/>

'''
CSS = '''
/* WOLF EDITION visual identity */
@media not (forced-colors: active) {
  :root:not([privatebrowsingmode]):not([lwtheme]) {
    --toolbar-bgcolor: #202322;
    --toolbar-color: #edf2ef;
    --toolbarbutton-hover-background: #354037;
    --toolbarbutton-active-background: #415344;
    --toolbar-field-focus-border-color: #53fc18;
    --focus-outline-color: #53fc18;
  }
  :root:not([privatebrowsingmode]):not([lwtheme]) #urlbar[focused] > #urlbar-background {
    outline-color: #53fc18 !important;
    border-color: #53fc18 !important;
  }
  :root:not([privatebrowsingmode]):not([lwtheme]) #TabsToolbar {
    background-color: #151816;
    color: #edf2ef;
  }
  :root:not([privatebrowsingmode]):not([lwtheme]) .tabbrowser-tab .tab-background {
    border-radius: 12px 12px 5px 5px;
  }
  :root:not([privatebrowsingmode]):not([lwtheme]) #urlbar-background {
    border-radius: 18px !important;
  }
  :root:not([privatebrowsingmode]):not([lwtheme]) #nav-bar .toolbarbutton-1:hover {
    color: #b7ff9f;
  }
  #wolf-brand-badge {
    color: #53fc18;
  }
}
#wolf-brand-badge {
  gap: 5px;
  padding-inline: 8px;
  align-self: center;
  cursor: pointer;
}
#wolf-brand-badge .toolbarbutton-icon {
  width: 20px;
  height: 20px;
}
#wolf-brand-badge .toolbarbutton-text {
  display: -moz-box !important;
  visibility: visible !important;
  font-weight: 700;
  letter-spacing: 1px;
  margin: 0;
}
:root[privatebrowsingmode] #wolf-brand-badge,
:root[customizing] #wolf-brand-badge {
  display: none;
}
@media (max-width: 760px) {
  #wolf-brand-badge .toolbarbutton-text {
    display: none !important;
  }
}
@media (max-width: 540px) {
  #wolf-brand-badge {
    display: none;
  }
}
'''

def apply(root: Path, icon: Path):
    markup = root / "browser/base/content/navigator-toolbox.inc.xhtml"
    jar = root / "browser/base/jar.mn"
    style = root / "browser/themes/shared/browser-shared.css"
    original = markup.read_text(encoding="utf-8")
    jar_text = jar.read_text(encoding="utf-8")
    style_text = style.read_text(encoding="utf-8")
    ET.fromstring(BADGE.strip())
    if icon.read_bytes()[:4] != b"\x00\x00\x01\x00":
        raise RuntimeError("Invalid WOLF icon")
    if MARKER not in original and original.count(ANCHOR) != 1:
        raise RuntimeError("Unexpected toolbar anchor")
    if RESOURCE.strip() not in jar_text and jar_text.count(JAR_ANCHOR) != 1:
        raise RuntimeError("Unexpected browser jar anchor")
    if MARKER not in original:
        markup.write_text(original.replace(ANCHOR, BADGE + ANCHOR), encoding="utf-8", newline="\n")
    if RESOURCE.strip() not in jar_text:
        jar.write_text(jar_text.replace(JAR_ANCHOR, RESOURCE + JAR_ANCHOR), encoding="utf-8", newline="\n")
    if "/* WOLF EDITION visual identity */" not in style_text:
        style.write_text(style_text + "\n" + CSS, encoding="utf-8", newline="\n")
    shutil.copyfile(icon, root / "browser/base/content/wolf-brand.ico")

if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("source", type=Path)
    p.add_argument("icon", type=Path)
    args = p.parse_args()
    apply(args.source, args.icon)
