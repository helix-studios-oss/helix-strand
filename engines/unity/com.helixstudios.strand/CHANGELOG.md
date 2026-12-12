# Changelog

## [0.7.0-preview.1] - 2026-12-12

Pieces for modules that are set up in the Inspector, like Game Creator: the Camera and Character
modules use them, and so will the others.

### Inspector kit
- `[StrandType]` and `[StrandSection]`: classes picked for a `[SerializeReference]` field from a
  searchable list with icons and descriptions, and foldout sections with an icon and an on/off
  checkbox. `StrandInspector` draws them (`TypePicker`, `Description`, `Fields`, `Section`).
- `StrandNumber`: a number that is a constant or reads a global or local variable every time.
- `StrandTarget` (None, Player, Self or an object) and `StrandPlayer`, which finds the player (the
  Character module tells it who that is; else the object tagged Player).
- Input module: `[StrandInput]` shows a string field as an input binding with a menu of keys,
  buttons, sticks and the project's Input Actions.
- Module authoring guide: a section on Inspector-first components.

### Core
- The node hooks (`Enter`, `Tick`, `ChildEnded`, `Cancel`, `Check`, `Get`) are `protected` instead of
  `protected internal`, so the core can compile into the same assembly as an engine (Godot does).
  Nodes in other assemblies, which already override them as `protected`, need no change.

### Modules window
- Registry entries can list `dependencies` (module id → minimum version). Install adds the missing
  ones from the same index in the same Package Manager request, and the button says which
  ("Install (also Character)").
- The bundled index lists **Character**, **Traversal**, **Stats**, **Shooter** and **Melee** as available (M11),
  and **Camera**.

### Fixed
- The Strand Runner and the Audio module's voices were made with `HideFlags.DontSave`, which in the
  Editor keeps them alive after Play mode. Every Play session left a runner whose Host kept ticking
  the old runs, so a demo could show another demo's messages. They are normal `DontDestroyOnLoad`
  objects now, and entering Play mode removes the ones earlier versions left behind.

## [0.6.0-preview.1] - 2026-12-11

The Behavior module, and two hooks it needs from Strand.

### New official module
- **Behavior** (`com.helixstudios.strand.behavior`): agents with states, sight and hearing,
  movement (NavMesh Agent, Character Controller, Rigidbody or transform), patrol routes and scored
  decisions, 29 nodes. Leaving a state stops the runs it started, so each state is just the Events
  that listen to it. Strand Agent and Strand Route components.
- Demo **The Night Watch** (Tools > Strand > Demos, Modules level): sneak past a guard that
  patrols, hears your whistle, chases you and searches where it lost you.

### For module authors
- `Host.Ticked` is raised once per tick after the on-tick Triggers (spec execution §2 step 5), for
  per-frame module work such as senses and timers.
- `InstructionContext.ChildOk` gives a parent Instruction the ok of the last node of the child list
  that just ended.

## [0.5.0-preview.1] - 2026-12-10

Official modules: Inventory, Quests and Dialogue, each in its own package, and what modules need
from Strand to build on it.

### New official modules (install from Tools > Strand > Modules, tab Registry, or by git URL)
- **Inventory** (`com.helixstudios.strand.inventory`): item assets, bags on any object, an
  inventory window, 20 nodes. Bags are saved with Save State.
- **Quests** (`com.helixstudios.strand.quest`): quest assets with tasks, an on-screen tracker with
  banners, a journal, 18 nodes. Progress is saved with the game.
- **Dialogue** (`com.helixstudios.strand.dialogue`): Say, Narrate, Choice and Option, speakers with
  names, colors and portraits, a dialogue box with typing, 9 nodes.
- A demo that uses the three: **The Mushroom Gate** (Tools > Strand > Demos, Modules level).

### For module authors
- Modules can set up each Host when Play starts (`IStrandHostSetup`), keep per-Host services
  (`Host.Service<T>`), resolve object references (`Host.ResolveObject`) and run one node of a list
  (`Step.PushOne`, spec execution §5.1).
- The Save module saves module data: `StrandSaveSystem.RegisterObjectPart` (inside each Save State)
  and `RegisterGlobalPart`.
- `StrandUI` builds simple runtime UI (canvas, panels, text, buttons) in Strand's colors.
- `StrandDemos.Register`, `DemoBuilder`, `DemoData.LoadAt` and `DemoAudio` let a module add its own
  demo to the Guide's Demos page. `StrandResourceAssets` helps with assets kept in Resources folders.

### Changes
- **Move with input** moves objects that have a Character Controller with collisions, so walls stop
  them.
