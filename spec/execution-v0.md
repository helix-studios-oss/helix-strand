# Execution semantics — v0 (draft)

This document defines how a Host runs Event documents. Two conforming Hosts given the same document
and the same inputs MUST produce the same trace (§11).

## 1. Model in one paragraph

A Trigger requests a **run**. A run walks its **list** of Instructions from top to bottom with a
program counter. Each Instruction finishes with a **result** (`ok` and a `jump`) that tells the list
where to go next. An Instruction can finish at once or **suspend** until a later tick. Instructions
with nested lists (If, While…) push a child list. A run is a stack of lists, advanced by the Host's
**ticks**, without threads or engine-specific async.

## 2. Clocks and ticks

The Host keeps, per world: `time` (game time, seconds), `realTime` (unscaled seconds) and `frame`
(tick count). All start at 0.

On each tick the Host MUST, in order:

1. Advance `time += dt`, `realTime += realDt` and `frame += 1`.
2. **Resume** every run that was suspended before this tick began, in ascending order of run start.
   A run that suspends during tick N is resumed for the first time in tick N+1.
3. **Dispatch variable changes** (§13.1): fire `core.variables.on-change@1` Triggers.
4. Fire `core.lifecycle.on-tick@1` Triggers of enabled Events, in document order.
5. Let modules do their per-frame work (senses, timers). The C# core raises `Host.Ticked` here.
   Triggers that modules fire at this point start their runs immediately (§4).

Triggers caused by the engine (collisions, input…) may request runs at any moment; those runs start
immediately (§4).

## 3. Event lifecycle

- **Enable:** Triggers are armed. The first time an Event is enabled, its
  `core.lifecycle.on-start@1` Triggers fire.
- **Disable:** Triggers are disarmed, queued requests are discarded and every active run is canceled
  with reason `disabled` (§9).
- **Stop** (requested by the Host or an editor): queued requests are discarded and every active
  run is canceled with reason `stopped`. The Event stays enabled.
- **Destroy:** like Disable, with reason `destroyed`.

Disabled Triggers (`"enabled": false`) never fire.

## 4. Run requests and reentry

A Trigger fires with Args: **Source** (the Event's owner), **Target** (the other object involved, or
none) and named **params**. Each enabled Trigger that fires makes one request, in document order.
A request on a disabled Event is ignored.

| Policy | If no run is active | If a run is active |
|---|---|---|
| `ignore` (default) | Start a run | Drop the request |
| `restart` | Start a run | Cancel all active runs (reason `restart`), then start a run |
| `queue` | Start a run | Queue the request if fewer than `limit` are queued (default 1), else drop it. When a run ends for any reason, the oldest queued request starts immediately |
| `parallel` | Start a run | Start a run if fewer than `limit` are active (default 4), else drop it |

Starting a run assigns the next run number of that Event (1, 2, 3…) and executes it synchronously
until it suspends or ends (§5). Requests that are dropped or queued emit `request-dropped` or
`request-queued`.

## 5. Running a list

Each list has a program counter `pc` (starts at 0) and a previous result `prev` (starts as
`ok = true`). While the run is active:

1. If `pc` is outside the list, the list ends with outcome `done` (§7).
2. Let `node` be the item at `pc`.
3. If `node` is disabled: emit `skip`, set `prev = { ok: prev.ok, jump: next }`, `pc += 1`, repeat.
4. Emit `enter` and call the node's **Enter**. The node then either:
   - **finishes** with a result → emit `exit`, set `prev` to it and apply its jump (§6);
   - **suspends** → the run yields until a later tick, when the Host calls the node's **Tick**, which
     again finishes, suspends or pushes;
   - **pushes** a child list → the child list runs (from step 1). When it ends, the node is told the
     list's outcome and again finishes, suspends or pushes.

Nodes read `prev` through their context; this is how Else If and Else work.

### 5.1 Running one node of a list

A node may push **one node** of a child list instead of the whole list (a menu runs the option the
player chose). That node runs as a list of its own whose range is just that item: `pc` starts at its
index, step 1 ends the list when `pc` leaves the range, `restart` goes back to that node, and the
node's path is its place in the full list (`…/options/2`). Everything else is as in §5. Before it
chooses, a node may read the parameters of the nodes in a child list, and evaluate their Conditions,
without running them.

## 6. Results and jumps

A result is `{ ok: boolean, jump }`, where `jump` is one of:

