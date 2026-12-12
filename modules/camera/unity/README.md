# Strand Camera

Camera shots set up in the Inspector, a main camera that shows them, and Strand Events that change
shots and go back, with blends, wall avoidance, shake, kick and zoom. An official
[Strand](../../../README.md) module by Helix Studios.

## Install (Unity)

Strand 0.7.0-preview.1 or newer must be installed first. Then, in **Window > Package Manager > + >
Install package from git URL**:

```
https://github.com/helix-studios-oss/helix-strand.git?path=/modules/camera/unity
```

Or open **Tools > Strand > Modules**, tab **Registry**, and install it from there.

## What it adds

- **Strand Main Camera**, on the Camera: shows the main shot first, blends to the shots Events
  change to (cut, linear, ease in, ease out, ease in and out; per-pair overrides), adds shake and
  kick, and can hide what stands between the camera and the player. Its Inspector lists the
  scene's Shot Cameras (click one to select it, or Add Shot Camera); sections: Transition, Clipping,
  Shake.
- **Strand Shot Camera**, on any object. Pick its **Shot Type** from a searchable list with icons and
  fill in its sections, like the rest of Strand: no camera scripts.
  - **Third Person**: orbits the player; mouse or stick turns it, the scroll wheel zooms, *Side* makes
    it over the shoulder, *Align* turns it back behind the player.
  - **First Person**: at the player's eyes, with head bobbing, leaning and a handheld drift.
  - **Follow Target**, **Fixed Position**, **Lock On** (keeps an enemy in view), **Follow Track**
    (slides along its child objects), **Group** (frames several targets), **Anchor Peek** (a fixed
    point the player peeks around) and **Animation** (a dolly along its child objects, for cutscenes).
  - Numbers with a small button are a constant or a global or local variable, read every frame:
    bind a sensitivity to an options menu, a distance to a variable your Events change. Targets are
    Player, Self or an object.
  - Third Person, Follow Target and Lock On shots move in front of walls and ease back out; any shot
    can be kept inside a box.
- **GameObject > Strand > Camera**: a Main Camera, a ready-made shot of each type and a Camera Zone.
- **Strand Camera Zone**: a trigger volume that changes to a shot while the player is inside and goes
  back when they leave, with no Events.
- Instructions: Change shot, Revert to previous shot, Set what the shot follows, Set what the shot
  looks at, Stop looking at, Turn shot, Switch shoulder, Change field of view, Set zoom, Shake camera,
  Stop shaking, Kick camera, Set default blend. Conditions: Shot is shown, Camera is blending.
  Signals: Shown shot, Field of view.
- Triggers on the camera's Events: When the camera changes shot (args `from`, `to`) and When the
  blend ends. On a shot's own Events: When this shot is shown, When this shot stops being shown,
  When this animation ends.
- With the Character module installed, a **Strand Follow Camera** counts as a Third Person main shot,
  so scenes made before this module keep working with a Main Camera.

Every node has a page in the Strand Guide (**Tools > Strand > Guide**). Start with the topics
*Main Camera and Shot Cameras* and *Shake, kick and zoom*.

## Demo

**Tools > Strand > Demos > Camera: Camera Tour** (needs the Character module): a park with a
station for each type of shot, lock-on, aiming, first person, an animation shot over the gate and a
pad that shakes the camera. It builds its scene in `Assets/Strand Demos/8 Camera`; every shot in it
is a Shot Camera you can open in the Inspector.

## Spec

The rules every engine follows and the node list: [`spec/camera-v0.md`](../spec/camera-v0.md). The
portable C# logic is in [`core/`](../core/); `Runtime/Core` in this package is a copy made by
`tools/unity/sync-modules.py`.

## License

MIT or Apache-2.0, at your option.
