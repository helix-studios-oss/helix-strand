<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="branding/strand-logo-dark.svg">
    <img src="branding/strand-logo.svg" alt="Strand by Helix Studios" width="336">
  </picture>
</p>

<p align="center"><b>Open-source visual scripting for games, for every engine.</b><br>
Build gameplay in the Inspector with Events, Triggers, Instructions and Conditions. No code, no node spaghetti.</p>

<p align="center">
  <a href="https://github.com/helix-studios-oss/helix-strand/actions/workflows/conformance.yml"><img src="https://github.com/helix-studios-oss/helix-strand/actions/workflows/conformance.yml/badge.svg" alt="CI"></a>
  <a href="#license"><img src="https://img.shields.io/badge/license-MIT%20%2F%20Apache--2.0-5B3FB0" alt="License: MIT or Apache 2.0"></a>
  <img src="https://img.shields.io/badge/status-preview-A78BFA" alt="Status: preview">
  <img src="https://img.shields.io/badge/engines-Unity%20%C2%B7%20Godot%20%C2%B7%20MonoGame%20%C2%B7%20L%C3%96VE%20%C2%B7%20Unreal-555" alt="Engines">
</p>

<p align="center">
  <a href="#quick-start-unity">Quick start</a> ·
  <a href="#engines">Engines</a> ·
  <a href="#modules">Modules</a> ·
  <a href="#use-it-with-ai-agents">AI agents</a> ·
  <a href="spec/">Specification</a> ·
  <a href="docs/ROADMAP.md">Roadmap</a>
</p>

---

<table>
<tr>
<td width="40%" valign="top">
<img src="docs/images/unity-inspector-door.png" alt="A Strand Event in the Unity Inspector: a door that opens when the player has the key">
</td>
<td valign="top">

### Gameplay that reads like a sentence

[Play the eight Unity demos](samples/StrandUnity/README.md)

A door that opens only if you have the key, built in the Inspector:

- **When** Space is pressed
- **If** `hasKey` is true: play a sound, show a message, slide the door up, wait, slide it back
- **Else:** play the locked sound, show a hint and shake the door

Every step is a card you can read out loud. Pick nodes from a searchable list, reorder them,
turn them off, put a breakpoint on them and watch them run while you play.

The same Event is saved as plain JSON, so it diffs well in Git, AI agents can write it, and it
runs unchanged on every engine Strand supports.

</td>
</tr>
</table>

## How it works

Strand is built around four ideas. If you can describe a behavior with them, you can build it.

| Concept | What it does | Example: a door |
|---|---|---|
| **Event** | One behavior: its Triggers and its ordered list of Instructions | Open the door |
| **Trigger** | Starts the Event when something happens | The player presses Space |
| **Instruction** | One step; steps run top to bottom and can wait | Play a sound, move the door |
| **Condition** | A true/false check used by control Instructions such as *If* | Does the player have the key? |

Values come from **Signals**: a constant, a variable, the time, the object that started the
Event, a calculation and so on. Every run carries its **Args**: the **Source** (the object that
owns the Event) and the **Target** (the other object involved, such as whoever walked into the
trigger).

<details>
<summary>The door above, as a Strand document</summary>

```json
{
  "format": "strand.event/0",
  "id": "demo-open-door",
  "name": "Open the door",
  "triggers": [
    { "type": "input.button.on-press@1", "params": { "binding": "<Keyboard>/space" } }
  ],
  "instructions": [
    {
      "type": "core.control.if@1",
      "params": {
        "conditions": [
          {
            "type": "core.logic.is-true@1",
            "params": { "value": { "signal": "core.variables.get@1", "params": { "name": "hasKey" } } }
          }
        ],
        "then": [
          { "type": "stage.ui.show-message@1", "params": { "text": "The door opens!", "seconds": 2 } },
          { "type": "tween.transform.move-by@1", "params": { "offset": [0, -169, 0], "duration": 1.2, "ease": "out-cubic" } },
          { "type": "core.control.wait-seconds@1", "params": { "seconds": 2 } },
          { "type": "tween.transform.move-by@1", "params": { "offset": [0, 169, 0], "duration": 1, "ease": "out-bounce" } }
        ]
      }
    },
    {
      "type": "core.control.else@1",
      "params": {
        "then": [
          { "type": "stage.ui.show-message@1", "params": { "text": "Locked. Press K to pick up the key first.", "seconds": 2.5 } }
        ]
      }
    }
  ]
}
```

