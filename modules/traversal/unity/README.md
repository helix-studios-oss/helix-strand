# Strand Traversal

Climbing, ledges and zip lines for Strand Characters, written as Strand Events. An official [Strand](../../../README.md) module by Helix Studios.

## Install (Unity)

Strand 0.6.0-preview.1 and Strand Character 0.1.0-preview.1 or newer must be installed first. Then,
in **Window > Package Manager > + > Install package from git URL**:

```
https://github.com/helix-studios-oss/helix-strand.git?path=/modules/traversal/unity
```

Or open **Tools > Strand > Modules**, tab **Registry**, and install it from there.

## What it adds

- **Strand Climbable** (ladders, climbing walls, vines), **Strand Ledge** (hang and shimmy, climb up
  or drop) and **Strand Zip Line** (ride from one point to another). Add one to a GameObject and
  characters grab it by themselves: walking into a ladder, falling past a ledge, jumping at a line.
- Instructions: Grab, Let go. Condition: Is traversing (any, climb, hang or zip line). Signal: What
  it holds.
- Triggers on the character's own Events: When it starts climbing, hanging or riding, and when it
  stops (with how: top, bottom, jump, drop, end, let go, gone). Target is what it holds.

Every node has a page in the Strand Guide (**Tools > Strand > Guide**). Start with the topic
*Ladders, ledges and zip lines*.

## Demo

**Tools > Strand > Demos > Character: Cloud Climb**: a platform course with a jump pad, a moving
lift, a ladder, a ledge, a double-jump feather, a zip line and coins. It builds its scene in
`Assets/Strand Demos/6 Character`.

## Spec

The rules every engine follows and the node list: [`spec/traversal-v0.md`](../spec/traversal-v0.md). The portable
C# logic is in [`core/`](../core/); `Runtime/Core` in this package is a copy made by
`tools/unity/sync-modules.py`.

## License

MIT or Apache-2.0, at your option.