- Loading a save syncs physics afterwards, so a Character Controller keeps the loaded position.
- The Guide's Demos page lists module demos with a "Modules" level.

## [0.4.0-preview.1] - 2026-12-10

Debugging: see what every Event did, pause before a step and go step by step.

### Debugger window (Tools > Strand > Debugger, or the bug button on a Strand Event)
- A timeline of every run while playing: runs starting and ending (with their Target), each step
  with ✓ or ✗, each Condition with true or false, logs, ignored or queued Triggers, and errors with
  the step where they happened. Each step reads as its Inspector sentence.
- An Events list with run and error counts (click to filter, double-click to select the object),
  live global and local variables, search, "Selection only", "Every step", Clear and Save.
- **Pause on error** pauses the game when a run fails.
- The last Play session's recording is saved to `Library/Strand/trace.json` (format
  `strand.trace/0`). The MCP server's new `trace_read` tool reads it.

### Breakpoints and stepping
- A card's ⋮ menu has **Add breakpoint** (Instructions): a red dot, stored in the document's
  `breakpoint` field, so it works on every copy of a prefab. Added while playing, it applies at once.
- When a run reaches it, the run is held before that step and the Editor pauses; the card turns
  orange. **Continue** (or Unity's Pause button), **Step** (pause before the next step of the same
  run) and **Stop run** are in the Debugger.

### Inspector while playing
- Each card shows its last result: ✓, ✗ (false), true/false for Conditions, skipped, canceled or
  error (hover for the reason). Marks of earlier runs are faded.
- The status chip says when the Event is paused or its last run failed.

### Errors
- A run that stops with an error (an undefined variable, a loop without a wait…) is now reported
  in the Console with the object, the Event, the step and the reason. Before, it stopped silently.

### Core
- `Host.BreakHandler`, `Run.HeldAt`, `Run.Resume()`, `Host.TraceAllEvents` with
  `EventInstance.Traced`, `Host.TraceConditions` (trace kind `check`), `Host.RunFailed`,
  `Run.ErrorAt` and `Run.ErrorMessage`, `CompiledEvent.PathOf`. Conformance traces are unchanged.

## [0.3.1-preview.1] - 2026-12-10

- Install from GitHub: Package Manager > **+** > **Add package from git URL** >
  `https://github.com/helix-studios-oss/helix-strand.git?path=/engines/unity/com.helixstudios.strand`.
- On every script reload the Editor writes the project's node catalog (Strand and every module) to
  `Library/Strand/catalog.json`. The Strand MCP server (`tools/mcp`) reads it with `--unity-project`.
- All demos live in `Assets/Strand Demos`: the scenes together in `Scenes` (`1 Basics`,
  `2 Intermediate - Trivia Rush`, `3 Advanced - Nebula Run`) and each demo's audio, materials,
  prefabs and Global Variables in `1 Basics`, `2 Intermediate` and `3 Advanced`. Opening a demo
  moves files made by earlier previews (including `Assets/Strand Demo`) into this layout, keeping
  their GUIDs; nothing is deleted.

## [0.3.0-preview.1] - 2026-12-10

An interactive Guide inside Unity and two new demo games.

### Guide window (Tools > Strand > Guide)
- A page for every node (86): what it is for, when to use it, when not to, how it reads in the
  Inspector, its settings, examples and tips, and which demo objects use it.
- Every node page has at least one example Event in context (deprecated nodes point to their
  replacement). Examples show as Inspector sentences; **Add to the selected object** adds them as a
  Strand Event, **Copy JSON** copies the document.
- Tools > Strand > Help > Check Guide Pages and Demos validates guide pages and examples, for module
  authors too.
- 17 concepts, 12 recipes, a glossary of 35 terms (Tools > Strand > Glossary) and 4 lessons whose
  steps check themselves (select an object, add an Event, press Play…).
- English and Spanish, switchable in the toolbar. Back, forward, home and search.
- A **?** on every card, section and Variables, Save State and module card, and in each row of the
  node picker, opens the matching page.
- Modules add pages with `strand-guide.json` (`strand.guide/0`, schema in `spec/schema`); the
  example Lights module has them. See module-authoring.md §10.

### Demos (Tools > Strand > Demos)
- **Basics: Door and Key**, the previous demo.
- **Intermediate: Trivia Rush**: an original five-round quiz with UI buttons, keys 1 to 4, a timer
  bar, score, feedback colors and a saved best score. Questions are objects that answer a command.
- **Advanced: Nebula Run**: a vertical space shooter with scrolling stars, three enemy types,
  lasers, explosions, a double-laser power-up, lives, levels and a saved high score. Bullets and
  enemies are prefabs with their own Events.
