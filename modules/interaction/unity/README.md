# Strand Interaction

Buttons, levers, valves, things to pick up and carry, crates to push, seats and cover that Strand
Characters use with their hands and body. An official [Strand](../../../README.md) module by Helix
Studios.

## Install (Unity)

Strand 0.8.0-preview.1 and Strand Character 0.3.0-preview.1 or newer must be installed first. Then, in
**Window > Package Manager > + > Install package from git URL**:

```
https://github.com/helix-studios-oss/helix-strand.git?path=/modules/interaction/unity
```

Or open **Tools > Strand > Modules**, tab **Registry**, and install it from there.

## What it adds

- **Strand Interactive**: add it to an object (or use **GameObject > Strand > Interaction**) and pick
  its type:
  - **Use**, **Button**: reach and use it.
  - **Switch**: each use flips it; a handle turns between two angles to show it.
  - **Wheel**: both hands stay on it while it spins.
  - **Pick Up**: taken in one hand and carried; the interact button puts it down.
  - **Carry**: lifted with both hands in front of the chest.
  - **Push**: pushed and pulled along its blue axis; a Rigidbody stops it at walls.
  - **Seat**, **Cover**: the character sits, or hides behind low or high cover, until it lets go.

  Its sections: **Use** (the verb shown, range, angle, where the user stands, which hand, an Animator
  state), **Timing** (reach, hold, back) and **Hand Targets** (where each hand goes; the blue axis is
  where the fingers point, the green axis the back of the hand). The blue axis of the object points
  toward the user (for a seat, the way the sitter faces).
- **Strand Interactor**: add it next to a Strand Character. Its sections: **Input** (the interact
  button), **Hands** (the hands reach with IK on a humanoid) and **Focus** (a quick prompt on screen
  for prototypes). Its Inspector lists the interactives in the scene.
- Instructions: Interact, Let go, Set switch, Set interactive enabled. Conditions and Signals: Is
  interacting, Is carrying, Is hidden, Switch is on, Has something in focus, Focus verb.
- Triggers: When used (on the interactive's own Events), and on the character's: When it starts an
  interaction, When an interaction ends, When something comes into focus, When focus is lost.

The rules are in [`spec/interaction-v0.md`](../spec/interaction-v0.md). Every node has a page in the
Strand Guide (**Tools > Strand > Guide**).

## Demo

**Tools > Strand > Demos > Modules > Plaza**: a square with things to pick up, sit on and use, and people to talk to.
It also needs the Behavior, Dialogue, Inventory and Quest modules.
