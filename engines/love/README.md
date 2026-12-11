# Strand for LÖVE

Plays Strand scene files ([`strand.scene/0`](../../spec/scene-v0.md)) with
[LÖVE](https://love2d.org/) 11.5. The Events run on the [Lua core](../../core/lua/), which passes
the conformance suite; the scenes run on a Lua port of [Strand Stage](../stage/) with the same 48
nodes (22 `stage.*` nodes plus Tween, Input, Audio and Save, with the ids of the Unity modules). This folder is a
complete LÖVE game: it draws the scene, reads the keyboard, mouse and gamepad and plays sounds.

![The Basics demo in LÖVE](docs/basics-start.png)

| Folder | |
|---|---|
| `strand/` | The Lua core (a copy of `core/lua/strand`, kept in step by `tools/lua/sync.py`) |
| `strand_stage/` | Strand Stage for Lua: scenes, objects, the world, the stage nodes and the four modules. Engine-free |
| `strand_love/` | LÖVE parts: `Player`, `Renderer`, `Input`, `Audio`, `Files` |
| `demo/` | The Basics demo (a copy of `engines/stage/demo`) |
| `tests/` | The Stage tests (a port of the C# ones) |

Make scenes with the [web editor](../../tools/editor-web/), by hand, or with an agent through the
[MCP server](../../tools/mcp/) (`scene_validate`, engine `stage`: LÖVE uses the same catalog).

## Play a scene

```bash
love engines/love                                 # the Basics demo
love engines/love path/to/level.scene.json        # any scene file
```

In the Basics demo: K picks up the key, Space opens the door, F5 saves and F9 loads.

| Option | |
|---|---|
| `--size 1280x720` | Window size. The scene keeps its aspect ratio (black bars fill the rest). |
| `--frames N` | Quit after N frames. |
| `--capture file.png` | Save a screenshot after the last frame, or at `--capture-frame N`. |
| `--press k@60[:4]` | Hold a key (binding name) from frame 60 for 4 frames. Repeatable. |
| `--fixed` | Frames of exactly 1/60 s, for repeatable runs. |
| `--mute` | No sound. |
| `--strict` | Exit with code 1 when an error was logged (for CI). |
| `--test` | Run the tests inside LÖVE and quit. |

On a machine without a screen, run it under `xvfb-run`. Saves go to LÖVE's save folder
(`strand-love/saves/slot-N.json`). Sounds are WAV or OGG files and sprites PNG files next to the
scene; text uses LÖVE's default font.

To ship a game, zip this folder into a `.love` file (or fuse it with LÖVE as usual) with your
scenes inside it, and point `DEMO` in `main.lua` at your first scene.

## In your own LÖVE game

Copy `strand/`, `strand_stage/` and `strand_love/` into your game, then either use the `Player`:

```lua
local Player = require("strand_love.player")
local player

function love.load()
  player = Player.new({ scene = "scenes/level-1.scene.json" })
  player:load()
end
function love.update(dt) player:update(dt) end
function love.draw() player:draw() end
```

or keep your own loop and use the parts:

```lua
local World = require("strand_stage.world")
local Strand = require("strand_love")

local input = Strand.Input.new()
local world = World.new({ input = input, audio = Strand.Audio.new(), files = Strand.Files,
  saveStore = Strand.Files.saveStore(), cwd = "" })
world:loadSceneFile("scenes/level-1.scene.json")
local renderer = Strand.Renderer.new()

-- love.update
local w, h = love.graphics.getDimensions()
input.update(function(x, y) return Strand.Renderer.toScene(x, y, w, h, world.scene.size.x, world.scene.size.y) end)
world:step(dt)

-- love.draw
renderer:draw(world, 0, 0, love.graphics.getDimensions())
```

Your code can read and change objects (`world:find("Player")`), variables
(`world.host.variables`) and send commands to Events (`world.host:sendCommand("open")`). Add nodes
of your own with a module passed in `World.new({ modules = { mine } })`: a table with
`addNodes(catalog)` and, optionally, `setUp(world)`.

## Test

```bash
luajit engines/love/tests/run.lua          # without LÖVE (also lua5.1 to lua5.4)
xvfb-run -a love engines/love --test       # inside LÖVE
xvfb-run -a love engines/love --fixed --mute --strict --frames 40 --capture engines/love/docs/basics-start.png
python3 tools/lua/sync.py --check          # catalogs and copies are up to date
```

The tests check that the Lua catalog export equals the C# Stage catalog snapshot byte for byte,
run the conformance suite with the Stage catalog, and play scenes, modules and the Basics demo.
