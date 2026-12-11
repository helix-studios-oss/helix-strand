"""Builds the Godot Basics demo (engines/godot/demo/basics.tscn and its sounds) from the same Event
documents as the Unity demo: it reads them from the Unity package and ports them with port.py, so the
two demos cannot drift apart. CI runs it and checks that nothing changed.

    python3 tools/godot/demo_basics.py
"""
import json
import math
import os
import re
import struct
import sys
import wave

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from port import ROOT, port_document  # noqa: E402

UNITY_DOCS = os.path.join(ROOT, "engines", "unity", "com.helixstudios.strand", "Editor", "Demos", "StrandDemoDocuments.cs")
DEMO = os.path.join(ROOT, "engines", "godot", "demo")
RATE = 22050


def unity_documents():
    with open(UNITY_DOCS, encoding="utf-8") as f:
        text = f.read()
    docs = {}
    for name, body in re.findall(r'public static readonly string (\w+) = J\(@"(.*?)"\);', text, re.S):
        docs[name] = json.loads(body.replace("'", '"'))
    return docs


# ---------------------------------------------------------------- sounds (synthesized, CC0)

def write_wav(name, samples):
    os.makedirs(os.path.join(DEMO, "sounds"), exist_ok=True)
    path = os.path.join(DEMO, "sounds", name + ".wav")
    frames = b"".join(struct.pack("<h", int(max(-1.0, min(1.0, s)) * 30000)) for s in samples)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(frames)


def tone(freqs, seconds, decay, shape="sine", volume=0.5, start=0.0):
    out = []
    for i in range(int(seconds * RATE)):
        t = i / RATE
        f = freqs[min(len(freqs) - 1, int(t / seconds * len(freqs)))]
        phase = (t * f) % 1.0
        if shape == "square":
            v = 1.0 if phase < 0.5 else -1.0
        elif shape == "saw":
            v = 2.0 * phase - 1.0
        else:
            v = math.sin(2 * math.pi * phase)
        env = math.exp(-t * decay) * min(1.0, t * 200)
        out.append(v * env * volume)
    return [0.0] * int(start * RATE) + out


def mix(*tracks):
    n = max(len(t) for t in tracks)
    return [sum(t[i] for t in tracks if i < len(t)) for i in range(n)]


def sounds():
    write_wav("pickup", tone([880, 1175, 1568], 0.3, 9))
    write_wav("door", mix(tone([70, 62, 55], 0.7, 4, "saw", 0.35), tone([140, 124], 0.5, 6, "sine", 0.25)))
    write_wav("locked", mix(tone([150], 0.12, 12, "square", 0.25), tone([140], 0.12, 12, "square", 0.25, start=0.16)))
    write_wav("chime", mix(tone([660], 0.8, 5, "sine", 0.35), tone([990], 0.8, 6, "sine", 0.25, start=0.08)))


# ---------------------------------------------------------------- scene

class Scene:
    def __init__(self):
        self.ext = []
        self.sub = []
        self.nodes = []

    def ext_resource(self, kind, path):
        rid = f"{len(self.ext) + 1}_{os.path.splitext(os.path.basename(path))[0].lower()}"
        self.ext.append(f'[ext_resource type="{kind}" path="{path}" id="{rid}"]')
        return f'ExtResource("{rid}")'

    def sub_resource(self, kind, props):
        rid = f"{kind}_{len(self.sub) + 1}"
        lines = [f'[sub_resource type="{kind}" id="{rid}"]'] + [f"{k} = {v}" for k, v in props.items()]
        self.sub.append("\n".join(lines))
        return f'SubResource("{rid}")'

    def node(self, name, kind, parent=".", props=None):
        head = f'[node name="{name}" type="{kind}"' + ("" if parent is None else f' parent="{parent}"') + "]"
        self.nodes.append("\n".join([head] + [f"{k} = {v}" for k, v in (props or {}).items()]))

    def text(self):
        parts = [f"[gd_scene load_steps={len(self.ext) + len(self.sub) + 1} format=3]"]
        parts += ["\n".join(self.ext)] if self.ext else []
        parts += self.sub + self.nodes
        return "\n\n".join(parts) + "\n"


def color(r, g, b, a=1.0):
    return f"Color({r:g}, {g:g}, {b:g}, {a:g})"


def transform(position=(0, 0, 0), pitch=0.0, yaw=0.0):
    """A Transform3D with a rotation of yaw (around Y) then pitch (around X), in degrees."""
    p, y = math.radians(pitch), math.radians(yaw)
    cp, sp, cy, sy = math.cos(p), math.sin(p), math.cos(y), math.sin(y)
    # Basis = Ry(yaw) * Rx(pitch); columns are the x, y and z axes. Godot writes a basis row by row.
    x_axis = (cy, 0.0, -sy)
    y_axis = (sy * sp, cp, cy * sp)
    z_axis = (sy * cp, -sp, cy * cp)
    rows = [v for i in range(3) for v in (x_axis[i], y_axis[i], z_axis[i])]
    nums = [*rows, *position]
    return "Transform3D(" + ", ".join(f"{round(n, 6):g}" for n in nums) + ")"


