"""Renders the Editor icons of the Unity package from Lucide SVGs (https://lucide.dev, ISC license).

Node and UI icons are white glyphs (tinted in the Editor); component icons are colored badges.
Icon names are collected from the sources (WithIcon, presentation tables, module manifests) plus the
UI list below, so adding a node with a new icon only needs a re-run:

    python3 tools/unity/make-icons.py --lucide <path to lucide-static/icons>

A module renders only the icons Strand does not ship, plus a badge for its main component
(strand-<module id>.png, in the module's icon and color) and for the others listed in MODULE_BADGES,
into <module>/Editor/StrandIcons:

    python3 tools/unity/make-icons.py --lucide <path> --package <module package folder>

Needs: pip install cairosvg pillow
"""
import argparse
import glob
import io
import json
import os
import re
import sys

import cairosvg
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
PKG = os.path.join(ROOT, "engines", "unity", "com.helixstudios.strand")
OUT = os.path.join(PKG, "Editor", "Icons")
SIZE = 64

# Icons the Editor UI uses directly (StrandIcons.Get in Editor code).
UI = [
    "chevron-right", "chevron-down", "ellipsis-vertical", "minus", "plus", "x", "search", "zap", "list-ordered",
    "list-checks", "square-function", "circle-check", "triangle-alert", "play", "pause", "package", "blocks", "store",
    "download", "refresh-cw", "external-link", "book-open", "copy", "clipboard-paste", "trash-2", "arrow-up", "arrow-down",
    "eye-off", "variable", "globe", "map-pin", "crosshair", "user-round", "settings-2", "info", "sparkles", "circle-dot",
    "folder-open", "package-check", "package-plus", "library-big", "box", "bug", "activity", "git-branch", "spline",
    "hash", "type", "toggle-right", "move-3d", "file-code", "keyboard", "mouse-pointer-click", "gamepad-2", "volume-2",
    "save", "check", "pencil", "circle-help", "layers", "badge-check", "code-xml", "history",
    # Strand Guide
    "graduation-cap", "book-marked", "lightbulb", "arrow-left", "arrow-right", "circle-check-big", "octagon-x",
    "corner-down-right", "sliders-horizontal", "rotate-ccw", "languages",
]

# Other components of a module (besides its main one): module id → {file name: glyph}, in the module's color.
MODULE_BADGES = {
    "camera": {"strand-shot-camera": "camera", "strand-camera-zone": "scan"},
    "character": {"strand-action-set": "zap"},
    "locomotion": {"strand-overlay": "layers"},
    "interaction": {"strand-interactive": "mouse-pointer-click"},
    "traversal": {"strand-parkour": "person-standing"},
    "freeflow": {"strand-freeflow-enemy": "user-round-x", "strand-freeflow-director": "users"},
    "mounts": {"strand-rider": "user-round"},
}

# Component icons: file name → (glyph, badge color).
BADGES = {
    "strand-local-variables": ("variable", "#3B82F6"),
    "strand-global-variables": ("globe", "#6366F1"),
    "strand-save-state": ("save", "#16A34A"),
}

PATTERNS = [
    re.compile(r'WithIcon\("([a-z0-9-]+)"\)'),
    re.compile(r'^\s*\{ [^,{}]+, "([a-z0-9-]+)", "', re.M),                      # core presentation table
    re.compile(r'\bP\([^,()]+, "([a-z0-9-]+)", "'),                               # Unity presentation helper
    re.compile(r'Add\(catalog, "[^"]+", "[^"]+", "([a-z0-9-]+)"'),                 # Tween helper
    re.compile(r'StrandIcons\.(?:Get|Image|Badge)\("([a-z0-9-]+)"'),                # Editor code
    re.compile(r'(?:IconButton|GroupHeader|KindIcon)\("([a-z0-9-]+)"'),
    re.compile(r'Get\(show \? "([a-z0-9-]+)" : "([a-z0-9-]+)"\)'),
    re.compile(r'\bIcon = "([a-z0-9-]+)"'),                                       # demos
]


def collect():
    names = set(UI)
    sources = glob.glob(os.path.join(ROOT, "core", "dotnet", "src", "**", "*.cs"), recursive=True)
    sources += glob.glob(os.path.join(PKG, "**", "*.cs"), recursive=True)
    for path in sources:
        if "/obj/" in path or "/bin/" in path:
            continue
        text = open(path, encoding="utf-8").read()
        for pattern in PATTERNS:
            for match in pattern.findall(text):
                names.update(match if isinstance(match, tuple) else (match,))
    for path in glob.glob(os.path.join(PKG, "**", "strand-module.json"), recursive=True) + \
            glob.glob(os.path.join(PKG, "Editor", "Registry", "*.json")):
        data = json.load(open(path, encoding="utf-8"))
        for m in data.get("modules", [data]):
            if m.get("icon"):
                names.add(m["icon"])
    for path in glob.glob(os.path.join(PKG, "**", "strand-guide*.json"), recursive=True):
        text = open(path, encoding="utf-8").read()
        names.update(re.findall(r'"icon"\s*:\s*"([a-z0-9-]+)"', text))
    for glyph, _ in BADGES.values():
        names.add(glyph)
    names -= {"strand-mark", "strand-event"}  # rendered from branding/strand-mark.svg
    return sorted(names)


