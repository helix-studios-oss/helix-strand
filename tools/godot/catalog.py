"""Updates or checks the Godot catalog snapshot (engines/godot/catalog/godot.catalog.json), which the
MCP server ships, from a catalog that Godot exported:

    godot --headless --path engines/godot res://tests/run_tests.tscn -- --export-catalog /tmp/godot.catalog.json
    python3 tools/godot/catalog.py /tmp/godot.catalog.json           # writes the snapshot
    python3 tools/godot/catalog.py /tmp/godot.catalog.json --check   # fails when the snapshot is out of date
"""
import json
import os
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SNAPSHOT = os.path.join(ROOT, "engines", "godot", "catalog", "godot.catalog.json")


def main(args):
    if not args or args[0].startswith("-"):
        sys.exit(__doc__)
    with open(args[0], encoding="utf-8") as f:
        exported = json.load(f)
    text = json.dumps(exported, indent=2, ensure_ascii=False) + "\n"
    if "--check" in args:
        with open(SNAPSHOT, encoding="utf-8") as f:
            current = f.read()
        if json.loads(current) != exported:
            sys.exit(f"{os.path.relpath(SNAPSHOT, ROOT)} is out of date: run python3 tools/godot/catalog.py {args[0]}")
        print(f"catalog snapshot up to date ({len(exported['nodes'])} nodes)")
        return
    with open(SNAPSHOT, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    print(f"wrote {os.path.relpath(SNAPSHOT, ROOT)} ({len(exported['nodes'])} nodes)")


if __name__ == "__main__":
    main(sys.argv[1:])
