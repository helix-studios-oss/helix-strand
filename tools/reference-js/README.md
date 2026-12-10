# Reference interpreter (JavaScript)

A small, readable implementation of the [v0 specification](../../spec/), used to validate the spec
itself and the [conformance suite](../../conformance/). It favors clarity over speed and is **not** the
product runtime: that is the C# core (`core/dotnet`) and the native ports.

Requires Node.js 18 or newer. No dependencies.

```
node tools/reference-js/run-conformance.mjs [casesDir]
```

`strand-ref.mjs` exports:

| Export | Purpose |
|---|---|
| `Host` | Clocks, variables, loaded Events and `tick(dt, realDt)` |
| `validate(doc)` | Catalog-level validation; returns a list of `{ path, message }` |
| `runCase(case)` | Runs one conformance case and returns `{ pass, failures, observed }` |
| `instructions`, `conditions`, `signals`, `triggers` | The `core` catalog |

When the interpreter and the spec disagree, the spec wins: fix the interpreter, or open an RFC.
