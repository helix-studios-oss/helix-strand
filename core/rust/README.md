# strand-model (Rust)

Strand's document model in Rust, with no UI: what the [Strand Editor](../../tools/editor/) is built on.

- **Event documents** (`strand.event/0`, [format](../../spec/format-v0.md)) and **scene files**
  (`strand.scene/0`, [scene](../../spec/scene-v0.md)) as plain JSON (`serde_json` with key order kept), so
  fields the editor does not know survive a round trip. Scenes are written back in spec order, byte for byte
  like the other tools.
- **Node catalogs** ([catalog](../../spec/catalog-v0.md)): params, defaults, option labels, new nodes with
  their required params. The `bundled` feature (on by default) compiles in the repository's catalogs:
  Strand Stage, Unity with every official module (`modules/*/*.catalog.json`, found at build time), Godot
  and Unreal.
- **Sentences**: summary templates (`{param}`, `[optional]`) rendered the way the C# core and the MCP
  server render them, with Event references (`#0`) resolved.
- **Validation** with the same paths and codes as the C# core's Validator (the conformance suite's
  validation cases run against it), plus what the Event and scene schemas ask for.
- **Scene tree**: world transforms like Strand Stage (local × parent), draw order, add, duplicate, reorder,
  indent and outdent keeping the world position.
- **Edits by path** and **undo history** (quick edits of one field merge into one step).

```
cargo test     # conformance validation cases, every node of every catalog, the Unity demos, the Basics scene
```

It started as a port of the first web editor's TypeScript model, which it replaced; [Strand Editor](../../tools/editor/) uses it.
