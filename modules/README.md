# Modules

A module adds Triggers, Instructions, Conditions and Signals to Strand. Read
[docs/registry.md](../docs/registry.md) for the manifest and registry formats and
[docs/module-authoring.md](../docs/module-authoring.md) to write one.

| Folder | Status |
|---|---|
| [example-lights](example-lights/unity/) | Example module used by the authoring guide |

Built-in modules (Tween, Audio, Input, Save & Load) live inside the Unity package under
`engines/unity/com.helixstudios.strand/Modules/` for now.

Planned, listed in the sample registry: Dialogue, Quests, Inventory, Stats, Behavior, Traversal,
Shooter, Melee and Camera. Each will have its own folder here with a spec of its nodes and one
subfolder per engine (`unity/`, `godot/`…).
