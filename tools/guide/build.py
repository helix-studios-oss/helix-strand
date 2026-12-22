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

# Unity-specific nodes augment the portable module catalogs.
from pathlib import Path
import copy
original = copy.deepcopy(files)
catalogs = [Path(ROOT) / "engines/unity/catalog/unity.catalog.json", *Path(ROOT).glob("modules/*/*.catalog.json")]
ids = {node["id"] for path in catalogs for node in json.loads(path.read_text(encoding="utf-8"))["nodes"]}
updates = json.loads(Path(__file__).with_name("updates.json").read_text(encoding="utf-8"))
for module in ("perception", "destruction", "vfx"):
    MODULE_FILES[module] = json.loads((Path(ROOT) / "modules" / module / "unity/strand-guide.json").read_text(encoding="utf-8"))
for name, languages in updates.items():
    for key, value in languages["en"].items():
        if key == "nodes":
            files[name][key].update(value)
        else:
            files[name][key] = value
nodes_all = {}
for f in [*files.values(), *MODULE_FILES.values()]: nodes_all.update(f.get("nodes", {}))
missing = sorted(ids - set(nodes_all)); extra = sorted(set(nodes_all) - ids)
topics = {t["id"] for t in TOPICS + RECIPES} | {t["id"] for f in MODULE_FILES.values() for t in f["topics"]}; terms = {g["id"] for g in GLOSSARY}; lessons = {l["id"] for l in LESSONS}
modules = {"core", "unity", "tween", "audio", "input", "save"} | set(MODULE_FILES); demos = {"basics", "quiz", "shooter", "mushroom-gate", "night-watch", "cloud-climb", "arena-trial", "camera-tour"}
topics.update(t["id"] for f in files.values() for t in f.get("topics", []))
demos.update({"core", "behavior", "perception", "camera", "range", "character", "dialogue", "plaza",
              "inventory", "melee", "quests", "shooter-module", "stats", "destruction", "vfx"})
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
for name, f in original.items():
    folder = os.path.join(ROOT, "modules", name[7:], "unity") if name.startswith("module:") else os.path.join(PKG, "Modules", name)
    for lang in ("en", "es"):
        data = {"format": "strand.guide/0", "language": lang}
        data.update(resolve({k: v for k, v in f.items() if v}, lang))
        for key, value in updates.get(name, {}).get(lang, {}).items():
            if key == "nodes":
                data[key].update(value)
            else:
                data[key] = value
        filename = "strand-guide.json" if lang == "en" else "strand-guide.es.json"
        Path(folder, filename).write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
print("written")
