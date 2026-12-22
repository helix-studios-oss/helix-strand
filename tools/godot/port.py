"""Ports Strand Event documents from Unity to Godot with engines/godot/catalog/unity-to-godot.json:
renames the Unity-only node ids (and their renamed params). Core, Tween, Audio, Input and Save nodes
keep their ids.

    python3 tools/godot/port.py event.json > event.godot.json
"""
import json
import os
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
MAP_FILE = os.path.join(ROOT, "engines", "godot", "catalog", "unity-to-godot.json")


def load_map():
    with open(MAP_FILE, encoding="utf-8") as f:
        return json.load(f)["nodes"]


def port_document(doc, mapping=None, notes=None):
    """Returns a ported copy of a document. Appends what needs a human check to notes."""
    mapping = mapping if mapping is not None else load_map()
    notes = notes if notes is not None else []

    def port_params(params, rule):
        renamed = (rule or {}).get("params", {})
        unsupported = (rule or {}).get("unsupported", [])
        for key in unsupported:
            if key in params:
                notes.append(f"Review {key} on {rule['id']}: this option is unavailable in Godot.")
        return {renamed.get(k, k): port_value(v) for k, v in params.items() if k not in unsupported}

    def port_value(v):
        if isinstance(v, list):
            return [port_value(x) for x in v]
        if isinstance(v, dict):
            if "type" in v:
                return port_node(v)
            if "signal" in v:
                rule = mapping.get(v["signal"])
                out = dict(v)
                if rule:
                    out["signal"] = rule["id"]
                    if "check" in rule:
                        notes.append(rule["check"])
                if "params" in v:
                    out["params"] = port_params(v["params"], rule)
                return out
        return v

    def port_node(node):
        rule = mapping.get(node["type"])
        out = dict(node)
        if rule:
            out["type"] = rule["id"]
            if "check" in rule:
                notes.append(rule["check"])
        if "params" in node:
            out["params"] = port_params(node["params"], rule)
        return out

    out = dict(doc)
    out["triggers"] = [port_node(t) for t in doc.get("triggers", [])]
    out["instructions"] = [port_node(i) for i in doc.get("instructions", [])]
    return out


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    with open(sys.argv[1], encoding="utf-8") as f:
        source = json.load(f)
    found = []
    print(json.dumps(port_document(source, notes=found), indent=2, ensure_ascii=False))
    for note in sorted(set(found)):
        print("check:", note, file=sys.stderr)
