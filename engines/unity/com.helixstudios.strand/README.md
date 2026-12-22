# Strand Visual Scripting for Unity

Open source visual scripting by **Helix Studios**. Build behavior in the Inspector with **Events**,
**Triggers**, **Instructions**, **Conditions** and **Signals**. Events are stored in the neutral
Strand format and run on a deterministic, engine-independent core that passes the Strand
conformance suite.

- **Start here:** Tools > Strand > Guide. It has lessons, every node with examples, concepts,
  recipes and a glossary, in English and Spanish. Every **?** in the Inspector opens its page.
- **Demos:** Tools > Strand > Demos: Basics (door and key), Intermediate (Trivia Rush, a quiz)
  and Advanced (Nebula Run, a vertical space shooter). Each module package adds its own: games that
  mix modules and one scene per module. Every demo has a guided tour in the Guide (*Demo tours*);
  the list, with the same steps: [English](Documentation~/demos.md), [Español](Documentation~/demos.es.md).
- **Quick Start:** Tools > Strand > Help > Quick Start ([English](Documentation~/tutorial.md), [Español](Documentation~/tutorial.es.md)).
- **What to use and when, as Markdown:** Tools > Strand > Help ([English](Documentation~/guide.md), [Español](Documentation~/guide.es.md)).
- **Add an Event:** Add Component > Strand > Strand Event, or GameObject > Strand > Strand Event.
- **Debug:** Tools > Strand > Debugger shows every run while playing, the result of each step and
  Condition, and errors with where they happened. Add breakpoints from a card's ⋮ menu.
- **Modules:** Tools > Strand > Modules. Built in: Core, Unity Basics, Tween, Audio, Input and
  Save & Load ([module guides](Documentation~/modules/)).
- **Write a module:** Tools > Strand > Help > Writing Modules, and the
  [Module Registry](Documentation~/registry.md).
- **AI agents:** the Editor keeps the project's node catalog in `Library/Strand/catalog.json`. The
  [Strand MCP server](https://github.com/helix-studios-oss/helix-strand/tree/main/tools/mcp) reads it, so
  agents know every node of your modules.

Install from git: Package Manager > **+** > **Add package from git URL…** >
`https://github.com/helix-studios-oss/helix-strand.git?path=/engines/unity/com.helixstudios.strand`.

`Runtime/Core` is generated from `core/dotnet/src/Strand.Core` by `tools/unity/sync-core.py`; edit
the original, not the copy. Icons come from [Lucide](https://lucide.dev) (ISC), see
[Third Party Notices](Third%20Party%20Notices.md).

Dual-licensed under MIT or Apache 2.0, at your option.
