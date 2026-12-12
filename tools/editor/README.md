# Strand Editor

Edit Strand **scene files** and **Event documents**, and play scenes, in a native desktop app written in
Rust with [egui](https://github.com/emilk/egui). No web view, no Node: one program.

![The Basics scene with the Door selected](docs/editor-scene.png)

- **Scene files** (`strand.scene/0`, [spec](../../spec/scene-v0.md)): the canvas draws objects the way
  Strand Stage does (layers, children, rotation, scale, fading); select and drag them (Shift snaps to
  10 px), drag the background to pan, wheel to zoom. The Hierarchy's **Create** menu (+) adds ready-made
  objects (Empty, Box, Circle, Text, and Player, Wall, Pickup, Zone, Spinner, Mover with their colliders,
  tags and Events; Shift puts them inside the selected object); it also duplicates, reorders, parents and
  deletes objects. The Inspector edits the scene (name, size, background, global variables) or the
  selected object in sections: Transform, Look, Collider and tags, Local variables, Save, and its Events.
- **Event documents** (`strand.event/0`): one Event on its own, for Strand Stage, Unity (with the official
  modules), Godot or Unreal. Pick the engine in the toolbar; the checks follow its catalog.
- **Checks as you type** with the same rules, paths and codes as the C# core
  ([strand-model](../../core/rust/)); the Problems panel takes you to the object.
- **Play** (F5) saves the scene and runs it with the MonoGame player (`strand-play`) or LÖVE, from the
  scene's folder; what the player prints shows in Output. F5 again stops it.
- **Drafts**: every few seconds the unsaved document is kept in the app's settings; after a crash or a
  forced quit the next start offers to restore it.
- Undo and redo, unsaved changes marked in the title and asked about on close, files dropped on the
  window open, `strand-editor path/to/scene.json` opens a file. Panels can be moved and docked.

## Events, like Game Creator's Inspector

![A Key's Events: When On start, Do While always, Rotate Self open with its fields](docs/editor-events.jpg)

- An Event is **When** (Triggers) and **Do** (Instructions), plus Settings (id, reentry, note) and its
  object References. Each node is a card with its icon, its color and its sentence; click it to open its
  fields. Loops and branches hold their own lists of Conditions and Instructions inside the card.
- **Add Trigger / Instruction / Condition** opens the type picker: every node of the catalog, grouped by
  module and category, with icons and a description pane. Type to search (each word matches the start of a
  word in the name, id, module, category or description), Up and Down move, Enter adds, Esc closes.
- Every field has a source button: **Constant** (a field that fits the type: numbers, vectors, colors,
  lists, input bindings, objects from the scene's paths), **Variable** (the scene's global and the object's
  local variables, read with `core.variables.get@1`) or **Signal…** (the picker, showing only the Signals
  whose value fits). A Signal shows as a card of its own, with its fields.
- Cards turn off with the power button; the More menu (also on right-click) moves, copies, duplicates and
  deletes; Paste puts a copied node in any list of the same kind. Each Event also has a JSON tab.

## Keys

| Keys | |
|---|---|
| Ctrl+Z, Ctrl+Shift+Z (or Ctrl+Y) | Undo, redo |
| Ctrl+S, Ctrl+Shift+S, Ctrl+O | Save, save as, open |
| Ctrl+D, Delete | Duplicate, delete the selected object |
| Arrows (Shift: 10 px) | Nudge the selected object |
| F5 | Save and play the scene, or stop it |

## Build and run

Rust 1.94 or later:

```
cd tools/editor
cargo run --release                 # or: cargo run -- ../../engines/stage/demo/basics.scene.json
cargo test                          # the editor's state, files, Play, and the UI driven headless (egui_kittest)
```

In debug builds, `STRAND_DEBUG_LAYOUT=1` marks in red the widgets that grew past their room.

On Linux the program needs the usual desktop libraries at run time (X11 or Wayland, `libxkbcommon`, an
OpenGL driver).

Play looks for players in this order: `STRAND_PLAY` (strand-play) and `STRAND_LOVE` + `STRAND_LOVE_GAME`
(LÖVE and strand.love), then `players/monogame` and `players/love` next to the program, then (debug builds)
the repository's own builds, then `PATH`. `python3 scripts/players.py --rid win-x64` puts the players in
`players/` for a release. CI's Windows job builds `strand-editor-<version>-win-x64.zip` (portable) and
`strand-editor-<version>-win-x64-setup.exe` ([installer/strand-editor.nsi](installer/strand-editor.nsi), NSIS:
per-user, no admin rights, Start menu entries for the editor and the Basics demo, optional desktop shortcut,
uninstaller in Apps), with the players and the Basics demo, and installs and uninstalls it silently as a
test. The builds are not signed yet, so SmartScreen may warn.

## How it is built

| Path | |
|---|---|
| `src/editor.rs` | The state without a window: document, undo history, file, selection, problems, Play |
| `src/app.rs` | The window: toolbar, dockable panels ([egui_dock](https://github.com/Adanos020/egui_dock)), keys, dialogs ([rfd](https://github.com/PolyMeilex/rfd)), status bar |
| `src/ui/` | Scene canvas, Hierarchy, Inspector (sections and fields in `widgets.rs`), Event cards (`events.rs`), the type picker (`picker.rs`), Problems and Output |
| `src/files.rs`, `src/player.rs` | Atomic saves; finding and running players |
| `assets/icons/` | [Lucide](https://lucide.dev) icons (ISC license), copied by `scripts/icons.py`: the ones the catalogs and the module registry name, and the editor's own |

The document model (formats, catalogs, sentences, validation, tree edits) is the
[strand-model](../../core/rust/) crate; the node catalogs are compiled in, so new nodes show up after the
next build.
