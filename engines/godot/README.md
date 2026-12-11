# Strand for Godot

Strand Events in Godot 4 (.NET): Triggers, Instructions, Conditions and Signals, edited as sentences
in the Inspector. The same Event documents run in Unity and Godot: both use the same C# core, and the
Godot addon passes the whole [conformance suite](../../conformance/) (79 of 79 cases) inside Godot.

![The Strand Event Inspector in Godot](docs/inspector.png)

## Requirements

- Godot 4.8 with .NET (the "mono" download). Built and tested with 4.8 stable; earlier 4.x
  versions are untested.
- The .NET 10 SDK (what Godot.NET.Sdk 4.8 builds with).
- Your project needs C#. If it has no `.csproj` yet, create one with **Project > Tools > C# > Create
  C# solution**.

## Install

1. Copy [`addons/strand`](addons/strand/) into your project's `addons/` folder.
2. Build the project (the hammer button at the top right, or `dotnet build`). Strand's sources
   compile into your game's assembly; it has no other dependencies.
3. Enable **Strand** in **Project > Project Settings > Plugins**.

## Quick start

1. Select the node that should do something, such as a door, and add a child node of type
   **StrandEvent** (search "Strand" in the Create New Node dialog).
2. In the Inspector, click **Add Trigger** and pick *On start*, *On enter* (for an Area3D),
   *On press* (a key) or any other Trigger.
3. Click **Add Instruction** and pick what happens: *Show message*, *Move by* (Tween), *Play sound*,
   *Set active*… Click a card's sentence to open its fields.
4. Run the scene.

An Event acts on its parent, its **Subject**: object fields left on **Self** mean that node. Other
choices are **Target** (the other node of the Trigger: what entered the area, what was hit),
**Node…** (pick one in the scene; it is stored in the Event's References) and **By name** (a node
name or path found when the Instruction runs, handy in instanced scenes). The ƒ button next to a
field swaps the fixed value for a **Signal**, a value computed while running: a variable, the time,
math, a node's position or property.

The **JSON** tab shows the Event document. You can paste a document from Unity, from the
[MCP server](../../tools/mcp/) or from a file there and apply it. Problems (unknown nodes, missing
values) are listed under the cards.

![The node picker](docs/node-picker.png)

## Nodes

The Godot catalog has 88 nodes: the 35 core nodes every engine has (control flow, variables,
logic, math, text, time), 27 Godot nodes and the Tween, Audio, Input and Save modules, which keep
their Unity ids, so documents that use them move between engines unchanged.

| Kind | Godot nodes (`godot.…@1`) |
|---|---|
| Triggers | On enter, On exit (Area2D/Area3D, filter by group), On collision (RigidBody2D/3D), On pressed (any BaseButton), On signal (any signal of the Subject; its arguments become `arg1`, `arg2`…) |
| Instructions | Set active, Set visible, Free, Spawn (a PackedScene), Set color, Show message, Set text, Send command, Change scene, Reload scene, Keep moving, Set property, Call method, Emit signal |
| Conditions | Is active, In group, Chance |
| Signals | Position, Name, Property, Random number, Vector |

- **Set active** hides a node and turns its processing off (its Events stop too); **Set visible**
  only hides it.
- **Set property** and **Property** take Godot property paths such as `position`, `modulate:a` or
  `material_override:albedo_color`; **Call method** and **Emit signal** pass a list of values.
- Asset fields (sounds, scenes) hold a resource path such as `res://sounds/door.wav`.
- Input bindings: `<Keyboard>/space`, `<Mouse>/leftButton`, `<Gamepad>/buttonSouth`,
  `action:jump` (an Input Map action), `action:left,right,down,up` (four actions as a stick),
  `wasd` and `arrows`; join alternatives with `|`.

## Variables, saving and messages

- **StrandVariables** node: a dictionary of variables. With Scope **Local** they become the local
  variables of its parent (shared by every Event of that node); with **Global** they define
  global variables that are not set yet.
- **StrandSaveState** node: what *Save game* stores for its parent: local variables, the
  transform and whether it is active. Its Id defaults to the node's path in the scene. Saves are
  JSON files in `user://strand/saves/`.
- *Show message* draws message boxes at the bottom of the screen; nothing to set up.

## From Unity to Godot

Core and module nodes are the same in both engines. Unity-only nodes have Godot twins (tags become
groups, prefabs become scenes, scene names become `res://` paths):

```
python3 tools/godot/port.py door.json > door.godot.json
```

The MCP tool `event_port` does the same for agents and validates the result. The map is
[`catalog/unity-to-godot.json`](catalog/unity-to-godot.json).

## Your own nodes

Any class with a public parameterless constructor that implements `IStrandNodeProvider` adds nodes
to the catalog; Strand finds it on its own. Implement `IStrandHostSetup` too when the nodes keep
per-game state. Node ids, params and summaries follow the [catalog spec](../../spec/catalog-v0.md).
The Inspector draws the Lucide icons of Strand's own nodes; other icon names get a generic one.

```csharp
public sealed class LightsNodes : Strand.GodotEngine.IStrandNodeProvider
{
    public void AddNodes(Strand.Catalog.NodeCatalog catalog) =>
        catalog.Add(Strand.Catalog.NodeDescriptor.Instruction("lights.light.switch@1", "Switch light", () => new SwitchLight(),
                Strand.Catalog.ParamDescriptor.Object("target"), Strand.Catalog.ParamDescriptor.Bool("on", true))
            .WithIcon("lightbulb").WithSummary("Switch {target} light {on}"));
}
```

## AI agents

With the plugin enabled, the editor writes the project's catalog (including your own nodes) to
`.godot/strand/catalog.json`; **Project > Tools > Strand: Export Node Catalog** writes it again.
Point the [MCP server](../../tools/mcp/) at the project:

```
claude mcp add strand -- strand-mcp --godot-project /path/to/your/game
```

Agents then search, validate and simulate with `engine: "godot"`.

## Demo

[`demo/basics.tscn`](demo/basics.tscn) is the door-and-key demo, built from the same documents as
the Unity Basics demo: press K to pick up the key (the lamp turns green), Space to open the door,
F5 to save and F9 to load.

![The Basics demo](docs/basics-demo.png)

## Not in Godot yet

The Debugger window and Play traces, the Guide and Modules windows, and the gameplay modules
(Inventory, Quest, Dialogue, Behavior, Character, Traversal, Stats, Shooter, Melee) with their
demos are Unity only for now. Their logic is portable C#, so they can follow.

## Working on the addon

```
python3 tools/godot/sync-core.py     # copy the core, the conformance runner and cases (after core changes)
python3 tools/godot/demo_basics.py   # regenerate the demo scene from the Unity demo documents
python3 tools/godot/make-icons.py    # Lucide icons for the editor (needs the lucide-static package)
cd engines/godot
dotnet build
godot --headless --path . --import
godot --headless --path . res://tests/run_tests.tscn -- --conformance --adapter --export-catalog /tmp/godot.catalog.json
python3 ../../tools/godot/catalog.py /tmp/godot.catalog.json   # update the snapshot the MCP server ships
```

`addons/strand/Core` and `tests/Conformance` are generated copies: edit the originals in
`core/dotnet`. Without `--headless`, `-- --capture-demo file.png` saves a screenshot of the demo,
and `STRAND_EDITOR_CAPTURE=file.png godot --editor --path .` saves one of the Inspector.
