"""Adjust product terms in the pinned Mozilla locale checkout, preserving attribution."""
from pathlib import Path
import argparse
import re
import json

REVISION = "4ff524a4482d9459369ca69e5ee39ed1ce0e3a08"
SYNC = {
    "sk": ("Účet a synchronizácia", "Účet Mozilla a synchronizácia (pôvodná)"),
    "cs": ("Účet a synchronizace", "Účet Mozilla a synchronizace (původní)"),
}

def apply(source, l10n):
    revisions = json.loads((source / "browser/locales/l10n-changesets.json").read_text(encoding="utf-8"))
    for locale, (old, new) in SYNC.items():
        if revisions[locale]["revision"] != REVISION:
            raise RuntimeError("Locale revision no longer matches pinned Gecko")
        brand = l10n / locale / "browser/branding/official/brand.ftl"
        pref = l10n / locale / "browser/browser/preferences/preferences.ftl"
        text = brand.read_text(encoding="utf-8")
        # Only product terms, not Mozilla vendor terms or trademark notices.
        pattern = r"(?m)^-brand-(?:shorter-name|short-name|shortcut-name|full-name|product-name)\s*=[^\n]*(?:\n[ \t]+[^\n]*)*"
        def rename(match):
            return re.sub(r"(?:Mozilla )?Firefox(?:om|em|u|e)?\b", "WOLF Browser", match.group())
        changed, count = re.subn(pattern, rename, text)
        if count != 5:
            raise RuntimeError(f"Unexpected brand terms for {locale}: {count}")
        brand.write_text(changed, encoding="utf-8", newline="\n")
        props = brand.with_name("brand.properties")
        if props.exists():
            content = props.read_text(encoding="utf-8")
            content = re.sub(r"(?m)^(brand(?:ShorterName|ShortName|FullName)=).+$", r"\g<1>WOLF Browser", content)
            props.write_text(content, encoding="utf-8", newline="\n")
        text = pref.read_text(encoding="utf-8")
        old_block = f"pane-account-sync-title2 = {old}\n    .title = {old}"
        new_block = f"pane-account-sync-title2 = {new}\n    .title = {new}"
        if new_block not in text:
            if text.count(old_block) != 1:
                raise RuntimeError(f"Unexpected sync label for {locale}")
            text = text.replace(old_block, new_block)
        pref.write_text(text, encoding="utf-8", newline="\n")
if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("source", type=Path)
    p.add_argument("l10n", type=Path)
    a = p.parse_args()
    apply(a.source, a.l10n)
