import json, re, glob, os
PKG = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "engines", "unity", "com.helixstudios.strand")
src = ""
for p in ["Runtime/Unity/UnityNodes.cs", "Modules/Tween/Runtime/TweenNodes.cs", "Modules/Audio/Runtime/AudioNodes.cs", "Modules/Input/Runtime/InputNodes.cs", "Modules/Save/Runtime/SaveNodes.cs", "Runtime/Core/Nodes/CoreNodes.cs"]:
    src += open(os.path.join(PKG, p)).read() + "\n"
# constants
consts = dict(re.findall(r'const string (\w+) = "([^"]+)"', src))
consts.update(dict(re.findall(r'public const string (\w+) = "([^"]+)"', open(os.path.join(PKG, "Runtime/Core/Nodes/CoreIds.cs")).read())) if os.path.exists(os.path.join(PKG, "Runtime/Core/Nodes/CoreIds.cs")) else {})
params = {}
for m in re.finditer(r'(?:NodeDescriptor\.\w+|Add)\((?:catalog, )?((?:"[^"]+")|(?:\w+\.)?\w+)\s*,(.*?)\)\s*\n\s*(?:\.With|\);|catalog|Add\(|$)', src, re.S):
    pass
# simpler: split statements by 'catalog.Add(' and 'Add(catalog,'
stmts = re.split(r'catalog\.Add\(|\bAdd\(catalog,|AddJump\(catalog,', src)
for s in stmts[1:]:
    s = s[:1500]
    idm = re.search(r'(?:NodeDescriptor\.\w+\()?\s*("([^"]+)"|\$"core\.control\.\{name\}@1"|(?:CoreIds\.)?(\w+))', s)
    raw = s.lstrip()
    mm = re.match(r'(?:NodeDescriptor\.\w+\()?\s*(?:"([^"]+)"|(?:CoreIds\.|UnityNodes\.)?(\w+))', raw)
    if not mm: continue
    nid = mm.group(1) or consts.get(mm.group(2), mm.group(2))
    if nid and "@" not in nid and re.match(r'^[a-z-]+$', nid):  # AddJump name
        nid = f"core.control.{nid}@1"
    body = s.split(".WithDescription")[0]
    names = re.findall(r'\b(?:Object|Asset|Number|Integer|String|Bool|Enum|Vector3|Vector2|Color|Any|Instructions|Conditions|Values|Binding|Slot)\(\s*"?([a-zA-Z]*)"?', body)
    if "Binding(" in body: names.append("binding")
    if "Slot()" in body: names.append("slot")
    if "AddJump" in s[:0]: pass
    names = [n for n in names if n]
    if s.startswith(" \"tween") or "tween.transform" in s[:40] or "tween.renderer" in s[:40]:
        names += ["target", "duration", "ease", "mode", "clock"]
    params.setdefault(nid, set()).update(names)
for j in ["core.control.exit@1","core.control.restart@1","core.control.break@1","core.control.continue@1","core.control.stop@1"]:
    params.setdefault(j, set()).add("conditions")
problems = []
def walk(v, where):
    if isinstance(v, dict):
        t = v.get("type") or v.get("signal")
        if t and isinstance(v.get("params"), dict):
            known = params.get(t)
            if known is None: problems.append(f"{where}: no params known for {t}")
            else:
                for k in v["params"]:
                    if k not in known: problems.append(f"{where}: {t} has no param '{k}' (known {sorted(known)})")
        for k, x in v.items(): walk(x, where)
    elif isinstance(v, list):
        for x in v: walk(x, where)
for f in glob.glob(PKG + "/Modules/*/strand-guide*.json") + glob.glob(PKG + "/Editor/Demos/Data/*.json"):
    walk(json.load(open(f)), os.path.basename(os.path.dirname(f)) + "/" + os.path.basename(f))
print("\n".join(sorted(set(problems))) or "params ok")
