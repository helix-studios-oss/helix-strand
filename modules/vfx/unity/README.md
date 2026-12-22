# Strand VFX

Visual effects set up in the Inspector and driven by Events. This first version brings the death
effect: a dying character breaks into small translucent cubes that glitch, fall and go out like
sparks. An official [Strand](../../../README.md) module by Helix Studios.

## Install (Unity)

Strand 0.7.0-preview.1 and Strand Stats 0.1.0-preview.1 or newer must be installed first. It draws
in the Universal Render Pipeline and in the Built-in Render Pipeline.

## What it adds

- **Strand Death Effect**: add it to a character or an NPC. If the object (or a parent) has a
  **Strand Stats**, the effect starts by itself when its health reaches 0. Its sections:
  - **Effect**: the kind of effect, picked from a list, with its own sections (below).
  - **When**: what starts it (*Health Runs Out*, or *Only From Events*), the Strand Stats it
    watches, a *Delay* that gives a death animation or a ragdoll time to finish, and *Restore When
    Alive*, which brings the body back by itself when its health is above 0 again.
  - **Body**: the renderers the effect is made from (empty: all of them), whether the body is
    hidden and its colliders turned off while it plays, and what happens *After*: nothing (the
    object stays hidden and its Events keep running, for respawns), deactivate or destroy.

  Out of Play mode, **Preview** plays the effect in the Scene and Game views over the body as it
  stands; nothing is saved. While playing, the Inspector has buttons to kill the character, play
  the effect and restore the body.
- Effect **Glitch Cubes**: the body is cut into cubes on a grid, in the pose it has at that moment
  (so a body that fell into its ragdoll breaks up on the floor). For an instant the cubes keep its
  shape, torn sideways in bands like a broken video signal; then they burst, jump in jerks, fall,
  bounce on the floor and go out one by one with a last bright blink. Its sections:
  - **Cubes**: the side of a cube, the most cubes at once, their colour (HDR, for Bloom) and
    opacity, and an optional material of your own.
  - **Burst**: how hard they fly, how long the silhouette holds, and over how long it lets go.
  - **Glitch**: from smooth (0) to all in jerks, snapped to a grid, with jumps (1).
  - **Fall**: gravity, bounce, and the layers the cubes land on.
  - **Fade**: how long the longest-lived cube lasts.

  The cubes are drawn with GPU instancing (no GameObjects, a handful of draw calls) and skinned
  meshes need no Read/Write. Other meshes are cut along their surface when Read/Write is on, and
  stand in as their box when it is not.
- Instructions: Play death effect, Restore body. Condition: Death effect is playing. Triggers on
  the character's own Events: When its death effect starts, When its death effect ends.

No sounds come with it: play your own from When its death effect starts.

## Add your own effect

Derive from `DeathEffectType` with `[Serializable]` and `[StrandType("Name", Icon = "…")]`, keep
its settings in public fields (classes with `[StrandSection]` become foldout sections) and return a
`DeathEffectRun` from `Begin`: it is advanced and drawn every frame until it says it has finished.
It shows up in the Effect list by itself.

## Demo

**Tools > Strand > Demos > Modules > VFX** (needs Strand Character): three dummies and the player
on the studio platform. **1 / 2 / 3** kill a dummy (as it stands, after falling into its ragdoll,
with bigger cubes), **K** kills the three, **4** kills you, **Enter** restarts. Everyone comes back.
