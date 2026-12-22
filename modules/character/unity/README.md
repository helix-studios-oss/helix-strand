# Strand Character

Player and scripted characters, set up in the Inspector and driven by Strand Events: walk, run, jump, crouch, dash, ragdoll, a follow camera. An official [Strand](../../../README.md) module by Helix Studios.

## Install (Unity)

Strand 0.7.0-preview.1 or newer must be installed first. Then, in **Window > Package Manager > + > Install
package from git URL**:

```
https://github.com/helix-studios-oss/helix-strand.git?path=/modules/character/unity
```

Or open **Tools > Strand > Modules**, tab **Registry**, and install it from there.

## What it adds

- **Strand Character**: add it to a GameObject (or use **GameObject > Strand > Character**) and the
  player moves it with WASD or the left stick, relative to the camera; Shift runs, Space jumps, C
  crouches. Jumps have coyote time, a jump buffer, short hops on a tap and optional air jumps. It
  rides moving platforms. Everything is set up in its Inspector, in slots where you pick a type
  from a searchable list:
  - **Player**: Directional, Tank, Point & Click or Follow Pointer, each with its own inputs.
  - **Motion**: speeds, jump, gravity and body size; every number can be a constant or read a
    Strand variable.
  - **Driver**: Character Controller, or NavMesh Agent (characters walk around walls).
  - **Rotation**: where it moves, where the camera looks, toward a target, toward the pointer, or tank.
  - **Animation**: the Animator parameters it writes (speed, direction, grounded, jump, land...).
  - Sections for **IK** (look at, feet on the ground, lean with momentum), **Footsteps** (sounds by surface) and
    **Ragdoll** (built from a humanoid with one button).
- **Strand Follow Camera**: a third-person camera that follows, orbits with the right mouse button
  or the right stick, and moves in when a wall is in the way.
- Instructions: Jump, Dash, Launch, Push, Teleport, Walk to, Crouch, Start ragdoll, Recover from
  ragdoll, Set player control, Set speeds, Set jump, Set gravity. Conditions and Signals: Is on the
  ground, Is crouching, Is running, Is moving, Is falling, Is ragdoll, Speed, Velocity.
- Triggers on the character's own Events: When it jumps, When it lands (with the height of the
  fall), When it leaves the ground, When it takes a step.
- Props and clothes: Attach prop (a prefab on a bone), Remove prop, Wear clothes (a skinned mesh
  bound to the character's bones), Take off clothes. Targets: Set target, Clear target, Current
  target, Has target, When the target changes. Make invulnerable, Set busy and Is busy.
- Module demos: **Tools > Strand > Demos > Modules > Character** (every move on a treadmill) and
  **Modules > Core** (Strand's everyday tools: lists, finding, physics, pooling, props, lock-on,
  bound UI and the console).

Every node has a page in the Strand Guide (**Tools > Strand > Guide**). Start with `character.action.jump@1`, `character.event.on-land@1`, `character.action.walk-to@1`.

> Behavior agents move with their own Character Controller: give them a Strand Character only if
> they should be moved by this module (Walk to) instead.

## Spec

The rules every engine follows and the node list: [`spec/character-v0.md`](../spec/character-v0.md). The portable
C# logic is in [`core/`](../core/); `Runtime/Core` in this package is a copy made by
`tools/unity/sync-modules.py`.

## License

MIT or Apache-2.0, at your option.
