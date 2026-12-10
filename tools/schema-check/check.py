"""Validates the JSON Schemas and every conformance case against them.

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
    return 1 if invalid else 0


if __name__ == "__main__":
    sys.exit(main())
