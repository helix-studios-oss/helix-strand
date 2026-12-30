"""Checks the Guide (every strand-guide.json and strand-guide.es.json): each node of the catalogs has its page, both
languages have the same pages, and every link, node, lesson and demo they name exists.

Usage: python3 tools/guide/check.py
"""
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
UNITY = ROOT / "engines/unity"


def load(path):
    return json.loads(path.read_text(encoding="utf-8"))


def pages(guide, section):
    return {page["id"] for page in guide.get(section, [])}


def main():
    guides = {p: load(p) for p in [*UNITY.glob("com.helixstudios.strand/Modules/*/strand-guide*.json"), *(p for p in ROOT.glob("modules/*/unity/strand-guide*.json") if [*p.parents[1].glob("*.catalog.json")])]}
    catalogs = [UNITY / "catalog/unity.catalog.json", *ROOT.glob("modules/*/*.catalog.json")]
    nodes = {node["id"] for path in catalogs for node in load(path)["nodes"]}
    builders = [*UNITY.glob("com.helixstudios.strand/Editor/Demos/Demo*.cs"), *ROOT.glob("modules/*/unity/Editor/Demo/**/Demo*.cs")]
    known = {
        "node": nodes,
        "demo": {id_ for path in builders for id_ in re.findall(r'\bId = "([a-z-]+)"', path.read_text(encoding="utf-8"))},
        "module": {"core", "unity", "tween", "audio", "input", "save"} | {p.parent.name for p in ROOT.glob("modules/*/unity")},
        "nodes": {"trigger", "instruction", "condition", "signal"},
        "page": {"glossary", "demos", "home"},
    }
    for kind, section in (("topic", "topics"), ("term", "glossary"), ("lesson", "lessons")):
        known[kind] = {id_ for guide in guides.values() for id_ in pages(guide, section)}

    problems = []

    def link(page, where):
        if ":" not in page:
            page = ("node:" if "@" in page else "page:") + page
        kind, _, id_ = page.partition(":")
        if id_ not in known.get(kind, ()):
            problems.append(f"{where}: nothing at {page}")

    def walk(value, where):
        if isinstance(value, str):
            for page in re.findall(r"\[\[([^\]|]+)(?:\|[^\]]+)?\]\]", value):
                link(page, where)
        elif isinstance(value, list):
            for item in value:
                walk(item, where)
        elif isinstance(value, dict):
            for key, item in value.items():
                if key == "related":
                    for page in item:
                        link(page, where)
                elif key == "more":
                    link(item, where)
                elif key in ("type", "signal") and isinstance(item, str):
                    link("node:" + item, where)
                elif key in ("check", "action") and isinstance(item, str) and re.match(r"(open-)?demo:|selection:node:", item):
                    link(re.sub(r"^(open-|selection:)", "", item), where)
                else:
                    walk(item, where)

    for path, guide in guides.items():
        where = path.relative_to(ROOT).as_posix()
        walk(guide, where)
        if path.name == "strand-guide.json":
            other = guides.get(path.with_name("strand-guide.es.json"), {})
            for section in ("nodes", "topics", "glossary", "lessons"):
                here, there = (set(g.get(section, {})) if section == "nodes" else pages(g, section) for g in (guide, other))
                problems += [f"{where}: {section} in one language only: {id_}" for id_ in sorted(here ^ there)]

    written = {id_ for guide in guides.values() for id_ in guide.get("nodes", {})}
    problems += [f"no page for the node {id_}" for id_ in sorted(nodes - written)]
    problems += [f"a page for a node that does not exist: {id_}" for id_ in sorted(written - nodes)]
    toured = {step.get("check", "")[5:] for guide in guides.values() for lesson in guide.get("lessons", []) for step in lesson["steps"] if step.get("check", "").startswith("demo:")}
    problems += [f"no tour of the demo {id_}" for id_ in sorted(known["demo"] - toured)]
    print("\n".join(problems) or f"{len(guides)} guides, {len(nodes)} nodes, {len(known['demo'])} demos: ok")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
