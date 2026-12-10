"""Builds a Unity Package Manager tarball (npm layout: package/...) of the Unity package.

    python3 tools/unity/pack.py [outputDir]
"""
import json
import os
import sys
import tarfile

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
PKG = os.path.join(ROOT, "engines", "unity", "com.helixstudios.strand")
out_dir = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "dist")
os.makedirs(out_dir, exist_ok=True)
with open(os.path.join(PKG, "package.json"), encoding="utf-8") as f:
    manifest = json.load(f)
out = os.path.join(out_dir, f"{manifest['name']}-{manifest['version']}.tgz")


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
