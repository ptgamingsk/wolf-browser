"""Apply a small, auditable WOLF branding overlay to pinned Firefox source.
No credentials, browser databases, or existing profiles are read.
"""
from pathlib import Path
import argparse
import json
import re
import shutil
import subprocess

ROOT = Path(__file__).resolve().parents[1]
LOCK = json.loads((ROOT / "upstream.lock.json").read_text(encoding="utf-8"))
BRANDING = Path("browser/branding/unofficial")
PATCHES = {
    "configure.sh": {"MOZ_APP_DISPLAYNAME=Nightly": 'MOZ_APP_DISPLAYNAME="WOLF Browser"'},
    "locales/en-US/brand.ftl": {
        "-brand-shorter-name = Nightly": "-brand-shorter-name = WOLF",
        "-brand-short-name = Nightly": "-brand-short-name = WOLF",
        "-brand-shortcut-name = Nightly": "-brand-shortcut-name = WOLF Browser",
        "-brand-full-name = Nightly": "-brand-full-name = WOLF Browser",
        "-brand-product-name = Firefox": "-brand-product-name = WOLF Browser",
        "-vendor-short-name = Mozilla": "-vendor-short-name = PTGamingSK",
    },
    "locales/en-US/brand.properties": {
        "brandShorterName=Nightly": "brandShorterName=WOLF",
        "brandShortName=Nightly": "brandShortName=WOLF",
        "brandFullName=Nightly": "brandFullName=WOLF Browser",
    },
}

def transform(text, replacements):
    for old, new in replacements.items():
        pattern = r"(?m)^" + re.escape(old) + r"$"
        if len(re.findall(pattern, text)) != 1:
            raise ValueError(f"Unexpected upstream value: {old}")
        text = re.sub(pattern, lambda _: new, text)
    return text

def apply(source, check_only=False, fixture=False):
    source = source.resolve()
    if not fixture:
        actual = subprocess.check_output(["git", "-C", str(source), "rev-parse", "HEAD"], text=True).strip()
        if actual != LOCK["revision"]:
            raise ValueError("Source revision differs from upstream.lock.json")
    output = {}
    for rel, changes in PATCHES.items():
        path = source / BRANDING / rel
        output[path] = transform(path.read_text(encoding="utf-8"), changes)
    icon = ROOT / "assets/wolf.ico"
    if not icon.is_file() or icon.read_bytes()[:4] != b"\x00\x00\x01\x00":
        raise ValueError("Invalid WOLF icon")
    for name in ("firefox.ico", "firefox64.ico"):
        if not (source / BRANDING / name).is_file():
            raise ValueError(f"Missing upstream icon {name}")
    if not check_only:
        for path, content in output.items():
            path.write_text(content, encoding="utf-8", newline="\n")
        for name in ("firefox.ico", "firefox64.ico"):
            shutil.copyfile(icon, source / BRANDING / name)
        shutil.copyfile(ROOT / "mozconfig.wolf", source / "mozconfig")
    print("WOLF overlay validated" if check_only else "WOLF source overlay applied")

if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("source", type=Path)
    p.add_argument("--check", action="store_true")
    args = p.parse_args()
    apply(args.source, args.check)
