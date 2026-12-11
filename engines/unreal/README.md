# Strand for Unreal Engine (preview)

Strand Events in Unreal Engine: a **Strand Event** component holds an Event document (Triggers,
Instructions and Conditions) and runs it on the actor it is on. The runtime is the
[C++ core](../../core/cpp/), which passes the whole [conformance suite](../../conformance/), plus 25
`unreal.*` nodes and the Tween, Input, Audio and Save modules with the same ids and parameters as in
Unity and Godot.

> **Status: 0.1.0-preview.1, not yet compiled in Unreal Engine.** The core is built and tested in CI
> (GCC, Clang, MSVC, with Unreal's macros defined), and the plugin's own code was checked against
> stand-in headers only, because Unreal Engine is not available in CI. Expect fixes once it is built
> in a real project (target: Unreal Engine 5.4 or later). Reports and pull requests are welcome.

## Install

1. Copy the `Strand` folder into your project's `Plugins` folder (`MyGame/Plugins/Strand`).
2. Open the project: Unreal offers to build the plugin's modules. A C++ toolchain is needed
   (Visual Studio 2022 on Windows, Xcode on macOS); Blueprint-only projects get one C++ file added
   by **Tools > New C++ Class** first.
3. **Edit > Plugins**: check that **Strand** (category Scripting) is enabled.

## Use it

1. Select an actor and **Add > Strand Event**.
2. Paste an Event document into **Document** (an AI agent can write it with the
   [MCP server](../../tools/mcp/), engine `unreal`). **Validate Document** checks it against the
   catalog.
3. Objects the document names as `{"object": "#0"}`, `#1`… are the entries of **Actors**; assets
   named as `{"asset": "#0"}` are the entries of **Assets**, or a path such as
   `/Game/Audio/Door.Door`.
4. Play. Triggers such as **On begin overlap** come from the actor's collision (turn on
   *Generate Overlap Events*), **On Blueprint call** from **Fire Strand Trigger** in a Blueprint.

```json
{
  "format": "strand.event/0", "id": "door", "name": "Door",
  "triggers": [{ "type": "unreal.physics.on-begin-overlap@1", "params": { "tag": "Player" } }],
  "instructions": [
    { "type": "tween.transform.move-by@1", "params": { "offset": [0, 0, 300], "duration": 1 } },
    { "type": "unreal.ui.show-message@1", "params": { "text": "The door opens." } }
  ]
}
```

Units are Unreal's: centimeters, Z up, rotations as (roll, pitch, yaw) in degrees. Objects are found
by `"self"` and `"target"`, by `#index`, or by actor name, label or tag.

## What is in it

| Part | What it does |
|---|---|
| `UStrandEventComponent` | The Event: Document, Actors, Assets, save options (SaveId, variables, transform, active); Send Command, Fire Strand Trigger, Stop Runs, Is Running |
| `UStrandSubsystem` | One runtime per game instance, ticked every frame. Blueprint: Send Command, Simulate Input, Set/Get Global Number, Text and Bool, Save Game, Load Game, Get Catalog Json |
| `unreal.*` nodes | Overlap, hit and Blueprint-call Triggers; set active and visible, destroy, spawn (Blueprint classes too), set color (material parameters `Color` and `Opacity`, lights, text render), messages, set text, send command, open and reload level, keep moving, set and read any property, call any function; is active, has tag, chance; location, name, property, random number, vector |
| Modules | `tween.*` (move, rotate, scale, color with easing), `input.*` (keys, mouse and gamepad by the same binding names as Unity: `<Keyboard>/space`, `wasd`…), `audio.*` (sounds, music, channels), `save.*` (slots `Strand_<n>`) |
| `Strand.ExportCatalog [file]` | Console command: writes the catalog (default `Saved/Strand/catalog.json`, also written when the editor starts). `strand-mcp --unreal-project <dir>` reads it |
| Automation tests | **Strand.Conformance** (the 79 cases) and **Strand.Catalog**, in Session Frontend > Automation |

`engines/unreal/catalog/unreal.catalog.json` is the source of the node list
(`python3 tools/unreal/make_catalog.py` writes it); `python3 tools/cpp/sync.py` copies the core and
the catalog into the plugin, and `python3 tools/unreal/check_plugin.py` checks that every
`unreal.*` node has behaviour. CI runs all three.

## Not yet

- A visual editor for the document in the Details panel (cards like Unity and Godot). For now the
  document is JSON text; the [web editor](../../tools/editor-web/) and the MCP server help write it.
- The debugger and traces, the Guide, and the gameplay modules (Inventory, Quest, Dialogue,
  Behavior, Character, Traversal, Stats, Shooter, Melee), which are Unity only for now.
