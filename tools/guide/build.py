import glob, json, os, re, sys, subprocess
sys.path.insert(0, os.path.dirname(__file__))
from common import write, resolve
from core_topics import TOPICS
from core_recipes import RECIPES
from core_glossary import GLOSSARY
from core_lessons import LESSONS
from core_nodes import CORE_NODES
from unity_nodes import UNITY_NODES
from module_nodes import TWEEN_NODES, AUDIO_NODES, INPUT_NODES, SAVE_NODES
from rpg_nodes import INVENTORY_NODES, QUEST_NODES, DIALOGUE_NODES, INVENTORY_TOPICS, QUEST_TOPICS, DIALOGUE_TOPICS
from behavior_nodes import BEHAVIOR_NODES, BEHAVIOR_TOPICS
from character_nodes import CHARACTER_NODES, CHARACTER_TOPICS
from traversal_nodes import TRAVERSAL_NODES, TRAVERSAL_TOPICS
from stats_nodes import STATS_NODES, STATS_TOPICS
from shooter_nodes import SHOOTER_NODES, SHOOTER_TOPICS
from melee_nodes import MELEE_NODES, MELEE_TOPICS
from camera_nodes import CAMERA_NODES, CAMERA_TOPICS
from locomotion_nodes import LOCOMOTION_NODES, LOCOMOTION_TOPICS
from interaction_nodes import INTERACTION_NODES, INTERACTION_TOPICS
from ragdoll_nodes import RAGDOLL_NODES, RAGDOLL_TOPICS
from freeflow_nodes import FREEFLOW_NODES, FREEFLOW_TOPICS
from mounts_nodes import MOUNTS_NODES, MOUNTS_TOPICS

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
PKG = os.path.join(ROOT, "engines", "unity", "com.helixstudios.strand")
# Official modules live in their own packages: modules/<id>/unity.
MODULE_FILES = {
  "inventory": {"nodes": INVENTORY_NODES, "topics": INVENTORY_TOPICS},
  "quest": {"nodes": QUEST_NODES, "topics": QUEST_TOPICS},
  "dialogue": {"nodes": DIALOGUE_NODES, "topics": DIALOGUE_TOPICS},
  "behavior": {"nodes": BEHAVIOR_NODES, "topics": BEHAVIOR_TOPICS},
  "character": {"nodes": CHARACTER_NODES, "topics": CHARACTER_TOPICS},
  "traversal": {"nodes": TRAVERSAL_NODES, "topics": TRAVERSAL_TOPICS},
  "stats": {"nodes": STATS_NODES, "topics": STATS_TOPICS},
  "shooter": {"nodes": SHOOTER_NODES, "topics": SHOOTER_TOPICS},
  "melee": {"nodes": MELEE_NODES, "topics": MELEE_TOPICS},
  "camera": {"nodes": CAMERA_NODES, "topics": CAMERA_TOPICS},
  "locomotion": {"nodes": LOCOMOTION_NODES, "topics": LOCOMOTION_TOPICS},
  "interaction": {"nodes": INTERACTION_NODES, "topics": INTERACTION_TOPICS},
  "ragdoll": {"nodes": RAGDOLL_NODES, "topics": RAGDOLL_TOPICS},
  "freeflow": {"nodes": FREEFLOW_NODES, "topics": FREEFLOW_TOPICS},
  "mounts": {"nodes": MOUNTS_NODES, "topics": MOUNTS_TOPICS},
}
MOVE = {"save-games": "Save", "physics": "Unity"}
files = {
  "Core": {"nodes": CORE_NODES, "topics": [], "glossary": GLOSSARY, "lessons": LESSONS},
  "Unity": {"nodes": UNITY_NODES, "topics": []},
  "Tween": {"nodes": TWEEN_NODES}, "Audio": {"nodes": AUDIO_NODES}, "Input": {"nodes": INPUT_NODES}, "Save": {"nodes": SAVE_NODES, "topics": []},
}
for t in TOPICS + RECIPES:
    files[MOVE.get(t["id"], "Core")]["topics"].append(t)

files.update({"module:" + k: v for k, v in MODULE_FILES.items()})

