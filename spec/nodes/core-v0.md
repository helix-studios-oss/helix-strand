# Core node catalog — v0 (draft)

The `core` namespace holds engine-independent nodes that every Host MUST implement. Engine nodes
(physics, animation, UI…) are defined by each adapter with their own catalogs.

Notation: **Enter** and **Tick** describe what the node does when entered and on each resume.
"Finish R" means the node finishes with result R. Unless stated, results are `{ ok: true, jump: next }`.
Parameters marked *list* hold Nodes.

## Triggers

| NodeId | Params | Fires |
|---|---|---|
| `core.lifecycle.on-start@1` | — | Once, the first time the Event is enabled |
| `core.lifecycle.on-tick@1` | — | At the end of every tick (step 3 of the tick) |
| `core.event.on-command@1` | `command`: string | When the Host delivers a command with that name. Target and params come from the command |
| `core.variables.on-change@1` | `scope`: enum `global`/`local` (default `global`), `name`: string | At the next tick after the variable changes (execution §13.1). Params `previous` and `value` |

## Instructions — control flow

| NodeId | Params | Behavior |
|---|---|---|
| `core.control.if@1` | `conditions`: *list*, `then`: *list* | Enter: if the Conditions pass, push `then`, and on `done` finish `{ ok: true }`. Otherwise finish `{ ok: false }` |
| `core.control.else-if@1` | `conditions`: *list*, `then`: *list* | Enter: if `prev.ok`, finish `{ ok: true }` without evaluating. Otherwise behave like If |
| `core.control.else@1` | `then`: *list* | Enter: if `prev.ok`, finish `{ ok: true }`. Otherwise push `then`, and on `done` finish `{ ok: true }` |
| `core.control.while@1` | `conditions`: *list*, `body`: *list* | Enter and after each `done`/`continue` of `body`: if the Conditions pass, push `body`; otherwise finish. On `break`, finish |
| `core.control.repeat@1` | `count`: integer, `body`: *list* | Reads `count` on Enter (≤ 0 means no iterations). Pushes `body` `count` times; `break` ends the loop, `continue` goes to the next iteration |
| `core.control.exit@1` | `conditions`: *list* (default empty) | If the Conditions pass, finish `{ ok: true, jump: exit }`; else finish normally |
| `core.control.restart@1` | `conditions`: *list* (default empty) | If the Conditions pass, finish `{ ok: true, jump: restart }`; else finish normally |
| `core.control.break@1` | `conditions`: *list* (default empty) | If the Conditions pass, finish `{ ok: true, jump: break }`; else finish normally |
| `core.control.continue@1` | `conditions`: *list* (default empty) | If the Conditions pass, finish `{ ok: true, jump: continue }`; else finish normally |
| `core.control.stop@1` | `conditions`: *list* (default empty) | If the Conditions pass, finish `{ ok: true, jump: stop }` (ends the run); else finish normally |

## Instructions — waiting

| NodeId | Params | Behavior |
|---|---|---|
| `core.control.wait-seconds@1` | `seconds`: number, `clock`: `game` \| `real` (default `game`) | Enter: read `seconds` and the start time. If `seconds` ≤ 0, finish at once. Otherwise suspend. Tick: finish when `now − start ≥ seconds − 1e-9` |
| `core.control.wait-frames@1` | `frames`: integer | Enter: if `frames` ≤ 0, finish at once; otherwise suspend. Tick: finish when `frame − startFrame ≥ frames` |
| `core.control.wait-until@1` | `conditions`: *list* | Enter and Tick: finish when the Conditions pass; otherwise suspend |
| `core.control.wait-while@1` | `conditions`: *list* | Enter and Tick: finish when the Conditions fail; otherwise suspend |

## Instructions — data and debug

| NodeId | Params | Behavior |
|---|---|---|
| `core.variables.set@1` | `scope`: `global` \| `local` (default `global`), `name`: string, `value`: any | Assign the variable (§13 of the execution spec) |
| `core.debug.log@1` | `text`: any, `level`: `info` \| `warning` \| `error` (default `info`) | Emit `log` with `text` converted to text |

## Conditions

| NodeId | Params | True when |
|---|---|---|
| `core.logic.true@1` | — | Always |
| `core.logic.false@1` | — | Never |
| `core.logic.is-true@1` | `value`: bool | `value` is true |
| `core.logic.all@1` | `conditions`: *list* | All pass (empty: true) |
| `core.logic.any@1` | `conditions`: *list* | At least one passes (empty: false) |
| `core.compare.number@1` | `a`: number, `op`: `eq` \| `ne` \| `lt` \| `le` \| `gt` \| `ge`, `b`: number | `a op b` |
| `core.compare.text@1` | `a`: string, `op`: `eq` \| `ne` \| `contains`, `b`: string | `a op b` (ordinal comparison) |

## Signals

| NodeId | Params | Return type | Returns |
|---|---|---|---|
| `core.variables.get@1` | `scope` (default `global`), `name`: string | any | The variable's value |
| `core.math.add@1` | `a`, `b`: number | number | `a + b` |
| `core.math.subtract@1` | `a`, `b`: number | number | `a − b` |
| `core.math.multiply@1` | `a`, `b`: number | number | `a × b` |
| `core.text.concat@1` | `parts`: values | string | The parts converted to text and joined |
| `core.args.param@1` | `name`: string | any | The run's named param, or `null` |
| `core.time.now@1` | `clock`: `game` \| `real` (default `game`) | number | Current time in seconds |
| `core.time.frame@1` | — | number | Current frame |

## Parameter defaults

Parameters without a stated default are required: `core.event.on-command@1` `command`, `core.variables.on-change@1` `name`,
`core.variables.set@1` `name`, `core.variables.get@1` `name` and `core.args.param@1` `name`.
Other defaults: lists `[]`, numbers `0`, text `""`, bool `false`, `core.debug.log@1` `text` `""`,
`core.variables.set@1` `value` `null`, `core.control.wait-frames@1` `frames` `1`, enums as listed.
