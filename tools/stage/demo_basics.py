"""Builds the Strand Stage Basics demo (engines/stage/demo/basics.scene.json and its sounds) from the
same Event documents as the Unity demo: it reads them from the Unity package, ports them with
engines/stage/catalog/unity-to-stage.json and turns 3D values into the flat scene (pixels, y down),
so the demos cannot drift apart. CI runs it and checks that nothing changed.

    python3 tools/stage/demo_basics.py
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "godot"))
import demo_basics as godot_demo  # noqa: E402
from port import ROOT, port_document  # noqa: E402

MAP_FILE = os.path.join(ROOT, "engines", "stage", "catalog", "unity-to-stage.json")
DEMO = os.path.join(ROOT, "engines", "stage", "demo")
PIXELS_PER_UNIT = 65


def load_map():
    with open(MAP_FILE, encoding="utf-8") as f:
        return json.load(f)["nodes"]


def flatten(node):
    """Turns 3D tween values into the flat scene: units become pixels with y down, a spin around
    the vertical axis becomes a spin on screen."""
    params = node.get("params", {})
    kind = node.get("type")
    if kind == "tween.transform.move-by@1" and "offset" in params:
        x, y, z = (params["offset"] + [0, 0, 0])[:3]
        params["offset"] = [round(x * PIXELS_PER_UNIT, 3), round(-y * PIXELS_PER_UNIT, 3), 0]
    if kind == "tween.transform.rotate-by@1" and "angles" in params:
        x, y, z = (params["angles"] + [0, 0, 0])[:3]
        params["angles"] = [0, 0, y + z]
    for value in params.values():
        for child in value if isinstance(value, list) else []:
            if isinstance(child, dict) and "type" in child:
                flatten(child)
    return node


def documents():
    mapping = load_map()
    docs = {}
    for name, doc in godot_demo.unity_documents().items():
        ported = port_document(doc, mapping)
        for node in ported["triggers"] + ported["instructions"]:
            flatten(node)
        docs[name] = ported
    return docs


def event(doc, *references):
    out = {"document": doc}
    if references:
        out["references"] = list(references)
    return out


def build():
    docs = documents()
    ground_top = 460

    def rect(name, x, y, w, h, color, **extra):
        return {"name": name, "position": [x, y], "size": [w, h], "color": color, **extra}

    scene = {
        "format": "strand.scene/0",
        "name": "Basics",
        "size": [960, 540],
        "background": "#9EBFE6",
        "variables": {"hasKey": False},
        "objects": [
            rect("Ground", 480, 500, 960, 80, "#8C9199"),
            rect("Wall Left", 270, 290, 300, 340, "#C7C2B8", layer=1),
            rect("Wall Right", 690, 290, 300, 340, "#C7C2B8", layer=1),
            rect("Wall Top", 480, 205, 120, 170, "#C7C2B8", layer=1),
            rect("Doorway", 480, ground_top - 88, 130, 176, "#2B2420"),
            rect("Door", 480, ground_top - 85, 120, 170, "#8C5433", tags=["door"],
                 events=[event(docs["OpenDoor"], "sounds/door.wav", "sounds/locked.wav")],
                 children=[rect("Panel Top", 0, -40, 90, 60, "#7A4A2D"), rect("Panel Bottom", 0, 40, 90, 60, "#7A4A2D"),
                           {"name": "Knob", "position": [42, 4], "size": [12, 12], "shape": "ellipse", "color": "#E8C15A"}]),
            rect("Lamp Fixture", 480, 232, 12, 20, "#4A4F5C", layer=2),
            {"name": "Lamp", "position": [480, 255], "size": [30, 30], "shape": "ellipse", "color": "#E5383B", "layer": 2,
             "events": [event(docs["LampColor"])]},
            rect("Key", 150, 380, 52, 10, "#FFCC26", layer=3, tags=["key"],
                 save={"id": "demo-key", "active": True, "transform": True},
                 events=[event(docs["Spin"]), event(docs["Float"]), event(docs["PickUp"], "sounds/pickup.wav")],
                 children=[{"name": "Ring", "position": [-30, 0], "size": [26, 26], "shape": "ellipse", "color": "#FFCC26"},
                           {"name": "Hole", "position": [-30, 0], "size": [10, 10], "shape": "ellipse", "color": "#C7C2B8"},
                           rect("Tooth 1", 14, 9, 6, 10, "#FFCC26"), rect("Tooth 2", 22, 9, 6, 7, "#FFCC26")]),
            rect("Grass", 480, ground_top + 3, 960, 6, "#6E9E5A"),
            {"name": "Title", "position": [480, 50], "size": [900, 40], "shape": "none", "text": "Strand Stage: Basics",
             "textColor": "#1E2433", "textSize": 30, "layer": 5},
            {"name": "Game", "shape": "none", "children": [
                {"name": "Welcome", "shape": "none", "events": [event(docs["Welcome"])]},
                {"name": "Save", "shape": "none", "events": [event(docs["Save"], "sounds/chime.wav")]},
                {"name": "Load", "shape": "none", "events": [event(docs["Load"], "sounds/chime.wav")]},
            ]},
        ],
    }
    os.makedirs(DEMO, exist_ok=True)
    with open(os.path.join(DEMO, "basics.scene.json"), "w", encoding="utf-8", newline="\n") as f:
        f.write(json.dumps(scene, indent=2, ensure_ascii=False) + "\n")


def sounds():
    godot_demo.DEMO = DEMO
    godot_demo.sounds()


if __name__ == "__main__":
    sounds()
    build()
    print("wrote engines/stage/demo/basics.scene.json and its sounds")
