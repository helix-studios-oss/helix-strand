import json, os
from common import *

class Refs:
    """Collects an Event's references: scene objects by name, assets by '@path' (relative to the demo folder)."""
    def __init__(self): self.items = []
    def _index(self, name):
        if name not in self.items: self.items.append(name)
        return "#" + str(self.items.index(name))
    def o(self, name): return {"object": self._index(name)}
    def a(self, path): return {"asset": self._index("@" + path)}

def entry(obj_name, refs, document, eid):
    doc = {"format": "strand.event/0", "id": eid}
    doc.update(document)
    return {"object": obj_name, "references": refs.items if refs else [], "document": doc}

def write_demo(path, entries):
    with open(path, "w", encoding="utf-8") as f:
        json.dump({"format": "strand.demo/0", "events": entries}, f, ensure_ascii=False, indent=2)
        f.write("\n")

def neg(cond):
    c = dict(cond); c["negate"] = True; return c

def stop_tweens(target=None): return n("tween.control.stop@1", **({"target": target} if target else {}))
def scale(s, d, ease=None, mode=None, target=None, clock=None):
    p = {}
    if target: p["target"] = target
    p["scale"] = s; p["duration"] = d
    if ease: p["ease"] = ease
    if mode: p["mode"] = mode
    if clock: p["clock"] = clock
    return n("tween.transform.scale-to@1", **p)
def color_to(c, d, target=None, mode=None):
    p = {}
    if target: p["target"] = target
    p["color"] = c; p["duration"] = d
    if mode: p["mode"] = mode
    return n("tween.renderer.color-to@1", **p)
def set_color(c, target=None): return n("unity.renderer.set-color@1", **({"target": target} if target else {}), color=c)
def set_text(text, target=None): return n("unity.ui.set-text@1", **({"target": target} if target else {}), text=text)
def set_active(active, target=None): return n("unity.gameobject.set-active@1", **({"target": target} if target else {}), active=active)
def send(command, target=None, children=False):
    p = {}
    if target: p["target"] = target
    p["command"] = command
    if children: p["children"] = True
    return n("unity.event.send-command@1", **p)
def sound(clip, channel=None, volume=None, pitch=None):
    p = {"clip": clip}
    if channel: p["channel"] = channel
    if volume is not None: p["volume"] = volume
    if pitch is not None: p["pitch"] = pitch
    return n("audio.sound.play@1", **p)
def rnd(a, b, whole=False):
    return sig("unity.random.number@1", min=a, max=b, **({"whole": True} if whole else {}))
def exit_if(*conds): return n("core.control.exit@1", conditions=list(conds))
def break_if(*conds): return n("core.control.break@1", conditions=list(conds))
def wait_until(*conds): return n("core.control.wait-until@1", conditions=list(conds))
