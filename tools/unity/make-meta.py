"""Writes Unity .meta files for every file and folder of the Unity package that lacks one.
GUIDs are derived from the path, so they are stable across machines and re-syncs.

    python3 tools/unity/make-meta.py
"""
import hashlib
import os

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
PKG_NAME = "com.helixstudios.strand"
PKG = os.path.join(ROOT, "engines", "unity", PKG_NAME)

TAIL = "  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n"
IMPORTERS = {
    ".cs": "MonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n",
    ".asmdef": "AssemblyDefinitionImporter:\n" + TAIL,
    ".md": "TextScriptImporter:\n" + TAIL,
    ".txt": "TextScriptImporter:\n" + TAIL,
    ".json": "TextScriptImporter:\n" + TAIL,
}
FOLDER = "folderAsset: yes\nDefaultImporter:\n" + TAIL
DEFAULT = "DefaultImporter:\n" + TAIL


def guid(rel):
    return hashlib.md5((PKG_NAME + "/" + rel.replace(os.sep, "/")).encode("utf-8")).hexdigest()


def hidden(name):
    return name.startswith(".") or name.endswith("~")


def write_meta(path, body):
    meta = path + ".meta"
    if os.path.exists(meta):
        return 0
    rel = os.path.relpath(path, PKG)
    with open(meta, "w", encoding="utf-8", newline="\n") as f:
        f.write(f"fileFormatVersion: 2\nguid: {guid(rel)}\n{body}")
    return 1


created = 0
for dirpath, dirnames, filenames in os.walk(PKG):
    dirnames[:] = sorted(d for d in dirnames if not hidden(d))
    for d in dirnames:
        created += write_meta(os.path.join(dirpath, d), FOLDER)
    for name in sorted(filenames):
        if hidden(name) or name.endswith(".meta"):
            continue
        path = os.path.join(dirpath, name)
        ext = os.path.splitext(name)[1]
        body = "PackageManifestImporter:\n" + TAIL if name == "package.json" and dirpath == PKG else IMPORTERS.get(ext, DEFAULT)
        created += write_meta(path, body)

# Remove metas whose asset no longer exists.
removed = 0
for dirpath, dirnames, filenames in os.walk(PKG):
    dirnames[:] = [d for d in dirnames if not hidden(d)]
    for name in filenames:
        if name.endswith(".meta") and not os.path.exists(os.path.join(dirpath, name[:-5])):
            os.remove(os.path.join(dirpath, name))
            removed += 1
print(f"created {created} meta files, removed {removed}")
