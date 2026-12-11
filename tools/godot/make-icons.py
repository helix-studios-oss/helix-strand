"""Writes the Godot addon's icons from Lucide SVGs (https://lucide.dev, ISC license):
addons/strand/icons/*.svg for the node types, and addons/strand/Editor/node-icons.json with every icon
the Godot catalog uses, which the Event inspector draws on its cards.

    python3 tools/godot/make-icons.py --lucide <path to lucide-static/icons>
"""
import argparse
import json
import os
import re

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ADDON = os.path.join(ROOT, "engines", "godot", "addons", "strand")
CATALOG = os.path.join(ROOT, "engines", "godot", "catalog", "godot.catalog.json")

# Node type icons: Lucide glyph and color (the same as the Unity package's badges).
TYPES = {
    "strand-variables": ("variable", "#3B82F6"),
    "strand-save-state": ("save", "#16A34A"),
}
# Icons the inspector uses besides the catalog's.
EXTRA = ["zap", "list-ordered", "circle-help", "plus", "trash-2", "chevron-up", "chevron-down", "copy", "braces", "triangle-alert", "x"]


def lucide_svg(lucide, name):
    with open(os.path.join(lucide, name + ".svg"), encoding="utf-8") as f:
        svg = f.read()
    svg = re.sub(r"<!--.*?-->", "", svg, flags=re.S)
    return " ".join(svg.split())


def colored(svg, color, size=16):
    svg = svg.replace("currentColor", color)
    return re.sub(r'width="\d+" height="\d+"', f'width="{size}" height="{size}"', svg, count=1)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--lucide", default=os.environ.get("LUCIDE_ICONS", "/tmp/lucide/package/icons"))
    args = parser.parse_args()
    icons_dir = os.path.join(ADDON, "icons")
    os.makedirs(icons_dir, exist_ok=True)

    with open(os.path.join(ROOT, "branding", "strand-mark.svg"), encoding="utf-8") as f:
        mark = f.read()
    for name in ("strand", "strand-event"):
        with open(os.path.join(icons_dir, name + ".svg"), "w", encoding="utf-8", newline="\n") as f:
            f.write(mark)
    for file, (glyph, color) in TYPES.items():
        with open(os.path.join(icons_dir, file + ".svg"), "w", encoding="utf-8", newline="\n") as f:
            f.write(colored(lucide_svg(args.lucide, glyph), color) + "\n")

    with open(CATALOG, encoding="utf-8") as f:
        names = {n["icon"] for n in json.load(f)["nodes"] if n.get("icon")}
    names.update(EXTRA)
    table = {name: lucide_svg(args.lucide, name) for name in sorted(names)}
    with open(os.path.join(ADDON, "Editor", "node-icons.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"source": "Lucide (https://lucide.dev), ISC license", "icons": table}, f, indent=0, ensure_ascii=False)
        f.write("\n")
    print(f"wrote {len(TYPES) + 2} type icons and {len(table)} node icons")


if __name__ == "__main__":
    main()
