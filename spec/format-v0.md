# Event document format — v0 (draft)

An Event document is a UTF-8 JSON file, conventionally named `<name>.strand.json`.
Its JSON Schema is [schema/event-v0.schema.json](schema/event-v0.schema.json).

## 1. Event

```json
{
  "format": "strand.event/0",
  "id": "5f0c3d1e-3c1b-4c7e-9a43-2f0e1c9b7a10",
  "name": "Door",
  "note": "Opens when the player has the key",
  "enabled": true,
  "reentry": { "policy": "ignore" },
  "triggers": [ ],
  "instructions": [ ]
}
```

| Field | Required | Type | Meaning |
|---|---|---|---|
| `format` | yes | string | Always `strand.event/0` for this version |
| `id` | yes | string | Stable identifier of the Event (a UUID is recommended) |
| `name` | no | string | Human-readable name |
| `note` | no | string | Free text shown by editors |
| `enabled` | no | boolean | Initial enabled state. Default `true` |
| `reentry` | no | object | What happens when a run is requested while another is active. See [execution §4](execution-v0.md#4-run-requests-and-reentry). Default `{ "policy": "ignore" }` |
| `triggers` | yes | array of Node | The Event's Triggers. May be empty |
| `instructions` | yes | array of Node | The root list. May be empty |

`reentry` has `policy` (`ignore`, `restart`, `queue` or `parallel`) and an optional `limit`
(integer ≥ 1). Defaults: `queue` limit 1 (queued requests), `parallel` limit 4 (concurrent runs).

## 2. Node

Triggers, Instructions, Conditions and Signals share one shape:

```json
{
  "type": "core.control.wait-seconds@1",
  "key": "wait-door",
  "enabled": true,
  "breakpoint": false,
  "note": "Give the animation time",
  "params": { "seconds": 1.5 }
}
```

| Field | Required | Type | Meaning |
|---|---|---|---|
| `type` | yes | NodeId | Which node this is |
| `key` | no | string | Stable key, unique in the document, used by editors and debuggers |
| `enabled` | no | boolean | Default `true`. Disabled nodes keep their configuration but do not run |
| `breakpoint` | no | boolean | Default `false`. Pause point for debuggers (execution §11.1); no effect on semantics |
| `note` | no | string | Free text |
| `negate` | no | boolean | Conditions only. Default `false`. Inverts the result |
| `params` | no | object | Parameter name → Value. Missing parameters take their catalog default |

Signals used as values have the shorter shape `{ "signal": NodeId, "params": { … } }`.

### 2.1 NodeId

`<namespace>.<category>.<name>@<major>`, all lowercase, words separated by `-`.
Examples: `core.control.if@1`, `core.compare.number@1`, `quest.state.is-completed@2`.

- The namespace `core` is reserved for nodes defined by this specification.
- A breaking change to a node creates a new major. Documents keep the major they were written with.
- Adding an optional parameter with a default is not a breaking change.

## 3. Values

The type of a parameter comes from the node catalog. A Value is one of:

| Form | Example | Used for |
|---|---|---|
| Literal | `true`, `2.5`, `"hello"`, `null` | `bool`, `number`, `integer`, `string`, enums, `any` |
| Vector literal | `[1, 2]`, `[1, 2, 3]`, `[0, 0, 0, 1]` | `vector2`, `vector3`, `quaternion` (x, y, z, w) |
| Color literal | `"#FF8800"`, `"#FF880080"` | `color` |
| Signal | `{ "signal": "core.math.add@1", "params": { "a": 1, "b": 2 } }` | any typed parameter |
| Asset reference | `{ "asset": "sfx/door-open" }` | `asset`; resolved by the Host |
| Object reference | `{ "object": "Level/Door" }` | `object`; resolved by the Host |
| Node list | `[ Node, Node ]` | `instructions`, `conditions` |
| Value list | `[ Value, Value ]` | `values` |

Numbers are IEEE 754 double precision. `integer` parameters are numbers truncated toward zero when
read.

## 4. Paths

Traces, debuggers and tools address a node with a path: segments separated by `/`, starting with a
root list (`triggers` or `instructions`), then alternating index and parameter name.

```
instructions/0             first root Instruction
instructions/0/then/2      third Instruction inside the "then" list of the first one
instructions/3/conditions/0
```

## 5. Unknown fields

Readers MUST preserve fields they do not understand when rewriting a document and MAY warn about
them. Fields starting with `x-` are reserved for tools and are never an error.

## 6. Validation

A document is valid when it matches the JSON Schema and passes the catalog checks below. A Host
MUST NOT load an invalid Event and SHOULD report every problem with its path and code.

| Code | Problem |
|---|---|
| `invalid-format` | `format` is not `strand.event/0` |
| `unknown-node` | A `type` or `signal` is not in the catalog |
| `unknown-parameter` | A parameter is not defined by the node (parameters starting with `x-` are ignored) |
| `missing-parameter` | A parameter without a catalog default is missing |
| `invalid-value` | A value does not fit its parameter (see below) |

A value fits its parameter when:

- **Literals:** `number` and `integer` take a number, `string` a string, `bool` a boolean, an enum
  one of its listed values. `any` takes a literal, a vector literal (an array of numbers) or an
  asset or object reference. `values` takes an array whose items fit `any`. `instructions` and
  `conditions` take an array of Nodes, which are checked in turn. Engine types: `vector2` and
  `vector3` take an array of 2 or 3 numbers, `color` a `#RRGGBB` or `#RRGGBBAA` string, `object`
  and `asset` null or a reference of that kind (null means the Event's owner for object parameters).
- **Signals:** the signal's return type is compatible with the parameter: equal types, `any` on
  either side, `number` for `integer`, or `string` for an enum. A signal's own parameters are
  checked like a node's, with paths under the parameter (`instructions/0/text/a`).

Values produced by Signals at run time are checked again when read; a mismatch ends the run with
error `invalid-value`.
