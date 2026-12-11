#!/usr/bin/env python3
"""Writes engines/unreal/catalog/unreal.catalog.json: the node catalog of Strand for Unreal.

The Unreal plugin cannot export its catalog from this repository's CI (Unreal is not available
there), so this file is the source: the plugin loads it (through tools/cpp/sync.py, which embeds it
in the plugin) and only adds behaviour; Catalog::addFromJson fails if a node has no behaviour or a
behaviour has no node.

  core.*     the C# core's nodes (from the Strand Stage snapshot)
  unreal.*   actors, levels, Blueprint, UI text, reflection (defined below)
  audio.*, input.*, save.*, tween.*   the modules, with the same ids and parameters as in Unity and
             Godot (from the Godot snapshot), described in Unreal terms

Usage: python3 tools/unreal/make_catalog.py [--check]
"""
import copy
import json
import pathlib
import sys

ROOT = pathlib.Path(__file__).resolve().parents[2]
STAGE = ROOT / "engines/stage/catalog/stage.catalog.json"
GODOT = ROOT / "engines/godot/catalog/godot.catalog.json"
OUT = ROOT / "engines/unreal/catalog/unreal.catalog.json"


def p(name, type_, default=None, required=False, values=None, description=None, label=None, hint=None):
    d = {"name": name, "type": type_, "required": required}
    if not required:
        d["default"] = default
    if values is not None:
        d["values"] = values
    if description:
        d["description"] = description
    if label:
        d["label"] = label
    if hint:
        d["hint"] = hint
    return d


def node(id_, kind, title, params, description=None, icon=None, summary=None, returns=None):
    n = {"id": id_, "kind": kind, "title": title}
    if description:
        n["description"] = description
    if icon:
        n["icon"] = icon
    if summary:
        n["summary"] = summary
    if kind == "signal":
        n["returns"] = returns or "any"
    n["params"] = params
    return n


def target():
    return p("target", "object", None)


TAG = p("tag", "string", "", description="Only actors with this tag (Actor > Tags). Empty accepts any actor.", hint="tag")

