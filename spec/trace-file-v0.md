# Trace file v0 (`strand.trace/0`)

A trace file stores a recording of a play session: the Events that ran and what they did, in the
order it happened. Debuggers save it (the Unity Debugger writes `Library/Strand/trace.json` when
Play mode ends) and tools read it (the MCP server's `trace_read`). It is a tooling format: Hosts
are not required to write it.

```json
{
  "format": "strand.trace/0",
  "engine": "unity",
  "saved": "2026-12-10T22:35:06Z",
  "dropped": 0,
  "events": [
    { "key": 1, "object": "Door", "name": "Open the door", "id": "door",
      "runs": { "started": 1, "completed": 0, "stopped": 0, "canceled": 0, "errors": 1, "dropped": 0 },
      "lastError": "instructions/2: Undefined variable: global.tries",
      "document": { "format": "strand.event/0", "id": "door", "…": "…" } }
  ],
  "entries": [
    { "e": 1, "ev": "run-start", "t": 0, "f": 0, "run": 1 },
    { "e": 1, "ev": "check", "t": 0, "f": 0, "run": 1, "path": "instructions/0/conditions/0", "type": "core.compare.number@1", "ok": false },
    { "e": 1, "ev": "exit", "t": 0, "f": 0, "run": 1, "path": "instructions/0", "ok": false, "jump": "next" },
    { "e": 1, "ev": "run-end", "t": 0, "f": 0, "run": 1, "status": "error", "reason": "undefined-variable",
      "path": "instructions/2", "text": "Undefined variable: global.tries" }
  ]
}
```

| Field | Meaning |
|---|---|
| `engine` | The Host that recorded it, for the node catalog to use when reading it |
| `saved` | When it was written (UTC, ISO 8601) |
| `dropped` | Entries recorded before the first one kept (recorders keep the most recent ones) |
| `events` | Every Event loaded during the session: `key` (used by entries as `e`), the object it belongs to, its name and id, run counts, the last error, and the document as it was loaded |
| `entries` | Trace events ([execution §11](execution-v0.md#11-trace)) with `e`, plus `check` events (§11.1) and two extras below |

Extra entry kinds and fields:

- `held`: a run was held before an Instruction (`path`, `type`) by a breakpoint or a step.
- `run-start` MAY have `target`: the name of the run's Target.
- `run-end` with status `error` MAY have `path` (the node that failed) and `text` (what went wrong).

Paths point into the Event's `document`, so readers can show each step as its sentence.
