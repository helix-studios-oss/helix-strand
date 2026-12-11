# Changelog

## [0.1.0-preview.1] - 2026-12-11

First release of Strand for Godot 4.8 .NET (milestone M5).

- **Runtime:** the Strand C# core inside Godot. Passes the 79 cases of the conformance suite.
  **StrandEvent** node (the document and its References; acts on its parent), **StrandVariables**
  (local and global variables), message boxes, and a runner that ticks every Event once per frame
  and stops while the tree is paused.
- **Godot nodes (27):** Area and RigidBody Triggers with group filters, On pressed, On signal (any
  signal, arguments as params), Set active and visible, Free, Spawn, Set color, Show message, Set
  text, Send command, Change and reload scene, Keep moving, Set property, Call method, Emit signal,
  Is active, In group, Chance, Position, Name, Property, Random number, Vector.
- **Modules:** Tween (2D, 3D and Control nodes), Audio (sounds, music with crossfades, channels on
  audio buses), Input (keyboard, mouse, gamepad, Input Map actions) and Save (slots in
  `user://strand/saves`, **StrandSaveState** for what each node saves), with the same node ids and
  params as in Unity.
- **Editor:** the Strand Event Inspector with sentence cards, Lucide icons, a node picker with
  search, parameter fields (node and resource pickers, Signals, lists of values, nested
  Instructions and Conditions), a JSON tab, validation and undo. The node catalog is written to
  `.godot/strand/catalog.json` for the MCP server (`strand-mcp --godot-project`).
- **Demo:** the door-and-key Basics demo, from the same documents as in Unity.
