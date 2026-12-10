# Lights: an example Strand module

A small module written for [module-authoring.md](../../../docs/module-authoring.md). It adds:

| Kind | Node | What it shows |
|---|---|---|
| Instruction | `lights.light.switch@1` Switch light | An Instruction that finishes at once and fires a Trigger |
| Instruction | `lights.light.flicker@1` Flicker | An Instruction that waits (Tick), cleans up when canceled, and a "without waiting" mode |
| Condition | `lights.light.is-on@1` Light is on | A Condition from a lambda |
| Signal | `lights.light.intensity@1` Light intensity | A Signal that returns a number |
| Trigger | `lights.light.on-switch@1` On light switched | A Trigger with a filter param |
| Editor field | hint `flicker-rate` | A custom Inspector field (a slider) |

Install it like any module: **Package Manager > + > Add package from disk…** and pick this
folder's `package.json`, or copy the folder into `Packages/`.