Shortened from the [Basics demo](engines/stage/demo/basics.scene.json). The format is described
in the [specification](spec/format-v0.md).

</details>

## Why Strand

- **Inspector first, not graph first.** Behaviors are ordered lists of readable cards, right on the
  object they belong to. Flow control (If, Else, loops, waits, Stop) is just more cards.
- **One format, many engines.** Events are stored in a neutral, versioned JSON format with a written
  [specification](spec/) and a [conformance suite](conformance/) of 79 cases. The C#, Lua, C++ and
  JavaScript runtimes all pass it, so an Event behaves the same everywhere.
- **Debug what you built.** A timeline of every run with the result of each step and Condition,
  errors with where they happened, live variables, breakpoints and stepping, and result marks on the
  Inspector cards while playing.
- **Agent-first.** An [MCP server](tools/mcp/) lets AI agents search the catalog, write, validate and
  simulate Events, read what ran in your last Play session and scaffold new nodes and modules.
- **Modular.** The core is small. Everything else (input, audio, tweens, saving, inventory, quests,
  AI, combat…) is a module with a manifest, stable node IDs like `core.control.if@1` and its own
  package. You can [write your own](docs/module-authoring.md).
- **Free and open.** Dual-licensed MIT or Apache 2.0, with no engine runtime fees and no lock-in:
  your logic is data you own.

## Quick start (Unity)

Unity 2022.3 or later (built and tested on Unity 6). In **Window > Package Manager**, click
**+ > Add package from git URL…** and paste:

```
https://github.com/helix-studios-oss/helix-strand.git?path=/engines/unity/com.helixstudios.strand
```

Then:

1. Open **Tools > Strand > Demos** and play the Basics demo.
2. Select any object and click **Add Component > Strand > Strand Event**. Add a Trigger, then Instructions.
3. Open **Tools > Strand > Guide** for every node with examples, short lessons and a glossary
   (English and Spanish).

The [Quick Start](engines/unity/com.helixstudios.strand/Documentation~/tutorial.md) walks through
your first Event and shows other ways to install (a `.tgz` or a folder on disk). The
[guide on what to use and when](engines/unity/com.helixstudios.strand/Documentation~/guide.md) is a
good next read.

## Engines

