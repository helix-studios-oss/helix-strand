# Strand MCP server

An [MCP](https://modelcontextprotocol.io) server that lets AI agents (Claude Code, Claude Desktop,
Cursor, VS Code and any other MCP client) work with Strand: find nodes, read the guide, write
Events, validate them, run them in a simulator and scaffold new nodes and modules.

It runs over stdio, has no network access and only reads and writes files under one folder.

## Install

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
git clone https://github.com/helix-studios-oss/helix-strand
cd helix-strand
dotnet pack tools/mcp/Strand.Mcp -c Release -o artifacts
dotnet tool install --global HelixStudios.Strand.Mcp --add-source artifacts
strand-mcp --help
```

To run it from the source instead, use `dotnet run --project tools/mcp/Strand.Mcp -- <options>`
(build it once first with `dotnet build tools/mcp/Strand.Mcp`, so the client does not wait for
the first build).

## Options

| Option | What it does |
|---|---|
| `--unity-project <dir>` | Uses the project's node catalog, `Library/Strand/catalog.json`, which the Unity Editor writes after every script reload (Strand 0.3.1 or later), so the agent sees the project's modules too. The server reloads the file when Unity rewrites it. Module guide files (`strand-guide*.json`) in `Assets`, `Packages` and `Library/PackageCache` are added to the guide. |
| `--godot-project <dir>` | Uses the Godot project's node catalog, `.godot/strand/catalog.json`, which the Strand editor plugin writes when the editor starts (and **Project > Tools > Strand: Export Node Catalog**), as engine `godot`. Reloaded when it changes. |
| `--unreal-project <dir>` | Uses the Unreal project's node catalog, `Saved/Strand/catalog.json`, which the Strand plugin writes when the editor starts (and the console command `Strand.ExportCatalog`), as engine `unreal`. Reloaded when it changes. |
| `--root <dir>` | The only folder `event_read` and `event_write` may use. Default: the Unity, Godot or Unreal project if given, else the current folder. |
| `--catalog <engine=file>` | Adds or replaces an engine catalog (`strand.catalog/0`), for example `--catalog godot=godot.catalog.json`. |

Without `--unity-project` the server uses the Unity catalog snapshot it was built with
([`engines/unity/catalog/unity.catalog.json`](../../engines/unity/catalog/unity.catalog.json)), and
without `--godot-project` the snapshot of the [Godot addon](../../engines/godot/)
([`engines/godot/catalog/godot.catalog.json`](../../engines/godot/catalog/godot.catalog.json)). Engine
`stage` is [Strand Stage](../../engines/stage/), the runtime of scene files that the MonoGame player and the
Strand Editor use ([`engines/stage/catalog/stage.catalog.json`](../../engines/stage/catalog/stage.catalog.json)).
Engine `unreal` is the [Unreal plugin](../../engines/unreal/) (a preview), from
[`engines/unreal/catalog/unreal.catalog.json`](../../engines/unreal/catalog/unreal.catalog.json) unless
`--unreal-project` is given.
Every tool that takes an `engine` accepts `unity` (the default), `godot`, `stage`, `unreal` or `core`.

## Connect a client

**Claude Code**, from your game's folder:

```
claude mcp add strand -- strand-mcp --unity-project .
```

**Claude Desktop** (`claude_desktop_config.json`), and most other clients use the same shape:

```json
{
  "mcpServers": {
    "strand": {
      "command": "strand-mcp",
      "args": ["--unity-project", "C:/Games/MyGame"]
    }
  }
}
```

Then ask, for example: *"Make an Event for the door: when the player presses Space and has the
key, it slides up 3 units; otherwise show Locked. Simulate it and save it to
Assets/Events/door.strand.json."*

## Tools

| Tool | What it does |
|---|---|
| `catalog_overview` | Engines, modules and categories with node counts. Start here. |
| `catalog_search` | Finds nodes by words ("wait", "play sound", "key pressed"), with kind and module filters. |
| `catalog_describe` | One node: params with types and defaults, its Inspector sentence, which engines have it, when to use it and when not, and complete example Events. |
| `guide_read`, `guide_search` | The guide in English or Spanish: topics, glossary, lessons and a page per node. |
| `spec_read` | The specification: format, execution, catalog, core nodes, scene files and the JSON Schemas. |
| `event_validate` | Checks an Event against the engine's catalog and shows it as the Inspector would. Gives advice for common mistakes. |
| `event_simulate` | Runs one or more Events without an engine: wait, press and release keys, send commands, fire Triggers, set variables, enable and disable objects. Reports logs, engine calls, variables, runs and errors. |
| `event_port` | Moves an Event from Unity to Godot or Stage: renames the Unity nodes to their twins (tags become groups and prefabs scenes in Godot; prefabs become template objects in Stage), validates the result and lists values to check by hand (scene names become paths). |
| `scene_validate` | Checks a scene file (`strand.scene/0`): its objects and fields, then every Event of every object against the `stage` catalog, with the path of each problem. |
| `event_read`, `event_write` | Read and write `.json` files under the root folder. Writing validates first and needs `overwrite` to replace a file. |
| `trace_read` | What really ran in the last Play session in Unity (`Library/Strand/trace.json`, saved by the Debugger, Strand 0.4 or later): runs, each step's result, Condition checks, logs and errors with where they happened, each step as its Inspector sentence. Filters by object, Event, run or errors only. |
| `conformance_run` | Runs the conformance suite on the C# core. |
| `node_scaffold` | The code of a new node (registration, class, guide page with an example), for Unity or for the core. |
| `module_scaffold` | The files of a new Unity module, like [example-lights](../../modules/example-lights/unity/). |

The scaffold tools return code; they never write it.

### What the simulator runs

Core nodes (control flow, variables, math, timing, logic, debug) run on the real C# core. Engine
nodes are recorded in `engine_calls` in order; Instructions with a duration (tweens) wait for it.
A few run for real because the flow depends on them: Send command, Set active and Destroy (Free in
Godot), in their `unity.*`, `godot.*`, `stage.*` and `unreal.*` forms. Engine
Conditions and Signals return a default unless you give a value in `stubs`, for example
`{"unity.random.chance@1": true}`. Simulations stop after 200,000 ticks.

## Develop

```
dotnet test tools/mcp/Strand.Mcp.Tests
```

The tests check every guide example and demo Event against the catalog, play small games (`Strand.Mcp.Tests/Scenarios`)
in the simulator, compile the scaffolded code with Roslyn and talk to the server over stdio.

After changing Unity nodes, refresh the snapshot: open a project with the package, then copy its
`Library/Strand/catalog.json` over `engines/unity/catalog/unity.catalog.json` (keep the `engine`,
`package` and `version` fields, and leave out the nodes that a `modules/*/*.catalog.json` has). For Godot, export the catalog with the Godot test runner and
`python3 tools/godot/catalog.py` (see [engines/godot](../../engines/godot/)); CI checks it. The Stage
snapshot is rewritten by `STRAND_UPDATE_SNAPSHOTS=1 dotnet test engines/stage/Strand.Stage.Tests`, and the
Unreal catalog by `python3 tools/unreal/make_catalog.py` (its source). A test
checks that a node id shared by several engines takes the same params everywhere, and that every node a
port map renames keeps its twin's params.
