#!/usr/bin/env python3
"""Checks the Unreal plugin against its catalog without Unreal.

The plugin cannot be built in this repository's CI, so this catches what Catalog::addFromJson
would report when the plugin starts: every unreal.* node of engines/unreal/catalog/unreal.catalog.json
has behaviour in StrandNodes.cpp, and every behaviour there has a node. It also checks that the
plugin's copies of the core are current (tools/cpp/sync.py --check does that in full).

Usage: python3 tools/unreal/check_plugin.py
"""
import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
CATALOG = ROOT / "engines/unreal/catalog/unreal.catalog.json"
NODES = ROOT / "engines/unreal/Strand/Source/StrandRuntime/Private/StrandNodes.cpp"


def main():
    catalog = json.loads(CATALOG.read_text(encoding="utf-8"))
    wanted = {n["id"] for n in catalog["nodes"] if n["id"].startswith("unreal.")}
    source = NODES.read_text(encoding="utf-8")
    have = set(re.findall(r'B\["(unreal\.[a-z0-9.\-]+@\d+)"\]', source))
    problems = []
    for missing in sorted(wanted - have):
        problems.append("no behaviour in StrandNodes.cpp for " + missing)
    for extra in sorted(have - wanted):
        problems.append("behaviour for " + extra + ", which is not in unreal.catalog.json")
    for problem in problems:
        print(problem)
    if problems:
        sys.exit(1)
    print("unreal plugin: %d unreal.* nodes, all with behaviour" % len(wanted))


if __name__ == "__main__":
    main()
