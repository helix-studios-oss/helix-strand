"""Validates the JSON Schemas, every conformance case, module manifest, registry index, guide file,
demo data file, scene file and catalog snapshot.

Usage: python3 tools/schema-check/check.py   (requires: pip install jsonschema)
"""
import glob
import json
import os
import sys

from jsonschema import Draft202012Validator
from referencing import Registry, Resource

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))


def load(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def main():
    event_schema = load(os.path.join(ROOT, "spec/schema/event-v0.schema.json"))
    case_schema = load(os.path.join(ROOT, "spec/schema/conformance-case-v0.schema.json"))
    for schema in (event_schema, case_schema):
        Draft202012Validator.check_schema(schema)
    registry = Registry().with_resources(
        [(s["$id"], Resource.from_contents(s)) for s in (event_schema, case_schema)]
    )
    validator = Draft202012Validator(case_schema, registry=registry)

    files = sorted(glob.glob(os.path.join(ROOT, "conformance/cases/**/*.json"), recursive=True))
    invalid = 0
    for path in files:
        errors = list(validator.iter_errors(load(path)))
        if errors:
            invalid += 1
            print("INVALID", os.path.relpath(path, ROOT))
            for e in errors[:5]:
                print("   ", "/".join(map(str, e.absolute_path)) or "(root)", e.message[:200])
    print(f"{len(files) - invalid} valid, {invalid} invalid")

    # Module manifests (strand-module.json) and registry indexes (registry.json).
    module_schema = load(os.path.join(ROOT, "spec/schema/module-v0.schema.json"))
    registry_schema = load(os.path.join(ROOT, "spec/schema/registry-v0.schema.json"))
    for schema in (module_schema, registry_schema):
        Draft202012Validator.check_schema(schema)
    schemas = Registry().with_resources(
        [(s["$id"], Resource.from_contents(s)) for s in (module_schema, registry_schema)]
        + [("module-v0.schema.json", Resource.from_contents(module_schema))]
    )
    others = [(p, module_schema) for p in glob.glob(os.path.join(ROOT, "**/strand-module.json"), recursive=True)]
    others += [(p, registry_schema) for p in glob.glob(os.path.join(ROOT, "**/Registry/registry.json"), recursive=True)]
    bad = 0
    for path, schema in sorted(others):
        data = load(path)
        errors = list(Draft202012Validator(schema, registry=schemas).iter_errors(data))
        if schema is module_schema and not errors and data.get("nodes", data["id"] + ".*") != data["id"] + ".*":
            errors = [type("E", (), {"absolute_path": ["nodes"], "message": "must be '" + data["id"] + ".*'"})()]
        if errors:
            bad += 1
            print("INVALID", os.path.relpath(path, ROOT))
            for e in errors[:5]:
                print("   ", "/".join(map(str, e.absolute_path)) or "(root)", e.message[:200])
    print(f"{len(others) - bad} manifests and indexes valid, {bad} invalid")

    # Guide files (strand-guide.json and translations). Example Events are checked against the
    # event schema once given the format and id the editor adds.
    guide_schema = load(os.path.join(ROOT, "spec/schema/guide-v0.schema.json"))
    Draft202012Validator.check_schema(guide_schema)
    events = Draft202012Validator(event_schema, registry=registry)
    guides = sorted(glob.glob(os.path.join(ROOT, "**/strand-guide*.json"), recursive=True))
    bad_guides = 0
    for path in guides:
        data = load(path)
        errors = [("/".join(map(str, e.absolute_path)) or "(root)", e.message) for e in Draft202012Validator(guide_schema).iter_errors(data)]
        for where, example in guide_examples(data):
            if "event" in example:
                document = {"format": "strand.event/0", "id": "guide-example", **example["event"]}
                errors += [(where + "/event/" + "/".join(map(str, e.absolute_path)), e.message) for e in events.iter_errors(document)]
        if errors:
            bad_guides += 1
            print("INVALID", os.path.relpath(path, ROOT))
            for where, message in errors[:5]:
                print("   ", where, message[:200])
    print(f"{len(guides) - bad_guides} guide files valid, {bad_guides} invalid")

    # Demo data (strand.demo/0): every Event document of the Unity demo scenes.
    demos = sorted(glob.glob(os.path.join(ROOT, "engines/unity/*/Editor/Demos/Data/*.json")) + glob.glob(os.path.join(ROOT, "modules/*/unity/Editor/Demo/Data/*.json")) + glob.glob(os.path.join(ROOT, "tools/mcp/Strand.Mcp.Tests/Scenarios/*.json")))
    bad_demos = 0
    for path in demos:
        data = load(path)
        errors = [] if data.get("format") == "strand.demo/0" else [("format", "expected strand.demo/0")]
        for i, item in enumerate(data.get("events", [])):
            errors += [(f"events/{i}/document/" + "/".join(map(str, e.absolute_path)), e.message) for e in events.iter_errors(item.get("document"))]
        if errors:
            bad_demos += 1
            print("INVALID", os.path.relpath(path, ROOT))
            for where, message in errors[:5]:
                print("   ", where, message[:200])
    print(f"{len(demos) - bad_demos} demo data files valid, {bad_demos} invalid")

    # Scene files (strand.scene/0) of Strand Stage, with their inline Event documents.
    scene_schema = load(os.path.join(ROOT, "spec/schema/scene-v0.schema.json"))
    Draft202012Validator.check_schema(scene_schema)
    scene_registry = registry.with_resource("strand/spec/schema/event-v0.schema.json", Resource.from_contents(event_schema))
    scenes = sorted(glob.glob(os.path.join(ROOT, "**/*.scene.json"), recursive=True))
    bad_scenes = 0
    for path in scenes:
        errors = list(Draft202012Validator(scene_schema, registry=scene_registry).iter_errors(load(path)))
        if errors:
            bad_scenes += 1
            print("INVALID", os.path.relpath(path, ROOT))
            for e in errors[:5]:
                print("   ", "/".join(map(str, e.absolute_path)) or "(root)", e.message[:200])
    print(f"{len(scenes) - bad_scenes} scene files valid, {bad_scenes} invalid")

    # Catalog snapshots (strand.catalog/0), such as the Unity catalog the MCP server ships with.
    catalog_schema = load(os.path.join(ROOT, "spec/schema/catalog-v0.schema.json"))
    Draft202012Validator.check_schema(catalog_schema)
    catalogs = sorted(glob.glob(os.path.join(ROOT, "**/*.catalog.json"), recursive=True))
    bad_catalogs = 0
    for path in catalogs:
        errors = list(Draft202012Validator(catalog_schema).iter_errors(load(path)))
        if errors:
            bad_catalogs += 1
            print("INVALID", os.path.relpath(path, ROOT))
            for e in errors[:5]:
                print("   ", "/".join(map(str, e.absolute_path)) or "(root)", e.message[:200])
    print(f"{len(catalogs) - bad_catalogs} catalogs valid, {bad_catalogs} invalid")
    return 1 if invalid or bad or bad_guides or bad_demos or bad_scenes or bad_catalogs else 0


def guide_examples(data):
    for node_id, node in data.get("nodes", {}).items():
        for i, example in enumerate(node.get("examples", [])):
            yield f"nodes/{node_id}/examples/{i}", example
    for t, topic in enumerate(data.get("topics", [])):
        for i, example in enumerate(topic.get("examples", [])):
            yield f"topics/{t}/examples/{i}", example


if __name__ == "__main__":
    sys.exit(main())