UNREAL = [
    # Triggers
    node("unreal.physics.on-begin-overlap@1", "trigger", "On begin overlap", [TAG],
         "Fires when another actor starts overlapping this actor (its components need Generate Overlap Events). The other actor becomes the run's Target.",
         "log-in", "On begin overlap[ with tag {tag}]"),
    node("unreal.physics.on-end-overlap@1", "trigger", "On end overlap", [TAG],
         "Fires when another actor stops overlapping this actor. The other actor becomes the run's Target.",
         "log-out", "On end overlap[ with tag {tag}]"),
    node("unreal.physics.on-hit@1", "trigger", "On hit", [TAG],
         "Fires when this actor hits or is hit by another actor (blocking collision; simulated bodies need Simulation Generates Hit Events). The other actor becomes the run's Target.",
         "boxes", "On hit[ with tag {tag}]"),
    node("unreal.blueprint.on-call@1", "trigger", "On Blueprint call",
         [p("name", "string", "", description="The name a Blueprint passes to Fire Strand Trigger on this actor's Strand Event.", hint="command-name")],
         "Fires when a Blueprint calls Fire Strand Trigger with this name on this actor's Strand Event. The actor it passes becomes the run's Target.",
         "workflow", "On Blueprint call {name}"),
    # Instructions
    node("unreal.actor.set-active@1", "instruction", "Set active", [target(), p("active", "bool", False)],
         "Shows or hides an actor and turns its collision and ticking on or off, so it stops moving, colliding and running Events while it is off.",
         "power", "Set {target} active: {active}"),
    node("unreal.actor.set-visible@1", "instruction", "Set visible", [target(), p("visible", "bool", False)],
         "Shows or hides an actor in the game. It keeps colliding and working while hidden.",
         "eye", "Set {target} visible: {visible}"),
    node("unreal.actor.destroy@1", "instruction", "Destroy", [target(), p("delay", "number", 0)],
         "Removes an actor from the level, after an optional delay in seconds.",
         "trash-2", "Destroy {target}[ after {delay} s]"),
    node("unreal.actor.spawn@1", "instruction", "Spawn",
         [p("class", "asset", None, hint="actor-class", description="An actor Blueprint or class, such as /Game/Blueprints/BP_Bullet.BP_Bullet_C."),
          p("at", "object", None), p("offset", "vector3", [0, 0, 0])],
         "Adds a new actor of a class to the level, at an object's location and rotation plus an offset in centimeters.",
         "copy-plus", "Spawn {class} at {at}[ + {offset}]"),
    node("unreal.actor.set-color@1", "instruction", "Set color",
         [target(), p("color", "color", "#FFFFFF"),
          p("parameter", "string", "Color", description="The vector parameter of the actor's materials that holds the color.", hint="material-parameter")],
         "Changes a color parameter of every material of an actor's meshes (each mesh gets its own dynamic material) or the color of a light.",
         "palette", "Set color of {target} to {color}[ ({parameter})]"),
    node("unreal.ui.show-message@1", "instruction", "Show message", [p("text", "any", ""), p("seconds", "number", 3)],
         "Shows a message at the bottom of the screen.",
         "message-square", "Show message {text}[ for {seconds} s]"),
    node("unreal.ui.set-text@1", "instruction", "Set text", [target(), p("text", "any", "")],
         "Changes the text of an actor's Text Render component. Use it for scores, timers and labels.",
         "text-cursor-input", "Set text of {target} to {text}"),
    node("unreal.event.send-command@1", "instruction", "Send command",
         [target(), p("command", "string", None, required=True, hint="command-name"),
          p("children", "bool", False, description="Also send it to the Events of actors attached to the target.")],
         "Runs the On command Triggers with this name on every Strand Event of the target. This Event's actor becomes their Target.",
         "send", "Send {command} to {target}[ and children: {children}]"),
    node("unreal.level.open@1", "instruction", "Open level",
         [p("level", "string", None, required=True, hint="level", description="The level's name or path, such as Level_2 or /Game/Maps/Level_2.")],
         "Switches to another level.",
         "clapperboard", "Open level {level}"),
    node("unreal.level.reload@1", "instruction", "Reload level", [],
         "Loads the current level again, for a Play again button. Global variables keep their values: reset them in an On start Event.",
         "refresh-cw", "Reload this level"),
    node("unreal.actor.keep-moving@1", "instruction", "Keep moving",
         [target(), p("velocity", "vector3", [0, 0, 100]), p("space", "enum", "world", values=["world", "self"])],
         "Moves an actor every frame at a velocity in centimeters per second, until the run ends. Bullets, falling enemies, conveyor belts. The velocity is read every frame, so it can come from a Signal.",
         "move-right", "Keep moving {target} at {velocity} per second[ ({space} space)]"),
    node("unreal.object.set-property@1", "instruction", "Set property",
         [target(), p("property", "string", "", hint="property", description="A property of the actor or of one of its components (Component.Property), as named in C++ or Blueprint."),
          p("value", "any", None)],
         "Sets a property of an actor or of one of its components, the way the Details panel does. Numbers, text, booleans and vectors are converted to the property's type.",
         "sliders-horizontal", "Set {property} of {target} to {value}"),
    node("unreal.object.call@1", "instruction", "Call function",
         [target(), p("function", "string", "", hint="function"), p("args", "values", [])],
         "Calls a function or custom event of an actor (C++ or Blueprint) with arguments, to reach game code from an Event.",
         "square-function", "Call {function} on {target}[ with {args}]"),
    # Conditions
    node("unreal.actor.is-active@1", "condition", "Is active", [target()],
         "True when the actor exists, is visible and has collision on.",
         "eye", "{target} is active"),
    node("unreal.actor.has-tag@1", "condition", "Has tag", [target(), p("tag", "string", "Player", hint="tag")],
         "True when the actor has a tag (Actor > Tags), such as Player or Enemy.",
         "tag", "{target} has tag {tag}"),
    node("unreal.random.chance@1", "condition", "Chance", [p("percent", "number", 50)],
         "True this percent of the times it is checked: drops, critical hits, random events.",
         "dices", "{percent}% chance"),
    # Signals
    node("unreal.actor.location@1", "signal", "Location", [target()],
         "The location of an actor in the world, in centimeters (z up).",
         "map-pin", "Location of {target}", "vector3"),
    node("unreal.actor.name@1", "signal", "Name", [target()],
         "The name of an actor (its label in the editor).",
         "type", "Name of {target}", "string"),
    node("unreal.object.property@1", "signal", "Property",
         [target(), p("property", "string", "", hint="property")],
         "Reads a property of an actor or of one of its components (Component.Property). Numbers, booleans and text come as they are; other types as their text.",
         "file-search", "{property} of {target}", "any"),
    node("unreal.random.number@1", "signal", "Random number",
         [p("min", "number", 0), p("max", "number", 1), p("whole", "bool", False, description="Only whole numbers, both ends included (1 to 6 rolls a die).")],
         "A new random number each time it is read.",
         "dices", "Random {min} to {max}[ whole: {whole}]", "number"),
    node("unreal.math.vector@1", "signal", "Vector",
         [p("x", "number", 0), p("y", "number", 0), p("z", "number", 0)],
         "Builds a location or direction from three numbers, so each one can come from a Signal (a random x, a variable…).",
         "move-3d", "({x}, {y}, {z})", "vector3"),
]

