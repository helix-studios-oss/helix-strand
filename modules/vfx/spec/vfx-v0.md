# Strand VFX v0

The `vfx` module plays an effect when a character dies. How it looks belongs to each engine; the rules
below are the same on every engine. Node ids use the `vfx.` prefix. It needs the Stats module
(`stats-v0.md`) for the health it watches.

## Rules

1. **Start.** The effect starts a *Delay* after the character's health runs out, or at once with Play
   death effect. It is made from the body as it is posed at that moment. It starts only once: playing it
   again, or on a body that is already hidden, does nothing.
2. **The body** is hidden while the effect plays. When it ends the body stays hidden, or the object is
   deactivated or destroyed.
3. **Coming back.** Restore body stops the effect, shows the body and turns its colliders on again. By
   default health above 0 does the same.
4. `vfx.death.on-start@1` and `vfx.death.on-end@1` fire on the character's own Events; the second one
   before the object is deactivated or destroyed.

## Nodes

| Id | Kind | Params |
|---|---|---|
| `vfx.death.play@1` | Instruction | `character`, `wait` (true: until it ends) |
| `vfx.death.restore@1` | Instruction | `character` |
| `vfx.death.is-playing@1` | Condition | `character` |
| `vfx.death.on-start@1` | Trigger | |
| `vfx.death.on-end@1` | Trigger | |

Play finishes with ok = false when the character has no effect or its body is hidden, and Restore when
it has no effect.

## Unity

- **Strand Death Effect** holds the settings. Its effect, *Glitch cubes*, cuts the body into cubes on a
  grid that tremble, burst, fall and go out.
- The module has no portable core, so `vfx.catalog.json` is a copy of what Unity exports to
  `Library/Strand/catalog.json`.
