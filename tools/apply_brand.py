"""Apply a small, auditable UI-only patch to the pinned Firefox source."""
from pathlib import Path
import argparse
import re
import shutil

MARKER = "/* WOLF Browser interface */"
CSS = """
/* WOLF Browser interface */
:root {
  --toolbar-bgcolor: #202322;
  --toolbar-color: #edf2ef;
  --toolbar-field-background-color: #141716;
  --toolbar-field-color: #edf2ef;
  --toolbar-field-focus-background-color: #1d211e;
  --toolbar-field-focus-color: #ffffff;
  --toolbar-field-focus-border-color: #53fc18;
  --lwt-accent-color: #151816;
  --lwt-text-color: #edf2ef;
  --tab-selected-bgcolor: #303a31;
  --tab-selected-textcolor: #edf2ef;
}
#nav-bar, #PersonalToolbar { background-color: #202322; color: #edf2ef; }
#urlbar-background { border-radius: 18px !important; }
#urlbar[focused] > #urlbar-background { outline-color: #53fc18; }
/* WOLF horizontal tab cards 0.2.8.
 * Only normal horizontal tabs; leave native tab geometry, drag and drop,
 * pinned tabs, groups, split views, keyboard focus and container cues intact.
 */
@media (forced-colors: none) and (prefers-contrast: no-preference) {
  #tabbrowser-tabs[orient="horizontal"] .tabbrowser-tab:not([pinned], [multiselected], [usercontextid], [small-stack], [big-stack], tab-group *, tab-split-view-wrapper *) {
    --wolf-tab-card-style: 1;
    --tab-border-radius: 10px;
    --tab-background-color: #242927;
    --tab-background-color-hover: #303b32;
    --tab-background-color-selected: #303a31;
    --tab-border-color: #38423b;
    --tab-border-color-hover: #71935e;
    --tab-border-color-selected: #53fc18;
    --tab-border-color-accent: #53fc18;
    --tab-text-color: #dce5df;
    --tab-text-color-selected: #f4fff0;
    --tab-box-shadow-selected: inset 0 -2px #53fc18, 0 0 5px #53fc1826;
  }
  #tabbrowser-tabs[orient="horizontal"] .tabbrowser-tab:not([pinned], [multiselected], [usercontextid], [small-stack], [big-stack], tab-group *, tab-split-view-wrapper *) > .tab-stack > .tab-background {
    border-color: var(--tab-border-color);
    border-radius: var(--tab-border-radius);
    background-color: var(--tab-background-color);
  }
  #tabbrowser-tabs[orient="horizontal"] .tabbrowser-tab:not([pinned], [selected], [multiselected], [usercontextid], [small-stack], [big-stack], tab-group *, tab-split-view-wrapper *):hover > .tab-stack > .tab-background {
    border-color: var(--tab-border-color-hover);
    background-color: var(--tab-background-color-hover);
  }
  #tabbrowser-tabs[orient="horizontal"] .tabbrowser-tab[selected]:not([pinned], [multiselected], [usercontextid], [small-stack], [big-stack], tab-group *, tab-split-view-wrapper *) > .tab-stack > .tab-background {
    background: var(--tab-background-color-selected);
    border-color: var(--tab-border-color-selected);
    box-shadow: var(--tab-box-shadow-selected);
  }
  #tabbrowser-tabs[orient="horizontal"]:not([movingtab], [movingtab-group]) .tabbrowser-tab:not([pinned], [multiselected], [usercontextid], [small-stack], [big-stack], tab-group *, tab-split-view-wrapper *):active > .tab-stack > .tab-background {
    filter: brightness(1.08);
  }
  @media (prefers-reduced-motion: no-preference) {
    #tabbrowser-tabs[orient="horizontal"]:not([movingtab], [movingtab-group]) .tabbrowser-tab:not([pinned], [multiselected], [usercontextid], [small-stack], [big-stack], tab-group *, tab-split-view-wrapper *) > .tab-stack > .tab-background {
      transition: background-color 140ms ease, border-color 140ms ease, box-shadow 140ms ease, filter 100ms ease;
    }
  }
}
"""

def apply(root: Path, icon: Path):
    brand = root / "browser/branding/unofficial"
    ftl = brand / "locales/en-US/brand.ftl"
    props = brand / "locales/en-US/brand.properties"
    config = brand / "configure.sh"
    style = root / "browser/themes/shared/browser-shared.css"
    replacements = [
        (ftl, r"(?m)^(-brand-(?:shorter-name|short-name|shortcut-name|full-name|product-name)\s*=\s*).+$", r"\g<1>WOLF Browser", 5),
        (props, r"(?m)^(brand(?:ShorterName|ShortName|FullName)=).+$", r"\g<1>WOLF Browser", 3),
        (config, r"(?m)^MOZ_APP_DISPLAYNAME=.+$", "MOZ_APP_DISPLAYNAME='WOLF Browser'", 1),
    ]
    outputs = []
    for path, pattern, replacement, expected in replacements:
        original = path.read_text(encoding="utf-8")
        updated, n = re.subn(pattern, replacement, original)
        if n != expected:
            raise RuntimeError(f"Unexpected upstream format in {path}: {n} matches")
        outputs.append((path, updated))
    original_style = style.read_text(encoding="utf-8")
    if MARKER not in original_style:
        outputs.append((style, original_style + "\n" + CSS))
    if icon.read_bytes()[:4] != b"\x00\x00\x01\x00":
        raise RuntimeError("Invalid WOLF ICO")
    for path, updated in outputs:
        path.write_text(updated, encoding="utf-8", newline="\n")
    for name in ("firefox.ico", "firefox64.ico"):
        shutil.copyfile(icon, brand / name)
    print("Branding source patch applied; binary icon still depends on build mode.")

if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("source", type=Path)
    p.add_argument("icon", type=Path)
    args = p.parse_args()
    apply(args.source, args.icon)
