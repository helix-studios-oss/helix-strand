# Changelog

## [0.2.0-preview.1] - 2026-12-12

Characters are now set up in the Inspector, in slots, like Game Creator. Needs Strand 0.7.

- **Strand Character** has five slots, each a type picked from a searchable list with its own
  settings: **Player** (Directional, Tank, Point & Click, Follow Pointer), **Motion** (speeds, jump,
  gravity and body, every number a constant or a variable), **Driver** (Character Controller or
  NavMesh Agent), **Rotation** (where it moves, the camera, a target, the pointer, tank) and
  **Animation** (Animator parameters). Below them: **IK** (look at, feet on the ground),
  **Footsteps** (sounds by surface tag) and **Ragdoll** (with a Build button for humanoids).
- Strand Character has its own icon.
- A scene with characters and no Strand Event works: Strand Character starts Strand by itself.
- **Animator Parameters** writes each parameter in the type the controller gives it (on the ground and
  crouching as 1 or 0 for float parameters), has a **Stand** parameter (the opposite of Crouching) and
  can count Vertical Speed like Move X and Move Z (Vertical Relative), so controllers built around
  -1 to 1 floats work without changes.
- **Motion Controller** can ease its moves like Game Creator's player: **Smooth** speeds (fast at
  first, gentle near the target, round turns), **Turn Smoothing** (seconds to ease in and out of a
  turn), **Face Velocity** (turn toward where it actually goes), and for jumps **Variable Height**
  (off: every jump goes the full height) and a **Cooldown** between jumps. The defaults keep 0.1's feel.
- **IK: Lean** bends a humanoid's back with its momentum: forward when it speeds up, back when it
  slows down and into the side of a turn, bone by bone.
- Animator Parameters follow exponentially over **Damping** seconds (the same at any frame rate), with
  their own **State Damping** for on-the-ground, crouching and standing floats, and an **Air Jump**
  trigger for double jumps.
- New nodes: Start ragdoll, Recover from ragdoll, Is ragdoll. Walk to follows the NavMesh with the
  NavMesh Agent driver.
- **GameObject > Strand > Character** makes a Player, a Point & Click player or a non-player
  character, ready to move.
- *Player Controlled* is now *Is Player* (scenes keep the value). The old per-character input and
  Movement fields are gone: characters made with 0.1 come back with the default inputs and speeds,
  so set them again in the Player and Motion slots if you changed them.

## [0.1.0-preview.1] - 2026-12-11

First preview. Player and scripted characters (walk, run, jump, crouch, dash), a follow camera, and
Triggers for jumps, landings and footsteps. See the [README](README.md).
