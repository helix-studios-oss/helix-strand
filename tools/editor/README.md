# Strand Editor

Edit Strand **scene files** and **Event documents**, and play scenes, in a native desktop app written in
Rust with [egui](https://github.com/emilk/egui). No web view, no Node: one program.

![The Basics scene with the Lamp selected: the world behind, the Hierarchy and the Inspector floating on it, and the Lamp's Event in the drawer](docs/editor-scene.png)

The game's world fills the window and takes the scene's background colour; everything else floats on
it: three pills at the top (the document and its menus, Play, the engine and the checks), the Hierarchy
on the left, the Inspector on the right, and a drawer at the bottom with the Events.

- **Scene files** (`strand.scene/0`, [spec](../../spec/scene-v0.md)): the world draws objects the way
  Strand Stage does (layers, children, rotation, scale, fading); select and drag them (Shift snaps to
  10 px), drag the world to pan, wheel to zoom. The Hierarchy's **Create** menu (+, also in the top bar)
  adds ready-made objects (Empty, Box, Circle, Text, and Player, Wall, Pickup, Zone, Spinner, Mover with
  their colliders, tags and Events; Shift puts them inside the selected object); its foot duplicates,
  reorders, parents and deletes objects. The Inspector edits the scene (size, background, global
  variables) or the selected object in sections: Transform, Look, Collider and tags, Local variables,
  Save, and its Events.
- **Event documents** (`strand.event/0`): one Event on its own, for Strand Stage, Unity (with the official
  modules), Godot or Unreal. Pick the engine in the top bar; the checks follow its catalog.
- **Checks as you type** with the same rules, paths and codes as the C# core
  ([strand-model](../../core/rust/)); the top bar says Valid or how many problems there are, and the
  drawer's Problems tab takes you to the object and its Event.
- **Play** (F5) saves the scene and runs it with the MonoGame player (`strand-play`) or LÖVE, from the
  scene's folder; what the player prints shows in the drawer's Output tab. F5 again stops it.
- **Drafts**: every few seconds the unsaved document is kept in the app's settings; after a crash or a
  forced quit the next start offers to restore it.
- Undo and redo, unsaved changes marked next to the name and asked about on close, files dropped on the
  window open, `strand-editor path/to/scene.json` opens a file.
- **View** has two themes, Night and Day, the grid, inactive and hidden objects, the zoom, and shows or
  hides the Hierarchy, the Inspector and the drawer. Drag the drawer's top edge to make it taller.

![The same window in the Day theme, with the Key selected](docs/editor-day.png)

## Events, read as When and Do

- The drawer shows the selected object's Events in four columns: the list of Events, **When** (Triggers),
  **Do** (Instructions, numbered like 1, 1.1, 2) and the fields of what is selected: a step, or the Event
  itself (name, id, reentry, note and its object References). Each step is one line with its icon, its
  color and its sentence. Loops and branches hold their own Instructions under them, and their Conditions
  show when the step is selected.
- **Add Trigger / Instruction / Condition** opens the type picker: every node of the catalog, grouped by
  module and category, with a pane that says what the node does, how it reads and which fields it has.
  Type to search (each word matches the start of a word in the name, id, module, category or description;
  a name that matches from its start comes first), Up and Down move, Enter adds, Esc closes.
- Every field has a source button: **Constant** (a field that fits the type: numbers, vectors, colors,
  lists, input bindings, objects from the scene's paths), **Variable** (the scene's global and the object's
  local variables, read with `core.variables.get@1`) or **Signal…** (the picker, showing only the Signals
  whose value fits). A Signal shows as a step of its own, with its fields.
- A step turns off with the power button; its More menu (also on right-click) moves, copies, duplicates
  and deletes it, and Paste puts a copied node in any list of the same kind. An Event's More menu also
  opens it as JSON text.

![The type picker: search, groups, and what the chosen Instruction does](docs/editor-picker.png)

## Keys

| Keys | |
|---|---|
| Ctrl+Z, Ctrl+Shift+Z (or Ctrl+Y) | Undo, redo |
| Ctrl+S, Ctrl+Shift+S, Ctrl+O | Save, save as, open |
| Ctrl+D | Duplicate the selected object |
| Delete | Remove the selected step, or else the selected object |
| Esc | Let go of the step, then of the object |
| Arrows (Shift: 10 px) | Nudge the selected object |
| F5 | Save and play the scene, or stop it |

Help > Keys and tips shows the same list in the app.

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

**Releases**: write `release-notes/<version>.md` for the version in `Cargo.toml`, then run the
**editor-release** workflow (Actions, *Run workflow*). It builds the same zip and installer on Windows, tests
the installer, and publishes them as the GitHub release `editor-v<version>` with SHA-256 sums.

## How it is built

| Path | |
|---|---|
| `src/editor.rs` | The state without a window: document, undo history, file, selection, problems, Play |
| `src/app.rs` | The window: the world in the middle and floating panels on it (`egui::Area`), the top bar and its menus, the drawer, keys, dialogs ([rfd](https://github.com/PolyMeilex/rfd) for files), toasts |
| `src/theme.rs` | The look: the Night and Day palettes, how the world takes the scene's color, fonts, sizes and radii |
| `src/ui/` | The world (`scene_view.rs`), Hierarchy, Inspector, the controls they share (`widgets.rs`), Events as steps and their fields (`events.rs`), the type picker (`picker.rs`), Problems and Output (`panels.rs`) |
| `src/files.rs`, `src/player.rs` | Atomic saves; finding and running players |
| `assets/icons/` | [Lucide](https://lucide.dev) icons (ISC license), copied by `scripts/icons.py`: the ones the catalogs and the module registry name, and the editor's own |
| `assets/fonts/` | [Inter](https://rsms.me/inter/) and [JetBrains Mono](https://www.jetbrains.com/lp/mono/), both under the SIL Open Font License 1.1 (the license texts are next to them), compiled into the program |

The document model (formats, catalogs, sentences, validation, tree edits) is the
[strand-model](../../core/rust/) crate; the node catalogs are compiled in, so new nodes show up after the
next build.