- Demo Events are data files (`Editor/Demos/Data/*.json`, `strand.demo/0`) checked by the tests.

### Nodes
- Unity: **On click** (UI Button), **Reload scene**, **Keep moving**, **Chance**, **Random number**,
  **Vector**. *Send command* can include children. *Set color* works on UI Graphics.
- Input: **Move with input** (XY or XZ, optional keep-on-screen). Bindings accept alternatives
  separated by `|` (`<Keyboard>/1|<Keyboard>/numpad1`).
- Tween: *Move by* adds its offset step by step, so it combines with other movement.
- Object fields have a **By name** mode (a scene path).

### Other
- Markdown guides and Quick Start moved to Tools > Strand > Help.
- Built-in modules are version 0.3.0.

## [0.2.0-preview.1] - 2026-12-10

A redesign of the editor around icons, sentences and modules.

### Inspector
- Every node has an icon and reads as a sentence ("Move Self by (0, 3, 0) in 1 s and wait"). Cards are one line, collapsed by default, with chips for NOT, OFF (disabled) and OLD (deprecated).
- New header with the Strand mark, status and the "If it fires while running" choice; sections with counts; full-width "Add…" bars with Paste and Expand/Collapse all.
- New node picker: icons, groups by module and category, recent nodes, keyboard navigation.
- Special fields: variable names with suggestions, tags, scenes, multiline text, audio clips, prefabs, input bindings and an ease picker with curve previews.
- 116 icons from Lucide (ISC), see Third Party Notices.

### Modules
- Module system: each module has a `strand-module.json` manifest (`strand.module/0`).
- Tools > Strand > Modules: Installed tab (nodes and docs per module) and Registry tab (an index in `strand.registry/0`, install with the Package Manager, private registry URLs, `minStrand` check).
- Built-in modules: **Tween** (move, rotate, scale, color, fade, 25 eases), **Audio** (sounds and music by channel, volumes, fades), **Input** (one binding field for keyboard, mouse, gamepad and Input Actions) and **Save & Load** (slots, Save State component, On game loaded).
- Module icons can live in the module's `Editor/StrandIcons` folder.

### Runtime
- Variables: **Local Variables** component and **Global Variables** asset (in a Resources folder) with live values in Play mode. Local variables belong to the GameObject, shared by all its Events.
- New core Trigger **On variable change** (`core.variables.on-change@1`), with `previous` and `value`.
- New Unity nodes: On collision, Destroy, Spawn, Load scene, Set text (UI Text, TextMeshPro, Text Mesh) and Send command (runs On command on another object's Events).
- Deprecated, still working: On key down, Is key held, Move by and Rotate by from 0.1. Use the Input and Tween modules.

### Documentation
- Guide "What to use and when" (English and Spanish) with nine recipes.
- New Quick Start, module guides, the Module Registry (English and Spanish) and Writing Modules.
- Demo scene: save and load (F5/F9), sounds, a floating key and a lamp that reacts to `hasKey`.

### Checked in Unity 6.7 (6000.7.0f1)
- Every MonoBehaviour and ScriptableObject now has its own file (Global Variables, Local Variables, Save State); a test keeps it that way, since Unity can't find a component whose file has another name.
- More static fields carry `NoAutoStaticsCleanup`, so the 6.7 statics analyzer stays quiet.
- No more NullReferenceException in the Console when the selection changes away from a Strand Event or a Variables asset.
- The Modules window opens at a size that fits its cards, and a long Registry list no longer squeezes the header. Same fix for the node picker.

## [0.1.0-preview.2] - 2026-12-10

Fixes found by running the MVP in Unity 6.7 (6000.7.0f1) with Fast Enter Play Mode.

- Fixed a compile error on Unity 6.7: the Inspector no longer uses `Object.GetInstanceID()`.
- Static fields carry `NoAutoStaticsCleanup` on Unity 6.7 and newer, so the statics analyzer reports nothing. State still resets between Play sessions without a domain reload.
- In the Editor, node providers are found through `TypeCache` instead of scanning `AppDomain` assemblies.
- Inspector: the reentry setting is labelled "If already running" so it fits, and an Else's list is captioned "Do".

## [0.1.0-preview.1] - 2026-12-10

First MVP.

- Strand core (spec v0) with the `core` node catalog.
- Strand Event component, edited in a custom Inspector with Triggers, Instructions, Conditions and Signals.
- Unity nodes: key and physics Triggers; move, rotate, set active, set color and show message Instructions; key, active and tag Conditions; position and name Signals.
- Demo scene builder and tutorials (English and Spanish).
- The conformance suite runs in the Unity Test Runner.
