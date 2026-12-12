# Changelog

## [0.1.0-preview.1] - Unreleased

First version. Needs Strand 0.7 and Strand Character 0.3.

- **Strand Interactive**: pick its type in the Inspector (Use, Button, Switch, Wheel, Pick Up, Carry,
  Push, Seat, Cover; add your own by deriving from InteractiveType), then the **Use** (verb, range,
  angle, where the user stands, hand, animation), **Timing** and **Hand Targets** sections.
- **Strand Interactor**, next to a Strand Character: the interact button (E / gamepad west), **Hands**
  (reach with IK on a humanoid, elbow hints) and **Focus** (a quick on-screen prompt); its Inspector
  lists the scene's interactives and shows the focus while playing.
- GameObject > Strand > Interaction: Button, Lever, Valve, Pickup, Box To Carry, Crate To Push, Seat,
  Low Cover.
- Nodes: Interact, Let go, Set switch, Set interactive enabled; Is interacting, Is carrying, Is hidden,
  Switch is on, Has something in focus, Focus verb; When used, When it starts an interaction, When an
  interaction ends, When something comes into focus, When focus is lost.
