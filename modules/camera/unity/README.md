# Strand Camera

Camera shots that Strand Events switch between, with blends, wall avoidance, shake, kick and zoom.
An official [Strand](../../../README.md) module by Helix Studios.

## Install (Unity)

Strand 0.6.0-preview.1 or newer must be installed first. Then, in **Window > Package Manager > + >
Install package from git URL**:

```
https://github.com/helix-studios-oss/helix-strand.git?path=/modules/camera/unity
```

Or open **Tools > Strand > Modules**, tab **Registry**, and install it from there.

## What it adds

- **Strand Camera Brain**, on the Camera: shows the live shot with the highest priority, blends to
  the next one (cut, linear, ease in, ease out, ease in and out; per-pair overrides), adds shake and
  kick, reads the look input (mouse and right stick) and can hide what stands between the camera and
  the player.
- **Strand Shot**, on any object. Kinds: **Follow** (behind the player), **Orbit** (turns with the
  look input; *Side* makes it over the shoulder), **First person**, **Lock-on** (behind the player,
  keeping an enemy in view), **Fixed**, **Track** (stays put, turns to follow), **Rail** (slides along
  its child objects) and **Group** (frames several targets). Follow, Orbit and Lock-on shots move in
  front of walls and ease back out; any shot can be kept inside a box.
- **Strand Camera Zone**: a trigger volume that shows a shot while the player is inside, with no
  Events.
- Instructions: Show shot, Release shot, Set shot priority, Set what the shot follows, Set what the
  shot looks at, Stop looking at, Turn orbit, Switch shoulder, Zoom, Shake camera, Stop shaking,
  Kick camera, Set default blend. Conditions: Shot is live, Shot is shown, Camera is blending.
  Signals: Shown shot, Field of view.
- Triggers on the camera's Events: When the camera changes shot (args `from`, `to`) and When the
  blend ends. On a shot's own Events: When this shot goes live, When this shot is released.
- With the Character module installed, a **Strand Follow Camera** counts as an Orbit shot of
  priority 0 that is live from the start, so scenes made before this module keep working with a
  brain, and any other shot takes over.

Every node has a page in the Strand Guide (**Tools > Strand > Guide**). Start with the topics
*Camera shots and the brain* and *Shake, kick and zoom*.

## Demo

**Tools > Strand > Demos > Camera: Camera Tour** (needs the Character module): a park with a
station for each kind of shot, lock-on, aiming, first person, a gate cutscene and a pad that shakes
the camera. It builds its scene in `Assets/Strand Demos/8 Camera`.

## Spec

The rules every engine follows and the node list: [`spec/camera-v0.md`](../spec/camera-v0.md). The
portable C# logic is in [`core/`](../core/); `Runtime/Core` in this package is a copy made by
`tools/unity/sync-modules.py`.

## License

MIT or Apache-2.0, at your option.
