# Conformance suite

Each file in `cases/` is one test: an Event document, a script of inputs and the trace a conforming
Host must produce. Every Host (the C# core, the Lua and C++ ports, any future runtime) runs the same
cases. The format is defined by [conformance-case-v0.schema.json](../spec/schema/conformance-case-v0.schema.json).

## Anatomy of a case

```json
{
  "id": "control/exit-is-list-local",
  "spec": "0",
  "title": "Exit ends only the current list",
  "event": { "format": "strand.event/0", "id": "case:…", "triggers": [ … ], "instructions": [ … ] },
  "vars": { "global": { "n": 0 } },
  "steps": [ { "command": "go" }, { "tick": 0.5, "times": 2 } ],
  "observe": [ "log", "run-end" ],
  "expect": [ { "ev": "log", "text": "a" }, { "ev": "log", "text": "c" }, { "ev": "run-end", "status": "completed" } ]
}
```

## How a runner executes a case

1. Create a fresh Host with `time`, `realTime` and `frame` at 0.
2. Assign the variables in `vars` (they define each variable's type).
3. Load `event`. If it is enabled, it is enabled now (so `on-start` Triggers fire here).
4. Apply `steps` in order:

   | Step | Meaning |
   |---|---|
   | `{ "command": name, "target"?, "params"? }` | Deliver a command; fires matching `core.event.on-command@1` Triggers |
   | `{ "tick": dt, "real"?: realDt, "times"?: n }` | Run `n` ticks (default 1) with game delta `dt` and real delta `realDt` (default `dt`) |
   | `{ "enable": true }` / `{ "disable": true }` | Enable or disable the Event |
   | `{ "stop": true }` | Stop the Event's runs |
   | `{ "set": { "scope"?, "name", "value" } }` | Assign a variable from outside (scope defaults to `global`) |

5. Keep only the trace events whose `ev` is listed in `observe`.
6. The case passes when the kept events and `expect` have the same length and each expected entry
   matches the event at the same position. An expected entry matches when every field it lists is
   equal to the event's field; fields it does not list are ignored. An empty `expect` means no
   observed event may occur.

## Validation cases

A case with `expectProblems` checks validation instead of execution: the runner validates `event`
against the catalog rules of [format §6](../spec/format-v0.md#6-validation), and the case passes when
the problems found and the expected ones match one to one, in any order, by `path` and `code`. These
documents may be invalid on purpose, so they are not checked against the event schema.

## Writing cases

- One behavior per case, named `<area>/<what-it-checks>`.
- Prefer deltas that are exact in binary floating point (`0.5`, `0.25`, `1`).
- Observe as little as needed, so a case does not break when unrelated trace events are added.
- A change to the semantics needs an RFC and updated cases in the same pull request.

## Running

```
node tools/reference-js/run-conformance.mjs          # all cases
VERBOSE=1 node tools/reference-js/run-conformance.mjs  # also print the observed trace of failures
python3 tools/schema-check/check.py                  # validate cases against the JSON Schemas
dotnet test core/dotnet/Strand.sln                    # the C# core
luajit core/lua/run-conformance.lua                   # the Lua core (also lua5.1 to lua5.4)
cmake -S core/cpp -B build/cpp && cmake --build build/cpp && ctest --test-dir build/cpp   # the C++ core
```