def string(text):
    return '"' + text.replace("\\", "\\\\").replace('"', '\\"') + '"'


def event_props(event, doc, refs=()):
    props = {"script": event, "Document": string(json.dumps(doc, indent=2, ensure_ascii=False) + "\n")}
    if refs:
        props["References"] = "[" + ", ".join(refs) + "]"
    return props


def build():
    docs = {name: port_document(doc) for name, doc in unity_documents().items()}
    s = Scene()
    event = s.ext_resource("Script", "res://addons/strand/Runtime/StrandEvent.cs")
    variables = s.ext_resource("Script", "res://addons/strand/Runtime/StrandVariables.cs")
    save_state = s.ext_resource("Script", "res://addons/strand/Modules/Save/StrandSaveState.cs")
    snd = {n: s.ext_resource("AudioStream", f"res://demo/sounds/{n}.wav") for n in ("pickup", "door", "locked", "chime")}

    sky = s.sub_resource("Environment", {
        "background_mode": "1", "background_color": color(0.62, 0.75, 0.9),
        "ambient_light_source": "2", "ambient_light_color": color(1, 1, 1), "ambient_light_energy": "0.3",
    })

    def material(r, g, b):
        return s.sub_resource("StandardMaterial3D", {"albedo_color": color(r, g, b), "roughness": "0.8"})

    def box(x, y, z):
        return s.sub_resource("BoxMesh", {"size": f"Vector3({x:g}, {y:g}, {z:g})"})

    s.node("Basics", "Node3D", parent=None)
    s.node("Environment", "WorldEnvironment", props={"environment": sky})
    s.node("Sun", "DirectionalLight3D", props={"transform": transform((0, 6, 0), pitch=-55, yaw=-30), "light_energy": "0.6", "shadow_enabled": "true"})
    # Godot cameras look along -Z: the camera stands at +Z and the door is at -Z (mirrored from Unity).
    s.node("Camera", "Camera3D", props={"transform": transform((0, 3.4, 6.5), pitch=-20), "current": "true"})
    s.node("Ground", "MeshInstance3D", props={
        "mesh": s.sub_resource("PlaneMesh", {"size": "Vector2(20, 20)"}), "material_override": material(0.55, 0.57, 0.6)})
    wall = material(0.78, 0.76, 0.72)
    wall_mesh = box(4, 2.5, 0.3)
    s.node("Wall Left", "MeshInstance3D", props={"transform": transform((-3.1, 1.25, -3)), "mesh": wall_mesh, "material_override": wall})
    s.node("Wall Right", "MeshInstance3D", props={"transform": transform((3.1, 1.25, -3)), "mesh": wall_mesh, "material_override": wall})

    s.node("Game", "Node")
    s.node("Globals", "Node", "Game", {"script": variables, "Scope": "1", "Variables": "{\n\"hasKey\": false\n}"})
    s.node("Welcome", "Node", "Game", event_props(event, docs["Welcome"]))
    s.node("Save", "Node", "Game", event_props(event, docs["Save"], [snd["chime"]]))
    s.node("Load", "Node", "Game", event_props(event, docs["Load"], [snd["chime"]]))

    s.node("Key", "MeshInstance3D", props={"transform": transform((-3, 0.8, 0)), "mesh": box(0.25, 0.25, 0.9),
                                            "material_override": material(1, 0.8, 0.15)})
    s.node("Spin", "Node", "Key", event_props(event, docs["Spin"]))
    s.node("Float", "Node", "Key", event_props(event, docs["Float"]))
    s.node("Pick Up", "Node", "Key", event_props(event, docs["PickUp"], [snd["pickup"]]))
    s.node("Save State", "Node", "Key", {"script": save_state, "Id": '"demo-key"', "ActiveState": "true"})

    s.node("Lamp", "MeshInstance3D", props={"transform": transform((0, 2.95, -2.75)),
                                             "mesh": s.sub_resource("SphereMesh", {"radius": "0.2", "height": "0.4"}),
                                             "material_override": material(0.9, 0.2, 0.2)})
    s.node("Lamp Color", "Node", "Lamp", event_props(event, docs["LampColor"]))

    s.node("Door", "MeshInstance3D", props={"transform": transform((0, 1.25, -3)), "mesh": box(2.2, 2.5, 0.25),
                                             "material_override": material(0.55, 0.33, 0.2)})
    s.node("Open", "Node", "Door", event_props(event, docs["OpenDoor"], [snd["door"], snd["locked"], 'NodePath("../../Lamp")']))

    os.makedirs(DEMO, exist_ok=True)
    with open(os.path.join(DEMO, "basics.tscn"), "w", encoding="utf-8", newline="\n") as f:
        f.write(s.text())


if __name__ == "__main__":
    sounds()
    build()
    print("wrote engines/godot/demo/basics.tscn and its sounds")
