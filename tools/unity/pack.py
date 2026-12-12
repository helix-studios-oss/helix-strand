"""Builds a Unity Package Manager tarball (npm layout: package/...) of the Unity package, or of
another package folder such as a module.

    python3 tools/unity/pack.py [outputDir] [packageFolder]
    python3 tools/unity/pack.py dist modules/inventory/unity
"""
import json
import os
import sys
import tarfile

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
PKG = os.path.abspath(sys.argv[2]) if len(sys.argv) > 2 else os.path.join(ROOT, "engines", "unity", "com.helixstudios.strand")
out_dir = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "dist")
os.makedirs(out_dir, exist_ok=True)
with open(os.path.join(PKG, "package.json"), encoding="utf-8") as f:
    manifest = json.load(f)
out = os.path.join(out_dir, f"{manifest['name']}-{manifest['version']}.tgz")

# Borrowed third-party assets and the internal devtools package never ship.
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
_check = __import__("check-borrowed")
_bad = _check.problems(PKG)
if _bad:
    for b in _bad:
        print("error:", b, file=sys.stderr)
    sys.exit(1)


def keep(info):
    name = os.path.basename(info.name)
    if name.startswith(".") or name in ("bin", "obj"):
        return None
    info.uid = info.gid = 0
    info.uname = info.gname = ""
    info.mtime = 1765324800  # fixed timestamp for reproducible archives
    return info


with tarfile.open(out, "w:gz") as tar:
    tar.add(PKG, arcname="package", filter=keep)
print(out)
