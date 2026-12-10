# Contributing to Strand

Thanks for helping! A few rules keep the project healthy and legally clean.

## 1. Clean-room policy (mandatory)

Strand is written from scratch from its own [specification](spec/).

- **Never** contribute code, assets, icons, texts or documentation copied, translated or adapted from
  proprietary products, including decompiled code.
- Do not keep proprietary source code open as a reference while writing Strand code.
- If you use AI agents, do not give them proprietary source code as context.
- Concepts, workflows and generic names (Event, Trigger, Inventory, Quest…) are fine.
  Third-party brand names and logos are not.

When in doubt, describe the behavior you want in an issue first.

## 2. Developer Certificate of Origin (DCO)

Every commit must be signed off, certifying that you wrote it or have the right to submit it under
the project's licenses ([DCO 1.1](https://developercertificate.org/)):

```
git commit -s -m "Add wait-frames instruction"
```

## 3. Licensing

By contributing you agree that your contribution is dual-licensed under MIT and Apache 2.0, like the
rest of the project.

## 4. Changing the format or the semantics

The [specification](spec/) is the source of truth. Changes to the document format or to execution
semantics need an RFC in `spec/rfcs/` and new or updated cases in `conformance/`.

## 5. Adding a node

1. Pick a stable ID: `<namespace>.<category>.<name>@<major>` (e.g. `core.control.wait-frames@1`).
2. Describe it in the node catalog (title, description, parameters, result, engines).
3. Add conformance cases if its behavior is engine-independent.
4. Implement it in each engine you can; mark the others as missing in the catalog.

Breaking changes to a node create a new major version (`@2`); the old one keeps working.

## 6. Style

- Code and docs in English.
- Keep nodes small: one behavior per node.
- Titles read as sentences ("Wait 2 seconds", "If has key").
