"""Copies the module docs from docs/ into the Unity package's Documentation~ folder, so the
Editor's Help menu can open them. Links that leave docs/ become plain repository paths.

    python3 tools/unity/sync-docs.py
"""
import os
import re

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "engines", "unity", "com.helixstudios.strand", "Documentation~")
FILES = ["registry.md", "registry.es.md", "module-authoring.md"]

for name in FILES:
    with open(os.path.join(ROOT, "docs", name), encoding="utf-8") as f:
        text = f.read()
    # [label](../path) -> label (`path` in the Strand repository)
    def plain(m):
        label, path = m.group(1), m.group(2)
        return f"{label} (in the Strand repository)" if path.strip("/") in label else f"{label} (`{path}` in the Strand repository)"
    text = re.sub(r"\[([^\]]+)\]\(\.\./([^)]+)\)", plain, text)
    with open(os.path.join(OUT, name), "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
print(f"copied {len(FILES)} docs into {os.path.relpath(OUT, ROOT)}")
