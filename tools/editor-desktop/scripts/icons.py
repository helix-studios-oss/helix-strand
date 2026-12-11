"""Writes the app icons in icons/ from branding/strand-mark.svg (needs cairosvg and Pillow).

python3 tools/editor-desktop/scripts/icons.py
"""
import io
from pathlib import Path

import cairosvg
from PIL import Image

HERE = Path(__file__).resolve().parent.parent
SVG = HERE.parent.parent / "branding" / "strand-mark.svg"
OUT = HERE / "icons"


def render(size: int) -> Image.Image:
    png = cairosvg.svg2png(url=str(SVG), output_width=size, output_height=size)
    return Image.open(io.BytesIO(png)).convert("RGBA")


def main() -> None:
    OUT.mkdir(exist_ok=True)
    for name, size in [("32x32.png", 32), ("64x64.png", 64), ("128x128.png", 128), ("128x128@2x.png", 256), ("icon.png", 512)]:
        render(size).save(OUT / name, optimize=True)
    big = render(256)
    big.save(OUT / "icon.ico", sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])
    render(1024).save(OUT / "icon.icns")
    print("icons written to", OUT)


if __name__ == "__main__":
    main()
