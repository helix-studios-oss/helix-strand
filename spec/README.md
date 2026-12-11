# Strand specification

The specification is the source of truth for Strand. Engine adapters and ports implement it, and the
[conformance suite](../conformance/) checks that they do.

| Document | Content |
|---|---|
| [format-v0.md](format-v0.md) | The Event document format (`.strand.json`) |
| [execution-v0.md](execution-v0.md) | Execution semantics: runs, lists, results, ticks, reentry, cancellation, traces |
| [nodes/core-v0.md](nodes/core-v0.md) | The `core` node catalog for v0 |
| [catalog-v0.md](catalog-v0.md) | The machine-readable catalog: node and param fields, icons, summary templates, hints |
| [trace-file-v0.md](trace-file-v0.md) | Recordings of a play session (`strand.trace/0`), saved by debuggers and read by tools |
| [scene-v0.md](scene-v0.md) | Scene files (`strand.scene/0`): 2D objects with their Events, for engines without an editor |
| [schema/event-v0.schema.json](schema/event-v0.schema.json) | JSON Schema of an Event document |
| [schema/conformance-case-v0.schema.json](schema/conformance-case-v0.schema.json) | JSON Schema of a conformance case |
| [schema/module-v0.schema.json](schema/module-v0.schema.json) | JSON Schema of a module manifest (`strand-module.json`), see [docs/registry.md](../docs/registry.md) |
| [schema/registry-v0.schema.json](schema/registry-v0.schema.json) | JSON Schema of a module registry index |
| [schema/catalog-v0.schema.json](schema/catalog-v0.schema.json) | JSON Schema of a node catalog (`strand.catalog/0`) |
| [schema/guide-v0.schema.json](schema/guide-v0.schema.json) | JSON Schema of a guide file (`strand-guide.json`) |
| [schema/scene-v0.schema.json](schema/scene-v0.schema.json) | JSON Schema of a scene file (`strand.scene/0`) |
| [rfcs/](rfcs/) | Proposals for changes |

## Status

**v0 — draft.** Anything can change until v1. Breaking changes after v1 need an RFC and a new major
version of the format or of the affected nodes.

## Conventions

The key words MUST, MUST NOT, SHOULD and MAY are used as described in RFC 2119.

## Vocabulary

| Term | Meaning |
|---|---|
| **Host** | The engine adapter or port that loads documents and drives them |
| **Event** | A behavior: Triggers plus an ordered list of Instructions |
| **Trigger** | A node that requests a run of its Event when something happens |
| **Instruction** | A node that performs one step of a list; it may finish at once or suspend |
| **Condition** | A node that returns true or false, synchronously |
| **Signal** | A node that returns a typed value for a parameter |
| **Run** | One execution of an Event's instruction list |
| **List** | An ordered array of Instructions (or Conditions) |
| **Args** | The context of a run: Source, Target and named parameters |
| **Tick** | One step of the Host clock (a frame) |