# Every node gets at least one example: the ones written with the entry, or one from node_examples.py.
from node_examples import EXAMPLES
for f in files.values():
    for node_id, entry in f.get("nodes", {}).items():
        if not entry.get("examples") and node_id in EXAMPLES:
            entry["examples"] = [EXAMPLES[node_id]]

# ---- validation
ids = set()
for path in ["Runtime/Unity/UnityNodes.cs", "Modules/Tween/Runtime/TweenNodes.cs", "Modules/Audio/Runtime/AudioNodes.cs",
             "Modules/Input/Runtime/InputNodes.cs", "Modules/Save/Runtime/SaveNodes.cs", "Runtime/Core/Nodes/CoreNodes.cs", "Runtime/Core/Nodes/CoreIds.cs"]:
    p = os.path.join(PKG, path)
    if os.path.exists(p):
        ids |= set(re.findall(r'"([a-z]+(?:\.[a-z0-9-]+)+@[0-9]+)"', open(p).read()))
# core ids built with AddJump and CoreIds constants
core = subprocess.run(["grep", "-rhoE", r'"[a-z]+(\.[a-z0-9-]+)+@[0-9]+"|AddJump\(catalog, "[a-z-]+"', os.path.join(PKG, "Runtime/Core")], capture_output=True, text=True).stdout
for m in re.findall(r'AddJump\(catalog, "([a-z-]+)"', core): ids.add(f"core.control.{m}@1")
ids |= set(re.findall(r'"([a-z]+(?:\.[a-z0-9-]+)+@[0-9]+)"', core))
for module in MODULE_FILES:
    for p in glob.glob(os.path.join(ROOT, "modules", module, "core", "*.cs")):
        ids |= set(re.findall(r'"([a-z]+(?:\.[a-z0-9-]+)+@[0-9]+)"', open(p).read()))
ids = {i for i in ids if not i.startswith(("strand.",))}
nodes_all = {}
for f in files.values(): nodes_all.update(f.get("nodes", {}))
missing = sorted(ids - set(nodes_all)); extra = sorted(set(nodes_all) - ids)
topics = {t["id"] for t in TOPICS + RECIPES} | {t["id"] for f in MODULE_FILES.values() for t in f["topics"]}; terms = {g["id"] for g in GLOSSARY}; lessons = {l["id"] for l in LESSONS}
modules = {"core", "unity", "tween", "audio", "input", "save"} | set(MODULE_FILES); demos = {"basics", "quiz", "shooter", "mushroom-gate", "night-watch", "cloud-climb", "arena-trial", "camera-tour"}
problems = []
def check_page(p, where):
    if ":" not in p:
        if "@" in p: p = "node:" + p
        elif p in ("glossary", "demos", "home"): return
    kind, _, id_ = p.partition(":")
    ok = {"node": id_ in ids, "topic": id_ in topics, "term": id_ in terms, "lesson": id_ in lessons, "module": id_ in modules,
          "demo": id_ in demos, "nodes": id_ in ("trigger", "instruction", "condition", "signal"), "page": id_ in ("glossary", "demos", "home")}.get(kind, False)
    if not ok: problems.append(f"{where}: bad link {p}")
def walk(v, where):
    if isinstance(v, str):
        for m in re.finditer(r"\[\[([a-z]+):([^\]|]+)(?:\|[^\]]+)?\]\]", v): check_page(m.group(1) + ":" + m.group(2), where)
    elif isinstance(v, tuple):
        for x in v: walk(x, where)
    elif isinstance(v, list):
        for x in v: walk(x, where)
    elif isinstance(v, dict):
        for k, x in v.items():
            if k == "related": [check_page(r, where) for r in x]
            elif k == "more": check_page(x, where)
            elif k in ("type", "signal") and isinstance(x, str) and x not in ids: problems.append(f"{where}: unknown node {x}")
            else: walk(x, where)
for name, f in files.items(): walk(f, name)
print("node ids:", len(ids), "guide entries:", len(nodes_all))
print("missing:", missing); print("extra:", extra)
print("\n".join(problems) or "links ok")
if missing or extra or problems: sys.exit(1)
for name, f in files.items():
    data = {k: v for k, v in f.items() if v}
    if name.startswith("module:"): write(os.path.join(ROOT, "modules", name[7:], "unity"), data)
    else: write(os.path.join(PKG, "Modules", name), data)
print("written")
