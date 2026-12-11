# Strand Stage

The engine-free runtime of Strand **scene files** ([`strand.scene/0`](../../spec/scene-v0.md)): flat
scenes of objects with shapes, colliders, variables and Event documents. It is how Strand runs where
there is no Unity or Godot editor: the [MonoGame player](../monogame/), the
[web editor](../../tools/editor-web/), tests and servers. It draws nothing itself; a host program
draws its objects and gives it input and sound.

- `Strand.Stage/` (netstandard2.1): `StageWorld` (the running scene and its Host), `StageObject`,
  `SceneDocument`, the `stage.*` nodes and the Tween, Input, Audio and Save modules.
- `Strand.Stage.Tests/`: the conformance suite with the `stage` catalog, scenes, objects, modules and
  the Basics demo played frame by frame.
- `catalog/stage.catalog.json`: the catalog snapshot (editors, the MCP server and agents read it).
- `catalog/unity-to-stage.json`: the Unity nodes that get new ids in Stage (`event_port` in the MCP server).
- `demo/basics.scene.json`: the Basics demo, built from the Unity demo's documents by
  [`tools/stage/demo_basics.py`](../../tools/stage/demo_basics.py).

## Use it

```csharp
var world = new StageWorld(input: myInput, audio: myAudio);   // or no devices, for tests
world.LoadSceneFile("levels/level-1.scene.json");
// every frame:
world.Step(deltaTime);
foreach (var obj in world.DrawList()) { /* draw obj.Shape at obj.WorldPosition, obj.WorldSize, obj.WorldRotation, obj.Color, obj.Text */ }
foreach (var message in world.Messages) { /* draw message.Text */ }
```

A host implements `IStageInput` (keys and buttons by binding name, gamepad axes, the pointer in scene
pixels) and `IStageAudio` (play a file, return a voice with a volume). Tests use
`world.Simulated.Add("<Keyboard>/space")` to press bindings.

## Nodes

| Kind | Nodes |
|---|---|
| Triggers | `stage.physics.on-enter@1`, `on-exit@1` (tag), `stage.pointer.on-click@1` |
| Instructions | `stage.object.set-active@1`, `set-visible@1`, `destroy@1`, `spawn@1` (template object), `set-color@1`, `keep-moving@1`; `stage.ui.set-text@1`, `show-message@1`; `stage.event.send-command@1`; `stage.scene.load@1`, `reload@1` |
| Conditions | `stage.object.is-active@1`, `has-tag@1`, `stage.physics.is-touching@1`, `stage.random.chance@1` |
| Signals | `stage.object.position@1`, `name@1`, `stage.random.number@1`, `stage.math.vector@1` |
| Modules | `tween.*` (9), `input.*` (6), `audio.*` (6), `save.*` (5): the same ids and params as in Unity and Godot |

Positions are pixels with y down and angles are degrees, clockwise on screen. Vector params of
the modules use x and y (and z for angles), so 3D documents still load.

Add your own nodes with an `IStageModule` (`AddNodes` and `SetUp`) passed to the `StageWorld`.

## Develop

```bash
dotnet test engines/stage/Strand.Stage.Tests                       # 97 tests
STRAND_UPDATE_SNAPSHOTS=1 dotnet test engines/stage/Strand.Stage.Tests   # after changing nodes
python3 tools/stage/demo_basics.py                                 # after changing the Unity demo documents
```