| Jump | Effect on the current list |
|---|---|
| `next` | `pc += 1` |
| `restart` | `pc` = the start of the list (0, or the node's index in §5.1), `prev = { ok: true }` |
| `exit` | The current list ends with outcome `done` |
| `break` | The current list ends with outcome `break` |
| `continue` | The current list ends with outcome `continue` |
| `stop` | The current list ends with outcome `stop` |

`exit` only ends the **current** list. To end the whole run, use `stop`.

## 7. List outcomes and propagation

When a child list ends, its parent node receives the outcome:

- `done`: the node continues according to its own rules (an If finishes `{ ok: true, jump: next }`,
  a While evaluates its Conditions again…).
- `break` / `continue`: loops consume them (end the loop / start the next iteration). Any other
  node MUST finish with that same jump, propagating it outward.
- `stop`: every node MUST finish with jump `stop`.

When the **root** list ends, the run ends: status `stopped` if the outcome is `stop`, otherwise
`completed` (a `break` or `continue` that reaches the root acts as `exit`).

## 8. Conditions

A Condition list is evaluated left to right with AND semantics and short-circuit. An empty list is
true. A disabled Condition counts as true. `negate` inverts the result of an enabled Condition.
Conditions are synchronous and SHOULD NOT have side effects. OR is expressed with
`core.logic.any@1`.

## 9. Cancellation

To cancel a run with a reason, the Host MUST visit the active nodes of the run from the innermost to
the outermost, call each node's **Cancel** and emit `cancel` for it. Then the run ends with status
`canceled` and the reason (`disabled`, `stopped`, `destroyed`, `restart`). A canceled run never
resumes.

## 10. Errors and the synchronous budget

- If a node fails while running, the run ends with status `error` and a reason code: `invalid-value`
  (a value read at run time does not fit its parameter), `undefined-variable`, `type-mismatch`,
  `budget-exceeded` (below) or `exception` (a node implementation failed unexpectedly; Hosts SHOULD
  report the details to the developer). Other runs are not affected.
- A run MUST NOT take more than **10 000** node steps in one synchronous stretch (from a start or
  a resume until it suspends or ends). A node step is one call to a node's Enter, or one delivery of
  a child list's outcome to its node. Exceeding it ends the run with status `error`, reason
  `budget-exceeded`. This catches infinite loops without a wait, including loops whose body is empty.

## 11. Trace

Hosts MUST be able to emit a trace of the following events. Every event has `ev`, `t` (game time)
and `f` (frame); run events also have `run`.

| `ev` | Extra fields | When |
|---|---|---|
| `run-start` | — | A run starts |
| `run-end` | `status` (`completed`, `stopped`, `canceled`, `error`), `reason` | A run ends |
| `request-dropped` | `reason` (`busy`) | A request is dropped |
| `request-queued` | — | A request is queued |
| `enter` | `path`, `type` | A node is entered |
| `exit` | `path`, `ok`, `jump` | A node finishes |
| `skip` | `path` | A disabled node is skipped |
| `cancel` | `path` | An active node is canceled |
| `log` | `text`, `level` | `core.debug.log@1` runs |
| `check` | `path`, `type`, `ok` | A Condition is evaluated (optional, §11.1) |

The trace is the contract checked by the [conformance suite](../conformance/).

### 11.1 Debugging aids

These are optional and off by default. They never appear in conformance traces, and a Host behaves
exactly as above while they are off.

- **Condition checks.** A Host MAY emit `check` events (`path`, `type`, `ok`) each time a Condition
  is evaluated, with its result after `negate`. `path` is the Condition's document path
  (`instructions/1/conditions/0`). Disabled Conditions are not checked (§6).
- **Watching one Event.** A Host MAY trace only some Events, so an editor can watch one cheaply.
- **Breakpoints.** A debugging Host MAY **hold** a run before an Instruction starts, for example
  one whose `breakpoint` is true (format §3) or every Instruction while stepping. The node has
  not started (no `enter`), the run stays active and keeps its place, and reentry treats it as
  running. When the debugger resumes it, the node starts on the next tick. Canceling a held run
  ends it like any other run. Holding changes timing, so traces recorded with breakpoints may
  differ from traces without them.
- **Error location.** When a run ends with an error, a Host SHOULD report the path of the node
  that failed and a message, for example `instructions/1/then/0: undefined variable 'missing'`.

## 12. Text conversion

When a value is converted to text: numbers use the ECMAScript `Number::toString` algorithm (`1`,
`0.5`, `1e+21`), booleans are `true`/`false`, `null` is `null`, vectors are `(x, y, z)` with the same
number format, strings are unchanged.

## 13. Variables (v0)

The Host provides two variable scopes: `global` (shared by all Events) and `local` (per Event owner).
A variable is created by its first assignment and keeps that type (`number`, `string`, `bool`,
vector). Assigning a value of another type ends the run with error `type-mismatch`. Reading an
undefined variable ends the run with error `undefined-variable`.

### 13.1 Change notifications

An assignment that gives a variable a different value (same type and same content), or creates it, is a
**change**. The Host collects changes and dispatches them at step 3 of the next tick:

- One dispatch per variable per tick, in the order of each variable's first change. The run gets
  the params `previous` (the value before the first change of that tick, or null for a new variable)
  and `value` (the latest value).
- A variable whose latest value equals `previous` is not dispatched.
- A dispatch reaches an Event only if the Event was loaded before the variable's latest assignment.
  So initial values written by the Host before loading never fire on-change.
- A local variable only reaches Events whose owner is the variable's owner.
- Within an Event, every enabled `core.variables.on-change@1` Trigger whose `scope` and `name` match
  requests a run (§4), in document order.
- Changes made by runs started during a dispatch are delivered at the next tick, so a chain of
  changes advances one step per tick and cannot loop inside one tick.