| Engine | Status | Runtime | Get started |
|---|---|---|---|
| **Unity** 2022.3+ / Unity 6 | Preview, most complete | [C# core](core/dotnet/) | [Unity package](engines/unity/com.helixstudios.strand/) |
| **Godot** 4.8 .NET | Preview | [C# core](core/dotnet/) | [Strand for Godot](engines/godot/) |
| **MonoGame** | Preview | [C# core](core/dotnet/) + [Strand Stage](engines/stage/) | [Strand for MonoGame](engines/monogame/) |
| **LÖVE** 11.5 | Preview | [Lua core](core/lua/) (LuaJIT, Lua 5.1 to 5.4) | [Strand for LÖVE](engines/love/) |
| **Unreal** | Early preview, not yet compiled in Unreal Engine | [C++ core](core/cpp/) (C++17) | [Strand for Unreal](engines/unreal/) |

<details>
<summary>Install in Godot, Unreal, MonoGame or LÖVE</summary>

**Godot 4.8 .NET:** copy [`engines/godot/addons/strand`](engines/godot/addons/strand/) into your
project's `addons/` folder, build the C# project and enable **Strand** in
**Project Settings > Plugins**.

**Unreal (preview):** copy [`engines/unreal/Strand`](engines/unreal/Strand/) into your project's
`Plugins/` folder and open the project so Unreal builds it.

**MonoGame (.NET 8 or later):** play a scene file with the player:

```
dotnet run --project engines/monogame/Strand.MonoGame.Player -- engines/stage/demo/basics.scene.json
```

**LÖVE 11.5:** see [Strand for LÖVE](engines/love/). The player bundles the Basics demo and plays
the same scene files as MonoGame.

</details>

## Edit and play without an engine

<p align="center">
  <img src="tools/editor/docs/editor-scene.png" alt="Strand Editor: the Basics scene as the world, with the Hierarchy, the Inspector and the Lamp's Event floating on it" width="800">
</p>

**Strand Editor** edits scene files and single Event documents (for Stage, Unity or Godot) with the
same sentences as the Inspector, and checks them as you type.

- [Strand Editor](tools/editor/) is a native app written in Rust ([egui](https://github.com/emilk/egui)):
  the game's world fills the window and the panels float on it. Events read as When and Do, step by
  step, with a type picker that searches every node, and values that are constants, variables or
  Signals. It opens and saves files natively and plays the scene in MonoGame or LÖVE with **F5**. A
  Windows build comes from the CI's `editor` job.

Scenes use [Strand Stage](engines/stage/), a small JSON format for 2D scenes with objects,
colliders and Events ([scene spec](spec/scene-v0.md)).

## Modules

Install modules from **Tools > Strand > Modules** in Unity (it adds their dependencies in the same
step), or from a git URL such as
`https://github.com/helix-studios-oss/helix-strand.git?path=/modules/inventory/unity`.

| Module | What it adds | Demo |
|---|---|---|
| Tween, Audio, Input, Save & Load | Built into the core package | Basics, Core |
| [Inventory](modules/inventory/unity/) | Items, bags, shops, crafting, equipment and an inventory window | Inventory |
| [Quest](modules/quest/unity/) | Quests with trees of tasks, a tracker, a journal, a compass and a minimap | Quests |
| [Dialogue](modules/dialogue/unity/) | Lines, choices, actors, bubbles and a dialogue box | Dialogue |
| [Behavior](modules/behavior/unity/) | AI agents with states, behavior trees, scored decisions, plans and patrols | Behavior |
| [Perception](modules/perception/unity/) | Stealth: guards that see, hear, smell and remember, with light, din and evidence (needs Behavior) | Perception |
| [Character](modules/character/unity/) | Characters set up in the Inspector (player input, motion, driver, rotation, animation, IK, footsteps, ragdoll) that walk, run, jump, crouch and do actions | Character |
| [Locomotion](modules/locomotion/unity/) | Gaits, facing where it goes or where the camera looks, aiming, and overlays held over the legs (needs Character) | Locomotion |
| [Traversal](modules/traversal/unity/) | Ladders, ledges, zip lines and parkour (needs Character) | Traversal |
| [Interaction](modules/interaction/unity/) | Buttons, levers, seats and things to pick up, carry and push (needs Character) | Plaza |
| [Ragdoll](modules/ragdoll/unity/) | Hits that swing a limb or knock the body down, falls and get-ups (needs Character) | Ragdoll |
| [Mounts](modules/mounts/unity/) | Horses and other mounts to get on, ride and whistle for (needs Character) | Mounts |
| [Stats](modules/stats/unity/) | Health, stamina, stats with modifiers, levels, damage and timed effects | Stats |
| [Shooter](modules/shooter/unity/) | Guns with ammo, reloading, spread, projectiles and blasts (needs Stats) | Shooter, Range |
| [Melee](modules/melee/unity/) | Combos, blocks, parries and staggers (needs Stats and Character) | Melee |
| [Freeflow](modules/freeflow/unity/) | Fights against several enemies: strikes that glide to the target, counters, dodges and takedowns (needs Stats and Character) | Freeflow |
| [Destruction](modules/destruction/unity/) | Limbs that come off and objects that break into pieces (needs Stats) | Destruction |
| [VFX](modules/vfx/unity/) | Effects made from the body when a character dies (needs Stats) | VFX |
| [Camera](modules/camera/unity/) | Shot Cameras set up in the Inspector (third person, first person, follow, fixed, lock-on, follow track, group, anchor peek, animation); Change and Revert with blends, shake, kick and zoom | Camera |

Modules have a manifest and are listed in a [registry](docs/registry.md). Start your own from
[writing a module](docs/module-authoring.md) and the [example module](modules/example-lights/unity/).

### Demos

Every demo is built only with Strand Events and ships with its package. Open them from
**Tools > Strand > Demos**: Basics, and one scene per module. [The full list](engines/unity/com.helixstudios.strand/Documentation~/demos.md)
has the steps of each guided tour. To play them right away, open [samples/StrandUnity](samples/StrandUnity/).

<table>
<tr>
<td width="50%"><img src="docs/images/freeflow.jpg" alt="The Freeflow demo"><br><b>Freeflow</b>: strike, counter and dodge while four fighters take turns (Freeflow, Stats, Character)</td>
<td width="50%"><img src="docs/images/perception.jpg" alt="The Perception demo"><br><b>Perception</b>: steal a gem past guards that see, hear and remember (Perception, Behavior)</td>
</tr>
<tr>
<td width="50%"><img src="docs/images/traversal.jpg" alt="The Traversal demo"><br><b>Traversal</b>: vault, climb, hang, slide and ride a zip line (Traversal, Character)</td>
<td width="50%"><img src="docs/images/quests.jpg" alt="The Quests demo"><br><b>Quests</b>: a quest with a tree of tasks, a journal, a compass and a minimap (Quest, Dialogue)</td>
</tr>
</table>

## Use it with AI agents

The [Strand MCP server](tools/mcp/) connects Claude Code, Claude Desktop and other MCP clients to
your project. Agents can search the node catalog, read the guide, write, validate and simulate
Events (modules included), read the trace of your last Play session, port Events between engines
and scaffold nodes and modules.

```
dotnet pack tools/mcp/Strand.Mcp -c Release -o artifacts
dotnet tool install --global HelixStudios.Strand.Mcp --add-source artifacts
claude mcp add strand -- strand-mcp --unity-project /path/to/your/game
```

Use `--godot-project` or `--unreal-project` for those engines.

## Project status

Strand is in **preview**. Every milestone of the first plan is done (M0 to M11): the
specification and conformance suite, the C#, Lua and C++ runtimes, the Unity package with its
debugger, the MCP server, the official modules, the Godot, MonoGame, LÖVE and Unreal ports and the
standalone editor. Formats and APIs may still change before 1.0; documents carry a format version
and nodes a major version so they can be migrated.

See the [roadmap](docs/ROADMAP.md) for what each milestone covers and what comes next, and the
[changelog](engines/unity/com.helixstudios.strand/CHANGELOG.md) of the Unity package.

## Repository layout

```
spec/          format, execution semantics, JSON Schemas, RFCs
conformance/   test cases with expected traces
core/          runtimes with no engine dependencies: C# (dotnet), Lua, C++
engines/       unity, godot, stage (engine-free runtime), monogame, love, unreal
modules/       Inventory, Quest, Dialogue, Behavior, Character, Traversal, Stats, Shooter, Melee, Camera
tools/         CLI, MCP server, reference interpreter, web and desktop editors
docs/          roadmap, registry, module authoring
branding/      logos
```

## Contributing

Contributions are welcome: bug reports, nodes, modules, engine adapters and docs. Please read
[CONTRIBUTING](CONTRIBUTING.md) first. Changes to runtime behavior start in the
[specification](spec/) and come with conformance cases, so every engine stays in step.

## License

Dual-licensed under [MIT](LICENSE-MIT) or [Apache 2.0](LICENSE-APACHE), at your option.

Strand is an independent project by Helix Studios. See [NOTICE](NOTICE).
