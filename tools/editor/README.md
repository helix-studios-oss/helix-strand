# Strand Editor

Edit Strand **scene files** and **Event documents**, and play scenes, in a native desktop app written in
Rust with [egui](https://github.com/emilk/egui). No web view, no Node: one program.

![The Basics scene with the Door selected](docs/editor-scene.png)

- **Scene files** (`strand.scene/0`, [spec](../../spec/scene-v0.md)): the canvas draws objects the way
  Strand Stage does (layers, children, rotation, scale, fading); select and drag them (Shift snaps to
  10 px), drag the background to pan, wheel to zoom. The Hierarchy adds, duplicates, reorders, parents and
  deletes objects. The Inspector edits the scene (name, size, background, global variables) or the
  selected object in sections: Transform, Look, Collider and tags, Local variables, Save, and its Events.
- **Event documents** (`strand.event/0`): one Event on its own, for Strand Stage, Unity (with the official
  modules), Godot or Unreal. Pick the engine in the toolbar; the checks follow its catalog.
- **Checks as you type** with the same rules, paths and codes as the C# core
  ([strand-model](../../core/rust/)); the Problems panel takes you to the object.
- **Play** (F5) saves the scene and runs it with the MonoGame player (`strand-play`) or LÖVE, from the
  scene's folder; what the player prints shows in Output. F5 again stops it.
- Undo and redo, unsaved changes marked in the title and asked about on close, files dropped on the
  window open, `strand-editor path/to/scene.json` opens a file. Panels can be moved and docked.

Editing Event cards (Triggers, Instructions, Conditions with type pickers, constant-or-variable values)
is the next milestone; until then the cards show as sentences, and the [web editor](../editor-web/) edits
them.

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

On Linux the program needs the usual desktop libraries at run time (X11 or Wayland, `libxkbcommon`, an
OpenGL driver).

Play looks for players in this order: `STRAND_PLAY` (strand-play) and `STRAND_LOVE` + `STRAND_LOVE_GAME`
(LÖVE and strand.love), then `players/monogame` and `players/love` next to the program, then (debug builds)
the repository's own builds, then `PATH`. `python3 scripts/players.py --rid win-x64` puts the players in
`players/` for a release; CI's Windows job zips `strand-editor.exe` with them.

## How it is built

| Path | |
|---|---|
| `src/editor.rs` | The state without a window: document, undo history, file, selection, problems, Play |
| `src/app.rs` | The window: toolbar, dockable panels ([egui_dock](https://github.com/Adanos020/egui_dock)), keys, dialogs ([rfd](https://github.com/PolyMeilex/rfd)), status bar |
| `src/ui/` | Scene canvas, Hierarchy, Inspector (sections and fields in `widgets.rs`), Event cards, Problems and Output |
| `src/files.rs`, `src/player.rs` | Atomic saves; finding and running players |
| `assets/icons/` | [Lucide](https://lucide.dev) icons (ISC license), copied by `scripts/icons.py`: the ones the catalogs and the module registry name, and the editor's own |

The document model (formats, catalogs, sentences, validation, tree edits) is the
[strand-model](../../core/rust/) crate; the node catalogs are compiled in, so new nodes show up after the
next build.
