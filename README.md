<p align="center">
  <img src="branding/strand-logo.svg" alt="Strand by Helix Studios" width="336">
</p>

<p align="center"><b>Open source visual scripting for games, for every engine.</b></p>

---

Strand lets you build gameplay without writing code, using four simple ideas:

| Concept | What it does | Example: a door |
|---|---|---|
| **Event** | Holds the Triggers and the ordered Instructions of one behavior | Opens the door |
| **Trigger** | Starts the Event when something happens | The player enters the doorway |
| **Instruction** | One step of the sequence; steps run top to bottom and may wait | Play a sound, animate the door |
| **Condition** | A true/false check used by control Instructions | Does the player have the key? |

Values come from **Signals** (a constant, a variable, the time, the object that triggered the
Event, a calculation…), and every run carries **Args** with its **Source** (the Event's owner) and
**Target** (the other object involved).

## Why Strand

- **One format, many engines.** Events are stored in a neutral, versioned JSON format with a written
  [specification](spec/) and a [conformance suite](conformance/). Every engine that passes the suite
  behaves the same.
- **Engines:** Unity, Godot (.NET) and MonoGame share a C# core; LÖVE (Lua) and Unreal (C++) get
  native ports. A standalone editor (desktop app or one web page) works for all of them.
- **Agent-first.** An MCP server lets AI agents search nodes, create and validate Events, simulate
  runs and scaffold new nodes.
- **Built to scale.** Stable node IDs (`core.control.if@1`), schema migrations, independent packages
  and performance budgets.

## Status

Early development. Done so far:

- **M0:** the [v0 specification](spec/) and a [conformance suite](conformance/) of 79 cases.
- **M1:** the [C# core](core/dotnet/) (no dependencies, .NET Standard 2.1) and a `strand` CLI. It
  passes all 79 cases, like the [JavaScript reference interpreter](tools/reference-js/).
- **M2:** the [Unity package](engines/unity/com.helixstudios.strand/): the Strand Event Inspector
  with icons and sentence cards, variables (global and local), a demo scene, a Quick Start and a
  [guide on what to use and when](engines/unity/com.helixstudios.strand/Documentation~/guide.md).
  Tested in Unity 6.7 (6000.7.0f1) with the Input System and Fast Enter Play Mode.
- **Modules:** Tween, Audio, Input and Save & Load ship with the Unity package. Modules have a
  manifest and a [registry](docs/registry.md); see [writing a module](docs/module-authoring.md) and
  the [example module](modules/example-lights/unity/).
- **Guide and demos:** an interactive Guide window in Unity (every node with examples, lessons,
  a glossary, English and Spanish) and three demos: Basics, Trivia Rush and Nebula Run.
- **M3:** the [MCP server](tools/mcp/): agents search the catalog, read the guide, write,
  validate and simulate Events, read what ran in the last Play session, and scaffold nodes and
  modules.
- **M4:** the Debugger: a timeline of every run with the result of each step and Condition,
  errors with where they happened, live variables, breakpoints and stepping, and result marks on
  the Inspector cards while playing.
- **M7:** the first official modules, each in its own package: [Inventory](modules/inventory/unity/)
  (items, bags, an inventory window), [Quests](modules/quest/unity/) (tasks, a tracker, a journal)
  and [Dialogue](modules/dialogue/unity/) (lines, choices, a dialogue box), with a demo that uses
  the three: The Mushroom Gate. Their logic is portable C# with its own tests, and the MCP
  simulator runs them for real.
- **M9:** the [Behavior](modules/behavior/unity/) module: agents with states (each state is the
  Events that listen to it), sight and hearing, movement (NavMesh, Character Controller or
  Rigidbody), patrol routes and scored decisions, with the demo The Night Watch: sneak past a
  guard that patrols, hears, chases and searches.
- **M11:** [Character](modules/character/unity/) (player and scripted characters
  that walk, run, jump, crouch and dash, and a follow camera) and [Traversal](modules/traversal/unity/)
  (ladders, ledges and zip lines), with the platformer demo Cloud Climb, and [Stats](modules/stats/unity/)
  (health, stamina and stats with modifiers, damage with defense, timed effects), and
  [Shooter](modules/shooter/unity/) (guns with ammo, reloading, spread, projectiles and blasts that
  hurt through Stats) and [Melee](modules/melee/unity/) (combos, blocks, parries and staggers), with the
  combat demo Arena Trial: two waves of goblins, a brute and a crossbow tower.
- **M5:** [Strand for Godot](engines/godot/) (4.8 .NET): the same Event documents run in Godot. The
  addon passes the conformance suite inside Godot, has its own Godot nodes (areas, signals,
  properties, scenes), the Tween, Audio, Input and Save modules, the sentence-card Inspector and
  the door-and-key demo. The MCP server knows the `godot` engine and ports Unity Events to it.
- **M6:** edit and play without Unity or Godot. [Strand Stage](engines/stage/) runs **scene files**
  (a small JSON format for 2D scenes with objects, colliders and Events), [Strand for MonoGame](engines/monogame/)
  draws and plays them, and the [web editor](tools/editor-web/) edits scenes and single Event
  documents (for Stage, Unity or Godot) in the browser, in one HTML file. The
  [desktop editor](tools/editor-desktop/) (Tauri, Rust) wraps it with native files and Play (F5)
  in MonoGame or LÖVE.
- **M8:** [Strand for LÖVE](engines/love/): a [Lua core](core/lua/) that passes the conformance
  suite on LuaJIT and Lua 5.1 to 5.4, Strand Stage ported to Lua, and a LÖVE 11.5 player that plays
  the same scene files as MonoGame (the Basics demo is bundled).
- **M10:** a [C++ core](core/cpp/) (C++17, no dependencies) that passes the conformance suite with
  GCC, Clang and MSVC, and [Strand for Unreal](engines/unreal/), a plugin with a Strand Event
  component, 25 Unreal nodes and the Tween, Input, Audio and Save modules. The plugin is a preview:
  it has not been compiled in Unreal Engine yet. The MCP server knows the `unreal` engine.

See the [roadmap](docs/ROADMAP.md).

## Install in Unity

Unity 2022.3 or later (built for Unity 6). In **Window > Package Manager**, click **+ > Add package from git URL…** and paste:

```
https://github.com/maxshdev/helix-strand.git?path=/engines/unity/com.helixstudios.strand
```

Add modules the same way, or from **Tools > Strand > Modules** (tab Registry):

```
https://github.com/maxshdev/helix-strand.git?path=/modules/inventory/unity
https://github.com/maxshdev/helix-strand.git?path=/modules/quest/unity
https://github.com/maxshdev/helix-strand.git?path=/modules/dialogue/unity
https://github.com/maxshdev/helix-strand.git?path=/modules/behavior/unity
https://github.com/maxshdev/helix-strand.git?path=/modules/character/unity
https://github.com/maxshdev/helix-strand.git?path=/modules/traversal/unity
https://github.com/maxshdev/helix-strand.git?path=/modules/stats/unity
https://github.com/maxshdev/helix-strand.git?path=/modules/shooter/unity
https://github.com/maxshdev/helix-strand.git?path=/modules/melee/unity
```

Traversal needs Character, and Shooter and Melee need Stats: install those first, or install from the
Modules window, which adds them in the same step.

Then open **Tools > Strand > Guide** and **Tools > Strand > Demos**. The
[Quick Start](engines/unity/com.helixstudios.strand/Documentation~/tutorial.md) shows the other
ways to install (a `.tgz` or a folder on disk).

## Install in Godot

Godot 4.8 .NET: copy [`engines/godot/addons/strand`](engines/godot/addons/strand/) into your project's
`addons/` folder, build the C# project and enable **Strand** in **Project Settings > Plugins**. See
[Strand for Godot](engines/godot/).

## Install in Unreal (preview)

Copy [`engines/unreal/Strand`](engines/unreal/Strand/) into your project's `Plugins/` folder and open
the project so Unreal builds it. Not yet compiled in Unreal Engine: see
[Strand for Unreal](engines/unreal/).

## Edit and play without an engine

Install the [desktop editor](tools/editor-desktop/) (Windows installer or portable zip from the CI's
`desktop (windows)` job) to edit a scene file and play it with F5. Or open the
[web editor](tools/editor-web/) (`strand-editor.html`, one file) and play the scene with the MonoGame
player (.NET 8 or later):

```
dotnet run --project engines/monogame/Strand.MonoGame.Player -- engines/stage/demo/basics.scene.json
```

## Use it with AI agents

The [Strand MCP server](tools/mcp/) connects Claude Code, Claude Desktop and other MCP clients to
your project:

```
dotnet pack tools/mcp/Strand.Mcp -c Release -o artifacts
dotnet tool install --global HelixStudios.Strand.Mcp --add-source artifacts
claude mcp add strand -- strand-mcp --unity-project /path/to/your/game
```

For a Godot project use `--godot-project /path/to/your/game`, for Unreal `--unreal-project /path/to/your/game`.

## Repository layout

```
spec/          format, execution semantics, JSON Schemas, RFCs
conformance/   test cases with expected traces
core/          C# core (core/dotnet), Lua core (core/lua), C++ core (core/cpp); no engine dependencies
tools/         CLI, MCP server, reference interpreter, web editor (tools/editor-web), desktop editor (tools/editor-desktop)
engines/       unity, godot, stage (engine-free runtime), monogame, love, unreal
modules/       separate modules: Inventory, Quest, Dialogue, Behavior, Character, Traversal, Stats, Shooter, Melee
docs/          documentation
branding/      logos
```

## License

Dual-licensed under [MIT](LICENSE-MIT) or [Apache 2.0](LICENSE-APACHE), at your option.

Strand is an independent project by Helix Studios. See [NOTICE](NOTICE).
Contributions are welcome: please read [CONTRIBUTING](CONTRIBUTING.md) first.
