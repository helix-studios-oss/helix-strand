# Changelog

## [0.1.0-preview.1] - Unreleased

First version. Needs Strand 0.7 and Strand Stats 0.1.

- **Strand Death Effect**, on a character or an NPC: plays an effect made from its body as it is
  posed when it dies. Sections **When** (health runs out or only from Events, the Strand Stats it
  watches, a delay for a death animation or a ragdoll, restore when alive) and **Body** (the
  renderers it uses, hide, colliders off, and nothing, deactivate or destroy afterwards).
- Effect **Glitch Cubes**: the body breaks into small translucent cubes that hold its shape for a
  moment as a torn silhouette, burst, jump in jerks like a retro glitch, fall, bounce on the floor
  and go out like sparks. Sections **Cubes** (size, most cubes, colour, opacity, material),
  **Burst** (force, hold, spread), **Glitch** (amount), **Fall** (gravity, bounce, floor layers) and
  **Fade** (life). Drawn with GPU instancing; works on skinned meshes without Read/Write.
- **Preview** in the Inspector plays the effect in the Scene and Game views out of Play mode.
- Nodes: Play death effect, Restore body; Death effect is playing; When its death effect starts,
  When its death effect ends.
- Demo **Module: VFX** (Tools > Strand > Demos > Modules > VFX), with Strand Character.
