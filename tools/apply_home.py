"""Install the local WOLF homepage startup hook without changing Gecko privileges."""
from pathlib import Path
import argparse

def apply(root: Path, script: Path):
    main = root / "browser/base/content/browser-main.js"
    original = main.read_text(encoding="utf-8")
    if "function initWolfHome(" not in original:
        main.write_text(original + "\n" + script.read_text(encoding="utf-8"), encoding="utf-8", newline="\n")

if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("source", type=Path)
    p.add_argument("script", type=Path)
    args = p.parse_args()
    apply(args.source, args.script)