# Module nodes keep their ids and parameters; these descriptions say what they do in Unreal.
MODULE_TEXT = {
    "audio.sound.play@1": ("Plays a sound once on a channel: sound effects, ambient, voice or UI.", {
        "space": "3D plays at the location of the 'at' actor, so it gets quieter with distance (with the sound's attenuation)."}),
    "input.axis.vector@1": ("A direction from WASD, arrow keys, a stick or four actions, each axis from -1 to 1 (x right, y up).", {}),
    "input.move.with-input@1": ("Moves an actor with a direction input every frame, until the run ends: the player's ship, a top-down character, a cursor. Actors with collision stop at walls.", {
        "speed": "Centimeters per second at full tilt.",
        "plane": "Side view moves along the world's Y (right) and Z (up), as in side-scrollers. Ground moves along the floor: up goes forward (+X) and right goes +Y, for top-down and 3D games.",
        "onScreen": "Keep the actor inside the camera's view.",
        "margin": "Distance from the screen edges, in centimeters, when Stay on screen is on."}),
    "input.pointer.position@1": ("The mouse position in the game viewport, in pixels from the top left.", {}),
    "save.game.save@1": ("Writes global variables and the local variables and transforms of actors whose Strand Event has a Save ID to a slot.", {}),
    "save.game.load@1": ("Restores a slot into the level. Finishes with ok = false when the slot is empty, so an Else can handle it.", {}),
    "tween.transform.move-to@1": ("Moves an actor to a location in centimeters.", {}),
    "tween.transform.move-by@1": ("Moves an actor by an offset from where it is. It adds to other movement, so a zigzag and a fall can run together.", {}),
    "tween.transform.rotate-to@1": ("Rotates an actor to angles in degrees (x roll, y pitch, z yaw).", {}),
    "tween.transform.rotate-by@1": ("Rotates an actor by angles in degrees (x roll, y pitch, z yaw); several full turns work.", {}),
    "tween.transform.scale-to@1": ("Changes an actor's scale.", {}),
    "tween.renderer.color-to@1": ("Changes the Color parameter of an actor's materials (each mesh gets its own dynamic material) or the color of its lights.", {}),
    "tween.renderer.fade@1": ("Changes the Opacity parameter of an actor's materials (each mesh gets its own dynamic material).", {}),
    "tween.control.stop@1": ("Stops every tween of an actor where it is.", {}),
    "tween.control.is-tweening@1": ("True while a tween is animating the actor.", {}),
}


# Unreal units and axes: centimeters, Z up. Same parameters, other defaults and option labels.
MODULE_PARAMS = {
    ("input.move.with-input@1", "speed"): {"default": 600},
    ("input.move.with-input@1", "margin"): {"default": 50},
    ("input.move.with-input@1", "plane"): {"optionLabels": {"xy": "Side view (Y right, Z up)", "xz": "Ground (X forward, Y right)"}},
    ("tween.transform.move-by@1", "offset"): {"default": [0, 0, 100]},
}


def build():
    stage = json.loads(STAGE.read_text(encoding="utf-8"))
    godot = json.loads(GODOT.read_text(encoding="utf-8"))
    core = [n for n in stage["nodes"] if n["id"].startswith("core.")]
    modules = []
    for n in godot["nodes"]:
        if n["id"].split(".")[0] in ("audio", "input", "save", "tween"):
            n = copy.deepcopy(n)
            if n["id"] in MODULE_TEXT:
                text, params = MODULE_TEXT[n["id"]]
                n["description"] = text
                for prm in n["params"]:
                    if prm["name"] in params:
                        prm["description"] = params[prm["name"]]
            for prm in n["params"]:
                prm.update(MODULE_PARAMS.get((n["id"], prm["name"]), {}))
            modules.append(n)
    return {
        "format": "strand.catalog/0",
        "engine": "unreal",
        "package": "strand-unreal",
        "version": "0.1.0-preview.1",
        "nodes": core + UNREAL + modules,
    }


def main():
    text = json.dumps(build(), ensure_ascii=False, indent=2) + "\n"
    if "--check" in sys.argv:
        if not OUT.exists() or OUT.read_text(encoding="utf-8") != text:
            print("out of date:", OUT.relative_to(ROOT), "(run python3 tools/unreal/make_catalog.py)")
            sys.exit(1)
        return
    if not OUT.exists() or OUT.read_text(encoding="utf-8") != text:
        OUT.write_text(text, encoding="utf-8")
        print("wrote", OUT.relative_to(ROOT))


if __name__ == "__main__":
    main()
