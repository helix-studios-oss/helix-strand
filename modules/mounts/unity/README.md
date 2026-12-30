# Strand Mounts

Horses and other mounts for Strand Characters: walk, trot, canter and gallop by speed, breath for
galloping, jumps on the arc of the clips, getting on and off from the nearest free side along the
animation, stirrup and rein IK, and a whistle that calls the mount. An official
[Strand](../../../README.md) module by Helix Studios.

## Install (Unity)

Strand 0.8.0-preview.1 and Strand Character 0.3.0-preview.1 or newer must be installed first. Then, in
**Window > Package Manager > + > Install package from git URL**:

```
https://github.com/helix-studios-oss/helix-strand.git?path=/modules/mounts/unity
```

Or open **Tools > Strand > Modules**, tab **Registry**, and install it from there.

## What it adds

- **Strand Mount**: add it to the horse (**GameObject > Strand > Mounts > Mount** makes a stand-in with
  the Seat, Stirrup, Knee and Rein points already placed). Its sections:
  - **Gaits**: the speed of each gait, going back, acceleration and braking.
  - **Turning**: turning on the spot, turn rates at a walk and at a gallop, how much it leans in.
  - **Jump & Breath**: jump height, gravity, cooldown, how much breath a gallop takes and gives back.
  - **Ground & Walls**: what counts as ground, step height, how walls stop or slow it.
  - **Seat**: the seat, stirrups, knee hints and rein grips the rider is placed on.
  - **Getting On & Off**: the sides allowed, how close the rider must be, how still the mount must be.
  - **Called**: whether a whistle calls it, where it slows down and stops, how long it tries.
  - **Animation**: the Animator states (`MT_` prefix: `MT_Move` blend on Speed and Turn, `MT_Jump`,
    `MT_JumpSlow`, `MT_Fall`, `MT_Land`, `MT_Neigh`, `MT_Shake`, `MT_Graze`) and the jump windows read
    from the clips.
  - **Sounds**: hooves by stride, neighs, the landing thud and a snort when the rider sits.
- **Strand Rider**: add it next to the player's Strand Character (**GameObject > Strand > Character >
  Add Rider**). Sections **Getting On & Off** (a **Rider Tracks** asset with the paths the get-on and
  get-off clips take, measured with one button), **Player** (Mount button `E`, Whistle `U`, whistle
  range and sound), **Animation** (`RD_` states and the `RD_Riding` bool) and **Hands & Feet** (IK).
- **Rider Tracks** asset (**Create > Strand > Mounts > Rider Tracks**): the measured paths of the
  rider's get-on and get-off clips for each side. **Measure** in the Rider's Inspector fills it from the
  Animator Controller's `RD_Mount_<Side>` and `RD_Dismount_<Side>` states.

While riding, the Character's own movement and IK step aside: the mount carries the rider, the stick
drives the mount (Run gallops, Crouch toggles a calm walk, Jump jumps) and the rider's animation follows the
mount's speed, turn and stride.

## Nodes

- Instructions: **Get on mount**, **Get off mount**, **Call mount**, **Mount jumps**, **Mount gesture**,
  **Rest mount**, **Throw off rider**.
- Conditions: **Rider is** (on foot, getting on, riding, getting off), **Mount is** (free, ridden,
  called, airborne, galloping, exhausted).
- Signals: **Mount speed**, **Mount gait**, **Mount breath**.
- Triggers: **When riding starts**, **When riding ends**, **When it cannot get off**, **When a call
  changes**, **When its gait changes**, **When the mount jumps**, **When the mount lands**, **When its
  breath runs out**. They fire on the Events of both the mount and the rider, each with the other as
  target.

The rules are in [spec/mounts-v0.md](../spec/mounts-v0.md).

## Demo

**Tools > Strand > Demos > Modules > Mounts** (needs the Character module): a hover bike to get on, ride, jump with and whistle for.
