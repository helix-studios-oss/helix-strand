# Catalog format v0 (`strand.catalog/0`)

A catalog lists the nodes a Host can run. Every Host MUST be able to export its catalog as JSON. Editors,
documentation, the MCP server and AI agents read this file; they never need the Host's source code.

```json
{
  "format": "strand.catalog/0",
  "nodes": [
    {
      "id": "core.control.wait-seconds@1",
      "kind": "instruction",
      "title": "Wait seconds",
      "description": "Waits a number of seconds of game or real time.",
      "icon": "timer",
      "summary": "Wait {seconds} seconds[ of {clock} time]",
      "params": [
        { "name": "seconds", "type": "number", "required": false, "default": 0 },
        { "name": "clock", "type": "enum", "required": false, "default": "game", "values": ["game", "real"] }
      ]
    }
  ]
}
```

## Top-level fields

| Field | Required | Meaning |
|---|---|---|
| `format` | yes | `strand.catalog/0` |
| `nodes` | yes | The nodes, in any order |
| `engine` | no | Engine the catalog describes, for example `unity` |
| `package` | no | Package that produced it, for example `com.helixstudios.strand` |
| `version` | no | Version of that package |

Readers MUST ignore top-level fields they do not know.

## Node fields

| Field | Required | Meaning |
|---|---|---|
| `id` | yes | NodeId, `<module>.<category>.<name>@<major>` (format §2) |
| `kind` | yes | `trigger`, `instruction`, `condition` or `signal` |
| `title` | yes | Short name, used in pickers and lists |
| `description` | no | One or two sentences on what the node does |
| `returns` | signals | Value type of a Signal |
| `icon` | no | Icon name from [Lucide](https://lucide.dev/icons) (ISC license), for example `timer` |
| `summary` | no | Sentence template that editors show as the node's title (below) |
| `deprecated` | no | Note for a node that should no longer be used, usually naming its replacement. It keeps working; editors hide it from pickers |
| `params` | yes | Parameters, in display order |

The **module** of a node is the first segment of its id, and its **category** is the second. Editors
group nodes by module and category.

## Parameter fields

| Field | Required | Meaning |
|---|---|---|
| `name` | yes | Key in the node's `params` object |
| `type` | yes | `any`, `number`, `integer`, `string`, `bool`, `enum`, `values`, `instructions`, `conditions`, `vector2`, `vector3`, `color`, `object`, `asset` |
| `required` | yes | True when the param has no default |
| `default` | no | Catalog default |
| `values` | enums | Allowed values |
| `optionLabels` | no | Display text for enum values, for example `{"le": "≤"}` |
| `label` | no | Display name; when missing, editors make the name readable (`moveSpeed` → "Move Speed") |
| `hint` | no | Editor hint (below) |
| `description` | no | Tooltip text |

## Presentation fields never change behaviour

`icon`, `summary`, `deprecated`, `label`, `optionLabels`, `hint` and `description` are presentation only. Two Hosts that
differ only in these fields MUST produce the same traces. A Host MAY omit them, and an editor MUST work
without them (falling back to `title` and the param names).

## Summary templates

A summary reads as a sentence: "Play {clip} as {channel}" shows as *Play Main Theme as Music*, with the
values highlighted.

- `{name}` is replaced by the display text of param `name`. The editor chooses that text: a literal value,
  a Signal's own summary, the name of a referenced object, `≤` for an enum with an option label, etc.
- `[ ... ]` is an optional segment. It is shown only when at least one param inside it is **not** at its
  catalog default (a Signal or a changed literal). Optional segments do not nest.
- `{{`, `}}`, `[[` and `]]` are the literal characters.
- Every `{name}` MUST name a param of the node.

Examples from `core`:

| Template | Shown as |
|---|---|
| `Wait {seconds} seconds[ of {clock} time]` | Wait **2** seconds / Wait **2** seconds of **real** time |
| `{a} {op} {b}` | **Coins** **≥** **3** |
| `Set {name}[ ({scope})] to {value}` | Set **score** to **10** / Set **hp** (**local**) to **100** |

The C# core renders templates with `Strand.Catalog.SummaryTemplate`.

## Hints

A hint asks for a specialised field. Editors that do not know a hint MUST show the normal field for the
param's type.

| Hint | Use |
|---|---|
| `multiline` | Long text |
| `variable-name` | Name of a variable; editors MAY suggest known names |
| `command-name` | Name of a command |
| `input` | Input binding such as `<Keyboard>/space` or `action/Player/Jump` |
| `audio` | Audio clip asset |
| `ease` | Easing curve name; editors MAY draw the curve |
| `layer` / `tag` | Engine layer or tag name |

Modules MAY add hints. A hint name from a module SHOULD start with the module id (`dialogue.speaker`).
