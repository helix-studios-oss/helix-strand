#!/usr/bin/env python3
"""Copies the Lucide icons the editor uses (https://lucide.dev, ISC license) into assets/icons/.

The icons are the ones the node catalogs and the module registry name, plus the editor's own (UI below).
Run it after a catalog adds an icon; the build embeds every .svg in assets/icons.

    python tools/editor/scripts/icons.py
"""
import glob
import io
import json
import os
import sys
import tarfile
import urllib.request

VERSION = "1.89.0"
UI = """
zap play list-ordered circle-help plus trash-2 chevron-up chevron-down chevron-right chevron-left copy braces
triangle-alert x undo-2 redo-2 folder-open save file-plus file-json search square circle image type eye eye-off
power power-off ellipsis-vertical brick-wall gem sigma rotate-ccw box layers settings download arrow-up arrow-down indent-increase indent-decrease
message-square ban check circle-dot variable sparkles book-open clapperboard scan move-3d keyboard monitor-play
zoom-in zoom-out maximize grip-vertical pencil info terminal clipboard-paste globe hash toggle-left palette
crosshair file-text puzzle list-tree panel-right scan-search dot grid-3x3 corner-down-right monitor-play
""".split()

here = os.path.dirname(os.path.abspath(__file__))
editor = os.path.dirname(here)
root = os.path.dirname(os.path.dirname(editor))
out = os.path.join(editor, "assets", "icons")

names = set(UI)
for f in glob.glob(os.path.join(root, "engines", "*", "catalog", "*.catalog.json")) + glob.glob(os.path.join(root, "modules", "*", "*.catalog.json")):
    with open(f, encoding="utf-8") as fh:
        for n in json.load(fh)["nodes"]:
            if n.get("icon"):
                names.add(n["icon"])
with open(os.path.join(root, "engines", "unity", "com.helixstudios.strand", "Editor", "Registry", "registry.json"), encoding="utf-8") as fh:
    for m in json.load(fh)["modules"]:
        if m.get("icon"):
            names.add(m["icon"])

url = f"https://registry.npmjs.org/lucide-static/-/lucide-static-{VERSION}.tgz"
with urllib.request.urlopen(url) as r:
    data = r.read()
tar = tarfile.open(fileobj=io.BytesIO(data), mode="r:gz")
files = {m.name: m for m in tar.getmembers() if m.isfile()}

os.makedirs(out, exist_ok=True)
for old in glob.glob(os.path.join(out, "*.svg")):
    os.remove(old)
missing = []
for name in sorted(names):
    m = files.get(f"package/icons/{name}.svg")
    if m is None:
        missing.append(name)
        continue
    svg = tar.extractfile(m).read().decode("utf-8")
    # Drop the license comment (kept once in LICENSE) and draw in white, so the editor can tint it.
    if "<!--" in svg:
        svg = svg[: svg.index("<!--")] + svg[svg.index("-->") + 3 :]
    svg = svg.replace('stroke="currentColor"', 'stroke="#FFFFFF"').strip() + "\n"
    with open(os.path.join(out, name + ".svg"), "w", encoding="utf-8", newline="\n") as fh:
        fh.write(svg)
lic = files.get("package/LICENSE")
if lic is not None:
    with open(os.path.join(out, "LICENSE"), "wb") as fh:
        fh.write(tar.extractfile(lic).read())
print(f"{len(names) - len(missing)} icons from lucide-static {VERSION}" + (f"; missing: {', '.join(missing)}" if missing else ""))
sys.exit(1 if missing else 0)
