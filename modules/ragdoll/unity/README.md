# Strand Ragdoll

Ragdolls for Strand Characters: hits that swing a limb or knock the body down, falls, get-ups from the
back or the belly, and body parts left limp. An official [Strand](../../../README.md) module by Helix
Studios.

## Install (Unity)

Strand 0.8.0-preview.1 and Strand Character 0.3.0-preview.1 or newer must be installed first. Then, in
**Window > Package Manager > + > Install package from git URL**:

```
https://github.com/helix-studios-oss/helix-strand.git?path=/modules/ragdoll/unity
```

Or open **Tools > Strand > Modules**, tab **Registry**, and install it from there.

## What it adds

- **Strand Ragdoll**: add it next to a Strand Character with a humanoid model (or select the
  character and use **GameObject > Strand > Character > Add Ragdoll**). It runs the character's
  ragdoll instead of the Character's own Ragdoll section. Its sections:
  - **Body**: build eleven bodies with capsules and joints at start, or use the ones already on the
    bones (the Character's Build Ragdoll button); the body's mass; the ground it stands up on; whether
    the character (and the camera following it) moves with the fallen body (the model must be on a
    child of the character).
  - **Reactions**: the impulse that swings a limb and the one that knocks the body down, how long a
    limb swings, and an optional landing speed that knocks the character down.
  - **On The Ground**: when the fallen body counts as still and gets up by itself.
  - **Get Up**: the Animator states played from the back and from the belly (missing ones are
    skipped), the blend from the fallen pose and how long the character is held still.

  While playing, its Inspector shows the mode and has buttons to try a swing, a knock-down, a fall, a
  get-up and limp arms.
- Instructions: Ragdoll hit, Fall limp, Get up, Go limp, Stop going limp. Conditions and Signals:
  Ragdoll is, Is down, Ragdoll mode. Triggers on the character's own Events: When the ragdoll changes,
  When the body is hit, When it gets up.
- The Character module's Start ragdoll and Recover from ragdoll keep working: Start ragdoll lies down
  until Recover, like Fall limp with Stay down.

No animations come with it: point **Get Up** at your own get-up states.

The rules are in [`spec/ragdoll-v0.md`](../spec/ragdoll-v0.md). Every node has a page in the Strand
Guide (**Tools > Strand > Guide**).

## Demo

**Tools > Strand > Demos > Modules > Ragdoll** (needs the Character module): a light hit, a hard hit and a limp arm on three dummies, and your own fall.