def svg_text(lucide, name, color, stroke=2.0):
    path = os.path.join(lucide, name + ".svg")
    if not os.path.exists(path):
        return None
    svg = open(path, encoding="utf-8").read()
    svg = svg.replace('stroke="currentColor"', f'stroke="{color}"').replace('stroke-width="2"', f'stroke-width="{stroke}"')
    return svg


def render(svg, size):
    png = cairosvg.svg2png(bytestring=svg.encode("utf-8"), output_width=size, output_height=size)
    return Image.open(io.BytesIO(png)).convert("RGBA")


def white(img):
    """Forces every pixel's color to white and keeps alpha, so filtering never darkens the edges."""
    alpha = img.getchannel("A")
    out = Image.new("RGBA", img.size, (255, 255, 255, 0))
    out.putalpha(alpha)
    return out


def badge(lucide, glyph, color):
    s = SIZE
    bg = f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 32 32"><rect width="32" height="32" rx="7.5" fill="{color}"/></svg>'
    base = render(bg, s)
    icon = render(svg_text(lucide, glyph, "#FFFFFF", 2.4), int(s * 0.62))
    off = (s - icon.width) // 2
    base.alpha_composite(icon, (off, off))
    # Bleed the badge color into transparent pixels for clean filtering.
    r, g, b = int(color[1:3], 16), int(color[3:5], 16), int(color[5:7], 16)
    px = base.load()
    for y in range(s):
        for x in range(s):
            if px[x, y][3] == 0:
                px[x, y] = (r, g, b, 0)
    return base


def module_icons(lucide, package):
    """Renders the icons a module uses that the Strand package does not ship, into <package>/Editor/StrandIcons."""
    names = set()
    for path in glob.glob(os.path.join(package, "**", "*.cs"), recursive=True):
        text = open(path, encoding="utf-8").read()
        for pattern in PATTERNS:
            for match in pattern.findall(text):
                names.update(match if isinstance(match, tuple) else (match,))
    badges = {}
    for path in glob.glob(os.path.join(package, "**", "strand-module.json"), recursive=True):
        data = json.load(open(path, encoding="utf-8"))
        icon = data.get("icon")
        if icon:
            names.add(icon)
        # The module's main component gets a badge in the module's icon and color (used with [Icon]).
        if icon and data.get("color") and data.get("id"):
            badges["strand-" + data["id"]] = (icon, data["color"])
            for file, glyph in MODULE_BADGES.get(data["id"], {}).items():
                badges[file] = (glyph, data["color"])
    shipped = {os.path.splitext(os.path.basename(p))[0] for p in glob.glob(os.path.join(OUT, "*.png"))}
    names = sorted(names - shipped)
    out = os.path.join(package, "Editor", "StrandIcons")
    missing = []
    if names:
        os.makedirs(out, exist_ok=True)
    for name in names:
        svg = svg_text(lucide, name, "#FFFFFF")
        if svg is None:
            missing.append(name)
            continue
        white(render(svg, SIZE)).save(os.path.join(out, name + ".png"), optimize=True)
    for file, (glyph, color) in badges.items():
        os.makedirs(out, exist_ok=True)
        badge(lucide, glyph, color).save(os.path.join(out, file + ".png"), optimize=True)
    print(f"{len(names) - len(missing)} icons and {len(badges)} badge(s) in {out} (the rest ship with Strand)")
    if missing:
        print("missing in Lucide: " + ", ".join(missing), file=sys.stderr)
        sys.exit(1)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--lucide", default=os.environ.get("LUCIDE_ICONS", "/tmp/lucide/package/icons"))
    parser.add_argument("--package", help="A module's package folder: render only the icons it adds")
    args = parser.parse_args()
    if args.package:
        module_icons(args.lucide, os.path.abspath(args.package))
        return
    os.makedirs(OUT, exist_ok=True)
    names = collect()
    missing = []
    for name in names:
        svg = svg_text(args.lucide, name, "#FFFFFF")
        if svg is None:
            missing.append(name)
            continue
        white(render(svg, SIZE)).save(os.path.join(OUT, name + ".png"), optimize=True)
    for file, (glyph, color) in BADGES.items():
        badge(args.lucide, glyph, color).save(os.path.join(OUT, file + ".png"), optimize=True)
    mark = open(os.path.join(ROOT, "branding", "strand-mark.svg"), encoding="utf-8").read()
    mark = re.sub(r"<metadata>.*?</metadata>", "", mark, flags=re.S)
    render(mark, SIZE).save(os.path.join(OUT, "strand-event.png"), optimize=True)
    render(mark, 128).save(os.path.join(OUT, "strand-mark.png"), optimize=True)
    # Remove icons no longer used.
    keep = {n + ".png" for n in names} | {f + ".png" for f in BADGES} | {"strand-event.png", "strand-mark.png"}
    for path in glob.glob(os.path.join(OUT, "*.png")):
        if os.path.basename(path) not in keep:
            os.remove(path)
            meta = path + ".meta"
            if os.path.exists(meta):
                os.remove(meta)
    print(f"{len(names) - len(missing)} icons + {len(BADGES) + 2} badges in {os.path.relpath(OUT, ROOT)}")
    if missing:
        print("missing in Lucide: " + ", ".join(missing), file=sys.stderr)
        sys.exit(1)


if __name__ == "__main__":
    main()
