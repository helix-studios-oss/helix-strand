# Strand Editor (desktop)

The [Strand web editor](../editor-web/) in a native window, built with [Tauri 2](https://tauri.app)
(Rust). Same interface, plus what a browser can't do:

- **Native files.** Open and Save use the system dialogs and write straight to the file's path
  (atomically: a failed save never leaves half a file). Drop a file on the window to open it, or start
  the app with a file: `strand-editor path/to/scene.json` ("Open with" works too).
- **Play (F5).** Saves the scene and runs it with a Strand Stage player: **MonoGame** (`strand-play`)
  or **LÖVE** (Strand for LÖVE). The game runs from the scene's folder, so relative asset paths work.
  What it prints shows in **Output**; F5 again, Stop, or closing the editor ends it.
- **No lost work.** Closing with unsaved changes asks first, and a draft is kept between runs.

![Play: the Basics scene running in strand-play from the editor](docs/desktop-play.png)

## Install (Windows)

The CI's `desktop (windows)` job builds, for every push:

- `Strand Editor_0.1.0-preview.1_x64-setup.exe`: installs for the current user, no admin rights.
- `strand-editor-0.1.0-preview.1-win-x64-portable.zip`: unzip anywhere and run `strand-editor.exe`.

Both carry the players: strand-play published self-contained (no .NET install needed) and LÖVE 11.5
with `strand.love`. They need the WebView2 runtime, which Windows 10 and 11 already have (the
installer gets it if it is missing). The builds are not signed yet, so SmartScreen may warn the first
time ("More info", then "Run anyway").

## Players

Play looks for each player in this order:

| | MonoGame | LÖVE |
|---|---|---|
| 1. Environment variable | `STRAND_PLAY` (strand-play's path) | `STRAND_LOVE` (love's path) and `STRAND_LOVE_GAME` (`strand.love` or `engines/love`) |
| 2. Bundled with the app | `players/monogame/strand-play` | `players/love/lovec.exe` and `players/love/strand.love` |
| 3. A debug build run from a clone | `engines/monogame/Strand.MonoGame.Player/bin/*/net8.0/` | `engines/love` |
| 4. `PATH` | `strand-play` (`dotnet tool install -g Strand.MonoGame.Player`) | `lovec`, `love`; on Windows also `Program Files\LOVE` |

The player menu next to Play says which ones were found, and why not.

## Build

Rust 1.94 or later, Node 20 or later. On Linux, the WebKitGTK libraries:
`sudo apt install libwebkit2gtk-4.1-dev libsoup-3.0-dev libjavascriptcoregtk-4.1-dev librsvg2-dev libxdo-dev`.

```
cd tools/editor-web && npm ci && npm run build && cd -   # the interface (editor-web/dist)
cd tools/editor-desktop
cargo run -- ../../engines/stage/demo/basics.scene.json  # debug build; Play uses the repository's players
cargo test                                               # files and players (13 tests)
```

A bundle with the players, as the CI makes it (.NET 8 SDK or later for strand-play):

```
python3 scripts/players.py --rid win-x64                 # players/: strand-play self-contained, LÖVE 11.5 + strand.love
npx @tauri-apps/cli@2.13.0 build --bundles nsis --config tauri.players.json
```

`scripts/smoke.sh` drives the debug build on Linux under Xvfb (open from the command line, F5 plays
with strand-play, F5 stops, an edit marks the title, closing asks first). `scripts/icons.py` makes
`icons/` from `branding/strand-mark.svg`.

## How it is built

The app embeds `tools/editor-web/dist` and sets `withGlobalTauri`, so the web code reaches the Rust side
through `window.__TAURI__` without a JavaScript dependency. `editor-web/src/model/host.ts` is the
editor's side: in a browser there is no host and nothing changes. Its end-to-end check
(`editor-web/scripts/e2e-desktop.mjs`) runs the editor against a fake host in Chromium.

| File | |
|---|---|
| `src/main.rs` | Window, commands (`open_document`, `save_document`, `startup_document`, `document_state`, `players`, `play_scene`, `stop_scene`), the unsaved-changes dialog |
| `src/files.rs` | Reading and atomic writing of documents |
| `src/player.rs` | Finding the players, running one at a time, its output and exit as `strand-player` events |
| `tauri.conf.json` | Window, content security policy, NSIS bundle; `tauri.players.json` adds `players/` to the resources |
| `capabilities/default.json` | `core:default` only: the app's own commands do the file work |

Strand Editor is dual licensed MIT or Apache-2.0, by Helix Studios. The bundled players' licenses are
in `players/NOTICE.txt`.
