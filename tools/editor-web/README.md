# Strand Editor (web)

Edit Strand **scene files** and **Event documents** in the browser, without Unity or Godot. Scenes run
on [Strand Stage](../../engines/stage/) and play in the [MonoGame player](../../engines/monogame/).
The same editor runs as a desktop app with native files and Play (F5):
[Strand Editor for the desktop](../editor-desktop/).

![The Basics scene with the Door's Event](docs/editor-scene.png)

- **Scene files** (`strand.scene/0`, [spec](../../spec/scene-v0.md)): a canvas that draws the objects
  the way the runtime does (layers, children, rotation, scale, fading), the object tree, and an
  inspector for transforms, shapes, colors, text, colliders, tags, local and global variables, Save
  settings and the object's Events.
- **Event documents** (`strand.event/0`): one Event on its own, for **Strand Stage**, **Unity** (with
  the official modules) or **Godot**. Pick the engine in the toolbar; the picker and the checks follow
  its catalog.
- **Sentence cards** like the Unity and Godot Inspectors: *When* (Triggers) and *Do* (Instructions),
  nested lists for If, loops and their Conditions, a field for every param type, **ƒ** to read a value
  from a Signal, notes, on/off and *not*, copy and paste, and a JSON tab.
- **Node picker**: search every node of the catalog by name, module or description; arrows and Enter.
- **Checks as you type**, with the same rules, paths and codes as the C# core (the conformance
  suite's validation cases run against it), plus the scene and Event schemas. The Problems list takes
  you to the object.
- **Files stay on your computer.** Open and save with the browser's file dialogs (in Chrome and Edge,
  Save writes back to the same file; elsewhere it downloads). Drop a file on the window to open it.
  Undo and redo, and a draft kept in the browser so a reload loses nothing.

![The node picker](docs/editor-picker.png)

![An Event document from the Night Watch demo, with the Unity catalog](docs/editor-event.png)

## Use it

The build is one HTML file: open `dist/strand-editor.html` (made by `npm run build`) by double clicking
it. Nothing is installed and nothing leaves the browser.

To build it, Node 20 or later:

```
cd tools/editor-web
npm ci
npm run build        # dist/index.html (for hosting) and dist/strand-editor.html (one file)
npm run dev          # development server with hot reload
```

Play a scene with the MonoGame player, from the repository root:

```
dotnet run --project engines/monogame/Strand.MonoGame.Player -- engines/stage/demo/basics.scene.json
```

## Keys

| Keys | |
|---|---|
| Ctrl+Z, Ctrl+Shift+Z (or Ctrl+Y) | Undo, redo |
| Ctrl+S, Ctrl+Shift+S, Ctrl+O | Save, save as, open |
| Ctrl+D, Delete | Duplicate, delete the selected object |
| Arrows (Shift: 10 px) | Nudge the selected object |
| Drag (Shift: snap to 10 px) | Move an object; drag the background to pan, wheel to zoom |

## How it is built

[Preact](https://preactjs.com) and TypeScript, bundled by [Vite](https://vite.dev). The editor reads
the catalogs from the repository when it is built (`npm run data` writes `src/generated/`, which is
not committed): `engines/stage/catalog/stage.catalog.json`, `engines/unity/catalog/unity.catalog.json`
with `modules/*/*.catalog.json`, and `engines/godot/catalog/godot.catalog.json`. New nodes show up
after the next build.

| Folder | |
|---|---|
| `src/model/` | No UI: catalogs, summaries (`{param}` and `[optional]` templates), validation, scene model and tree edits, undo history, files, the desktop host (`host.ts`) |
| `src/ui/` | The app: toolbar, scene view, hierarchy, inspector, Event cards, picker |
| `tests/` | Model tests (vitest): conformance validation cases, every node of every catalog, the demos |
| `scripts/` | Data generation, the one-file build, the end-to-end check and the screenshots (Playwright) |

```
npm test             # model tests
npm run e2e          # drives the built editor in Chromium, then as the desktop app runs it with a fake host (npx playwright install chromium first)
npm run capture      # the screenshots in docs/
```

Icons: [Lucide](https://lucide.dev) (ISC license).
