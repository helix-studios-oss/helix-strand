"""Renders the MonoGame player's font atlas (engines/monogame/Strand.MonoGame/Font/strand-font.png and
strand-font.json) from DejaVu Sans, so the player needs no content pipeline. Printable ASCII and
Latin-1 (accents, ñ, ¿, ¡). Run it again only to change the font or its size.

    python3 tools/monogame/make-font.py [path/to/DejaVuSans.ttf]
"""
import json
import os
import sys

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "engines", "monogame", "Strand.MonoGame", "Font")
SIZE = 48
WIDTH = 1024
CHARS = [chr(c) for c in range(32, 127)] + [chr(c) for c in range(161, 256)] + ["…", "›", "—", "–", "’", "“", "”", "•", "×"]


def main():
    path = sys.argv[1] if len(sys.argv) > 1 else "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"
    font = ImageFont.truetype(path, SIZE)
    ascent, descent = font.getmetrics()
    line = ascent + descent
    pad = 2
    glyphs = {}
    x = y = pad
    cells = []
    for ch in CHARS:
        advance = font.getlength(ch)
        left, top, right, bottom = font.getbbox(ch, anchor="ls")
        w = max(1, int(round(max(advance, right))) - min(0, left) + 2)
        if x + w + pad > WIDTH:
            x = pad
            y += line + pad
        cells.append((ch, x, y, w, min(0, left)))
        glyphs[ch] = {"x": x, "y": y, "w": w, "ox": min(0, left) - 1, "advance": round(advance, 3)}
        x += w + pad
    height = 1
    while height < y + line + pad:
        height *= 2
    atlas = Image.new("LA", (WIDTH, height), (255, 0))
    mask = Image.new("L", (WIDTH, height), 0)
    draw = ImageDraw.Draw(mask)
    for ch, cx, cy, w, left in cells:
        draw.text((cx - left + 1, cy + ascent), ch, font=font, fill=255, anchor="ls")
    atlas.putalpha(mask)
    os.makedirs(OUT, exist_ok=True)
    atlas.save(os.path.join(OUT, "strand-font.png"), optimize=True)
    meta = {"font": "DejaVu Sans", "size": SIZE, "lineHeight": line, "ascent": ascent, "glyphs": glyphs}
    with open(os.path.join(OUT, "strand-font.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump(meta, f, ensure_ascii=False, separators=(",", ":"))
        f.write("\n")
    print(f"wrote {len(glyphs)} glyphs, atlas {WIDTH}x{height}")


if __name__ == "__main__":
    main()
