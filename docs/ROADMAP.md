# Roadmap

Every milestone is published when done. All milestones of the first plan are done (December 2026),
and the M6 editor has a desktop version: [Strand Editor for the desktop](../tools/editor-desktop/)
(Tauri, Rust) with native files and Play in MonoGame or LÖVE.
Unity comes first; the other engines follow once the modules are in place.

| Milestone | Scope | Done when |
|---|---|---|
| **M0** ✅ | Name, licenses, repository, specification v0, first conformance cases | Spec published and suite validated by the reference interpreter |
| **M1** ✅ | C# core: document model, fiber interpreter, control flow, cancellation, reentry policies, CLI | Passes the whole v0 suite |
| **M2** ✅ | Unity adapter + Inspector editor with icons and sentence cards, module system and registry, Tween/Audio/Input/Save modules, guide | A door with a key, no code, in Unity |
| **M3** ✅ | [MCP server](../tools/mcp/) v1: catalog, guide, create/edit, validate, simulate, scaffold | An agent builds a working Event |
| **M4** ✅ | Signals, Variables (global, local, on change), Save, [debugger](../engines/unity/com.helixstudios.strand/CHANGELOG.md) with traces, breakpoints and stepping | Basic samples |
| **M5** ✅ | [Godot adapter](../engines/godot/): runtime, Godot nodes, Tween/Audio/Input/Save, Inspector editor, MCP engine `godot` | Same documents run in Godot: the suite passes inside Godot and the Basics demo plays |
| **M6** ✅ | [Web editor](../tools/editor-web/) and [desktop editor](../tools/editor-desktop/) + [Strand Stage](../engines/stage/) (scene files) + [MonoGame](../engines/monogame/) | Edit and run without Unity or Godot: the Basics scene is edited in the browser or the desktop app and plays in MonoGame (F5 in the desktop app) |
| **M7** ✅ | Modules: [Dialogue](../modules/dialogue/), [Quest](../modules/quest/), [Inventory](../modules/inventory/) | Demo in Unity: The Mushroom Gate |
| **M8** ✅ | [LÖVE port](../engines/love/): [Lua core](../core/lua/) (LuaJIT, Lua 5.1 to 5.4), Strand Stage in Lua, LÖVE player | Passes the suite: 79/79 on every Lua, inside LÖVE too, and the Basics demo plays |
| **M9** ✅ | Module: [Behavior](../modules/behavior/) | AI demo in Unity: The Night Watch |
| **M10** ✅ | Unreal port: [C++ core](../core/cpp/) and the [Unreal plugin](../engines/unreal/) (preview), MCP engine `unreal` | Passes the suite: 79/79 with GCC, Clang and MSVC |
| **M11** ✅ | Open-source gameplay modules: [Character](../modules/character/), [Traversal](../modules/traversal/), [Stats](../modules/stats/), [Shooter](../modules/shooter/), [Melee](../modules/melee/) | Playable demos in Unity: Cloud Climb and Arena Trial |

After M11: the [Camera](../modules/camera/) module (Shot Cameras set up in the Inspector, blends, shake, kick and zoom) with the Camera Tour demo. Next: the same Inspector-first rework for Character, then the other modules.

Future: a web adapter (TypeScript) for visual scripting in web apps.
