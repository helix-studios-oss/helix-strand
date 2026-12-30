# Changelog

## [0.2.0-preview.1] - 2026-12-30

Parkour. Needs Strand 0.8 and Strand Character 0.3.

- A new demo, a course with every move, and its guided tour. The Cloud Climb game is gone.
- **Strand Parkour**, next to a Strand Character, set up in the Inspector in sections: **Moves** (which
  of them it does, and sprint vaults and slides by itself), **Sizes**, **Timing**, **Animation** (an
  Animator state per move) and **Probes** (layers; the Scene view draws what they see). The jump button
  **vaults** low thin obstacles, **long-vaults** deeper ones, **steps up** and **climbs up** onto blocks,
  and **jumps up to a Strand Ledge** and hangs from it; crouch **slides** under bars while running,
  **lowers itself to hang** from the Strand Ledge under its feet, or **jumps down** from an edge.
- **Strand Parkour Surface**: a hint on an obstacle (vault it, long-vault it, slide under it, only
  climb it, no parkour).
- Nodes: Do parkour; Is doing parkour; Parkour move; When it does parkour.
- Hanging and zip lines let go on a crouch press, not while crouch is held from before.
- The Parkour **Animation** section also names the states held while hanging from a ledge, climbing and riding a
  zip line, and two float parameters, Hold X and Hold Y, with how fast the character moves on it (shimmy blend
  trees, a climb clip that stops when it stops); letting go goes back to the state that played before.

## [0.1.0-preview.1] - 2026-12-11

First preview. Climbables, ledges and zip lines for Strand Characters, Grab and Let go, Triggers when
characters grab and let go, and the demo Cloud Climb. See the [README](README.md).
