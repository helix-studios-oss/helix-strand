# Strand for MonoGame

Plays Strand scene files ([`strand.scene/0`](../../spec/scene-v0.md)) with
[MonoGame](https://monogame.net/) 3.8.6 (DesktopGL: Windows, macOS, Linux). The scenes run on
[Strand Stage](../stage/); this package draws them, reads the keyboard, mouse and gamepad and plays
sounds. No content pipeline: sprites are PNG files and sounds WAV files next to the scene.

![The Basics demo in the MonoGame player](docs/basics-start.png)

- `Strand.MonoGame/` (net8.0): `StageGame` (a Game that plays a scene), `StageRenderer` (draws a
  `StageWorld` with a SpriteBatch, scaled to any window), `MonoGameInput`, `MonoGameAudio` and the
  built-in font.
- `Strand.MonoGame.Player/`: `strand-play`, the player.

Make scenes with the [web editor](../../tools/editor-web/), by hand, or with an agent through the
[MCP server](../../tools/mcp/) (`scene_validate`, engine `stage`).

## Play a scene

```bash
dotnet run --project engines/monogame/Strand.MonoGame.Player -- engines/stage/demo/basics.scene.json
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

On a machine without a screen, run it under `xvfb-run`.

## In your own MonoGame game

Reference `Strand.MonoGame` and either run a `StageGame`, or keep your Game and use the parts:

```csharp
var input = new MonoGameInput();
var audio = new MonoGameAudio();
var world = new StageWorld(input: input, audio: audio);
world.LoadSceneFile("Content/level-1.scene.json");
var renderer = new StageRenderer(GraphicsDevice);

// Update
input.Update(p => StageRenderer.ToScene(p, GraphicsDevice.Viewport.Bounds, world.Scene!.Size));
world.Step(gameTime.ElapsedGameTime.TotalSeconds);

// Draw
renderer.Draw(spriteBatch, world, GraphicsDevice.Viewport.Bounds);
```

Your code can read and change objects (`world.Find("Player")`), variables (`world.Host.Variables`)
and send commands to Events (`obj.Events[0].Instance.SendCommand("open")`). Add nodes of your own
with an `IStageModule` passed to the `StageWorld`.

## What it draws

| Shape | |
|---|---|
| `rect` | A filled rectangle of the object's size and color. |
| `ellipse` | A filled ellipse. |
| `sprite` | A PNG tinted by the color, stretched to the size (or at its own size times the scale when the size is 0). |
| `none` | Nothing but its text. |

Text is drawn centered on the object, wrapped to its width, with DejaVu Sans (Latin-1 characters
included). Messages of Show message stack at the bottom of the screen.

## Develop

```bash
dotnet build engines/monogame/Strand.MonoGame.Player
python3 tools/monogame/make-font.py          # only to change the font atlas
xvfb-run -a dotnet engines/monogame/Strand.MonoGame.Player/bin/Debug/net8.0/strand-play.dll \
  engines/stage/demo/basics.scene.json --fixed --mute --frames 40 --capture engines/monogame/docs/basics-start.png
```

The font atlas is rendered from DejaVu Sans (Bitstream Vera license, see
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)).
