"""Helpers to write the Strand Guide content once, in English and Spanish, and build the JSON files."""
import json, os

def resolve(v, lang):
    if isinstance(v, tuple) and len(v) == 2 and all(isinstance(x, str) for x in v):
        return v[0] if lang == "en" else v[1]
    if isinstance(v, dict):
        return {k: resolve(x, lang) for k, x in v.items()}
    if isinstance(v, list):
        return [resolve(x, lang) for x in v]
    return v

# ---- event building
def n(type_, **params):
    node = {"type": type_}
    if params:
        node["params"] = params
    return node

def sig(type_, **params):
    s = {"signal": type_}
    if params:
        s["params"] = params
    return s

def var(name, scope=None):
    return sig("core.variables.get@1", name=name, **({"scope": scope} if scope else {}))

def param(name):
    return sig("core.args.param@1", name=name)

def add(a, b): return sig("core.math.add@1", a=a, b=b)
def sub(a, b): return sig("core.math.subtract@1", a=a, b=b)
def mul(a, b): return sig("core.math.multiply@1", a=a, b=b)
def join(*parts): return sig("core.text.concat@1", parts=list(parts))

def setv(name, value, scope=None):
    p = {"name": name, "value": value}
    if scope: p = {"scope": scope, **p}
    return n("core.variables.set@1", **p)

def istrue(value): return n("core.logic.is-true@1", value=value)
def cmp(a, op, b): return n("core.compare.number@1", a=a, op=op, b=b)
def cmpt(a, op, b): return n("core.compare.text@1", a=a, op=op, b=b)
def iff(conds, then): return n("core.control.if@1", conditions=conds, then=then)
def elif_(conds, then): return n("core.control.else-if@1", conditions=conds, then=then)
def else_(then): return n("core.control.else@1", then=then)
def while_(conds, body):
    return n("core.control.while@1", conditions=conds, body=body) if conds else n("core.control.while@1", body=body)
def repeat(count, body): return n("core.control.repeat@1", count=count, body=body)
def wait(seconds, clock=None): return n("core.control.wait-seconds@1", seconds=seconds, **({"clock": clock} if clock else {}))
def frames(k=1): return n("core.control.wait-frames@1", frames=k)
def log(text): return n("core.debug.log@1", text=text)
def msg(text, seconds=None): return n("unity.ui.show-message@1", text=text, **({"seconds": seconds} if seconds else {}))
def obj(path): return {"object": path}
TARGET = {"object": "target"}

def on_start(): return n("core.lifecycle.on-start@1")
def on_press(binding): return n("input.button.on-press@1", binding=binding)
def on_change(name, scope=None): return n("core.variables.on-change@1", **({"scope": scope} if scope else {}), name=name)
def on_command(c): return n("core.event.on-command@1", command=c)
def on_enter(tag=None): return n("unity.physics.on-trigger-enter@1", **({"tag": tag} if tag else {}))

def ev(name, triggers, instructions, reentry=None, limit=None):
    d = {"name": name}
    if reentry:
        r = {"policy": reentry}
        if limit: r["limit"] = limit
        d["reentry"] = r
    d["triggers"] = triggers
    d["instructions"] = instructions
    return d

def ex(title, context, event=None):
    e = {"title": title, "context": context}
    if event is not None:
        e["event"] = event
    return e

def write(folder, data_en_es):
    """data: dict with nodes/topics/glossary/lessons holding (en, es) tuples."""
    for lang in ("en", "es"):
        data = resolve(data_en_es, lang)
        out = {"format": "strand.guide/0", "language": lang}
        out.update(data)
        name = "strand-guide.json" if lang == "en" else "strand-guide.es.json"
        with open(os.path.join(folder, name), "w", encoding="utf-8") as f:
            json.dump(out, f, ensure_ascii=False, indent=2)
            f.write("\n")
