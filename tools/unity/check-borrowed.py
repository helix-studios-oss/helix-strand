"""Fails when borrowed third-party assets (or the internal devtools package) would ship.

Animations and models borrowed for testing (Synty, Mixamo and other store content) live only in a private local
package of a test project, labelled `strand-borrowed`. None of it may enter this repository or a package. The animations and
models that may (Strand's own, or under a licence that allows it) are in approved-assets.json with their SHA-256; the
origin of each free clip is in origins.json, next to them.

    python3 tools/unity/check-borrowed.py            # the whole repository (CI)
    python3 tools/unity/check-borrowed.py <folder>   # one package folder (pack.py runs it)
"""
import hashlib
import json
import os
import subprocess
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
BINARY = (".anim", ".fbx", ".controller", ".overridecontroller", ".mask", ".blend")


def files(folder):
    if folder is None:
        out = subprocess.run(["git", "ls-files"], cwd=ROOT, capture_output=True, text=True, check=True).stdout
        return [os.path.join(ROOT, f) for f in out.splitlines()]
    found = []
    for root, dirs, names in os.walk(folder):
        dirs[:] = [d for d in dirs if not d.startswith(".") and d not in ("bin", "obj")]
        found += [os.path.join(root, n) for n in names]
    return found


def problems(folder=None):
    bad = []
    with open(os.path.join(os.path.dirname(__file__), "approved-assets.json"), encoding="utf-8") as f:
        approved = json.load(f)
    for path in files(folder):
        rel = os.path.relpath(path, ROOT)
        name = os.path.basename(path).lower()
        if name == "package.json":
            try:
                with open(path, encoding="utf-8") as f:
                    pkg = json.load(f).get("name", "")
            except (OSError, ValueError):
                pkg = ""
            if pkg.endswith(".borrowed") or (folder is not None and pkg.endswith(".devtools")):
                bad.append(f"{rel}: package {pkg} is private and never ships")
        # Only the files listed in approved-assets.json may ship, never another one at the same path.
        if name.endswith(BINARY):
            with open(path, "rb") as asset:
                if approved.get(rel.replace(os.sep, "/")) == hashlib.sha256(asset.read()).hexdigest():
                    continue
            bad.append(f"{rel}: animation or model files do not belong in Strand (borrowed assets stay in the test project)")
        if name.endswith(".meta"):
            try:
                with open(path, encoding="utf-8", errors="ignore") as f:
                    if "strand-borrowed" in f.read():
                        bad.append(f"{rel}: labelled strand-borrowed")
            except OSError:
                pass
    return bad


if __name__ == "__main__":
    folder = os.path.abspath(sys.argv[1]) if len(sys.argv) > 1 else None
    bad = problems(folder)
    for b in bad:
        print("error:", b)
    if bad:
        sys.exit(1)
    print("no borrowed assets")
