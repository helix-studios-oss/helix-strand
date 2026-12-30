# Strand Locomotion

Gaits, rotation modes, aiming and overlays for Strand Characters, the way ALS layers them. An official
[Strand](../../../README.md) module by Helix Studios.

## Install (Unity)

Strand 0.8.0-preview.1 and Strand Character 0.3.0-preview.1 or newer must be installed first. Then, in
**Window > Package Manager > + > Install package from git URL**:

```
https://github.com/helix-studios-oss/helix-strand.git?path=/modules/locomotion/unity
```

Or open **Tools > Strand > Modules**, tab **Registry**, and install it from there.

## What it adds

- **Strand Locomotion**: add it next to a Strand Character. Its sections:
  - **Gaits**: the gait it keeps (walk or run; Shift sprints) and the top speeds of walk, run and
    sprint going forwards, sideways and backwards, standing, crouched and prone.
  - **Rotation**: face where it goes, or where the camera looks (it strafes and backs up without
    turning, and turns to where it goes when it sprints), with an optional toggle button.
  - **Aiming**: held (right mouse button or left trigger), it faces where the camera looks, turning
    fast, never further than the yaw limit behind it, and cannot sprint.
  - **Overlays**: a list of **Locomotion Overlay** assets (Assets > Create > Strand > Locomotion
    Overlay), the one it starts with and a button to go to the next. An overlay lays a pose over the
    legs, region by region, from a clip and from hand targets solved with IK, with an object in the
    hand or on the body and a second pose for aiming. Some overlays hold the character to a walk or
    forbid sprinting. An action, a climb or lying prone lets the overlay go; it comes back afterwards.
  - **Animator Parameters**: gait, rotation mode, aiming, overlay, view yaw and aim pitch.
- Instructions: Set gait, Set rotation mode, Aim, Set overlay, Next overlay. Conditions and Signals:
  Gait is, Rotation mode is, Is aiming, Overlay is, Gait, Overlay.
- Triggers on the character's own Events: When the gait changes, When it aims, When the overlay changes.

The rules are in [`spec/locomotion-v0.md`](../spec/locomotion-v0.md). Every node has a page in the
Strand Guide (**Tools > Strand > Guide**).

## Credits

The locomotion model follows the public design of ALS-Refactored and Epic's Game Animation Sample.
No code from either is included.

## Demo

**Tools > Strand > Demos > Modules > Locomotion** (needs the Character module): walk, run and sprint, turning with the camera, aiming, and a rifle and a
pistol held over the same legs.
