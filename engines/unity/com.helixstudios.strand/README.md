# Strand Visual Scripting for Unity

Open source visual scripting by **Helix Studios**. Build behavior in the Inspector with **Events**,
**Triggers**, **Instructions** and **Conditions**. Events are stored in the neutral Strand format and
run on a deterministic, engine-independent core that passes the Strand conformance suite.

- **Start here:** Tools > Strand > Create Basic Demo Scene, then press Play.
- **Tutorial:** Tools > Strand > Open Tutorial ([English](Documentation~/tutorial.md), [Español](Documentation~/tutorial.es.md)).
- **Add an Event:** Add Component > Strand > Strand Event, or GameObject > Strand > Strand Event.
- **Extend it:** implement `Strand.Unity.IStrandNodeProvider` and add `NodeDescriptor`s to the catalog.

`Runtime/Core` is generated from `core/dotnet/src/Strand.Core` by `tools/unity/sync-core.py`; edit
the original, not the copy.

Dual-licensed under MIT or Apache 2.0, at your option.
