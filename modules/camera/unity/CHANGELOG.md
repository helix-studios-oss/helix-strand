# Changelog

## [0.3.0-preview.1] - 2026-12-30

- Removed: the Camera Tour game. The module demo stays.
- *Avoid Walls* looks past characters: somebody between the camera and the player is not a wall.
- Lean node (`camera.effect.lean@1`): lean the view left, right or back to the middle, eased, with
  its own distance and tilt (peeking around a corner).
- Camera lean: `CameraService.Lean` moves the view sideways and rolls it (the Shooter's lean out of cover).
- `StrandMainCamera.CursorNeeded`: a module can keep the cursor free while Lock Cursor is on (guns
  that aim at the cursor in top-down and side views).

## [0.2.0-preview.2] - 2026-12-12

- The Inspector pieces (type picker, sections, numbers that read variables, Player/Self/Object
  targets) moved into Strand 0.7, so every module shares them; this version needs Strand 0.7.
- Shot look inputs get the input binding menu.
- The Strand Main Camera Inspector lists the scene's Shot Cameras (click one to select it) and has an
  **Add Shot Camera** button with the shot type list, so the shots are easy to find from the camera.
- Strand Main Camera, Shot Camera and Camera Zone have their own icons.
- A scene with cameras and no Strand Event works: Strand Main Camera starts Strand by itself.
- Strand Main Camera has a **Cursor** section: **Lock Cursor** hides the cursor and keeps it in the
  game while playing, so shots with Mouse: Always turn with the mouse alone; the release key (Esc)
  frees it and a click takes it back. While it is free, the mouse does not turn the camera.

## [0.2.0-preview.1] - 2026-12-12

Cameras are now set up in the Inspector, like the rest of Strand.

- **Strand Shot Camera** replaces Strand Shot: a searchable Shot Type picker with icons (Third
  Person, First Person, Follow Target, Fixed Position, Lock On, Follow Track, Group, Anchor Peek,
  Animation) and foldout sections (Look, Zoom, Align, Head Bobbing, Head Leaning, Noise, Look At...).
  Numbers can read a global or local variable every frame; targets are Player, Self or an object;
  look input is set per shot.
- **Strand Main Camera** replaces Strand Camera Brain (same component GUID, so scenes keep it); the
  look input moved to the shots.
- Shots no longer have priorities: the camera shows the main shot, Change shot shows another and
  remembers the one it left, Revert to previous shot goes back. Camera zones change and revert.
- New: zoom with the scroll wheel and Set zoom, auto align, max yaw, sensitivities, head bobbing,
  leaning, handheld noise, Anchor Peek and Animation shots, When this shot is shown / stops being
  shown / When this animation ends, and GameObject > Strand > Camera menu items.
- Removed: Show shot, Release shot, Set shot priority, Shot is live, When this shot goes live, When
  this shot is released. Rail is now Follow Track; the old Track is Fixed Position with Look At.
- Camera Tour: rebuilt with Shot Cameras, a lookout deck with an Anchor Peek shot and an Animation
  shot for the gate cutscene.

## [0.1.0-preview.1] - 2026-12-11

First preview. Strand Camera Brain, Strand Shot (follow, orbit, first person, lock-on, fixed, track,
rail and group), Strand Camera Zone, blends with curves and overrides, wall avoidance, bounds,
shake with a seed, kick and zoom, 22 nodes, and the demo Camera Tour. See the [README](README.md).
