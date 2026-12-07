"""Create multiresolution Windows and packaged branding assets from WOLF mark."""
import argparse
from pathlib import Path
from PIL import Image

def make(source: Path, ico: Path, branding: Path):
    with Image.open(source) as src:
        image = src.convert("RGBA")
    if image.width != image.height:
        raise ValueError("Expected square WOLF mark")
    image = image.resize((256,256), Image.Resampling.LANCZOS)
    image.save(ico, format="ICO", sizes=[(n,n) for n in (16,24,32,48,64,128,256)])
    with Image.open(ico) as check:
        if not {(16,16),(32,32),(48,48),(256,256)}.issubset(check.ico.sizes()):
            raise RuntimeError("Missing icon sizes")
    for n in (16,32,48,64,128):
        image.resize((n,n),Image.Resampling.LANCZOS).save(branding / f"default{n}.png")
    for n in (70,150):
        image.resize((n,n),Image.Resampling.LANCZOS).save(branding / f"VisualElements_{n}.png")
    print("Generated multi-size WOLF ICO and Windows visual assets")

if __name__ == "__main__":
    p=argparse.ArgumentParser()
    p.add_argument("source",type=Path)
    p.add_argument("ico",type=Path)
    p.add_argument("branding",type=Path)
    a=p.parse_args()
    make(a.source,a.ico,a.branding)
