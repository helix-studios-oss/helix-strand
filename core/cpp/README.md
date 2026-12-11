# Strand C++ core

The runtime of Strand Events in C++17: document model, validation, the tick-driven interpreter, the
`core` node catalog and the engine-free half of the Tween, Input, Audio and Save modules. A port of
the [C# core](../dotnet/) that passes the whole [conformance suite](../../conformance/) (79 cases).
No dependencies; [Strand for Unreal](../../engines/unreal/) builds on it, and any C++ host can use it.

Built in CI with GCC, Clang (C++20, AddressSanitizer and UndefinedBehaviorSanitizer) and MSVC, with
warnings as errors and without RTTI, like Unreal Engine modules.

| File | Purpose |
|---|---|
| `include/strand/strand.hpp` | Everything below in one include |
| `json.hpp`, `value.hpp` | JSON that keeps key order; Strand values (null, number, bool, text, vector, list, reference) |
| `catalog.hpp` | Node descriptors, `Catalog::add`, `Catalog::addFromJson`, catalog export |
| `compiler.hpp` | Reads, validates and compiles Event documents (same paths and codes as the C# core) |
| `runtime.hpp` | `Host`, Events, runs, variables, Steps and contexts |
| `core_nodes.hpp` | `addCoreNodes`: the 35 `core.*` nodes (titles and parameters from the C# export) |
| `modules.hpp` | `tween.*`, `input.*`, `audio.*` and `save.*` behind an `Engine` interface |
| `conformance.hpp`, `tools/run_conformance.cpp` | The conformance runner |
| `tests/tests.cpp` | Host API, modules, catalogs (the Unreal catalog export equals its snapshot) |
| `tests/unreal_macros.h` | Unreal's and `windows.h`'s macros, so names that collide with them fail here |

## Build and test

```sh
cmake -S core/cpp -B build/cpp -DSTRAND_WARNINGS_AS_ERRORS=ON
cmake --build build/cpp --parallel
ctest --test-dir build/cpp --output-on-failure
```

`strand-unreal-guard` compiles the sources once more with Unreal's macros (`check`, `verify`,
`TEXT`…) and, on Windows, `windows.h` included first.

## Use it

```cpp
#include <iostream>
#include "strand/strand.hpp"

using namespace strand;

class Say : public Instruction {
public:
    Step enter(InstructionContext& ctx) override {
        std::cout << "[" << ctx.host.nameOf(ctx.args.source) << "] " << ctx.text("text") << "\n";
        return Step::next();
    }
};

int main() {
    Catalog catalog;
    addCoreNodes(catalog);
    NodeDesc say;
    say.id = "game.say@1";
    say.kind = "instruction";
    say.title = "Say";
    ParamDesc text;
    text.name = "text";
    text.type = "string";
    text.defaultValue = Json("Hello");
    say.params.push_back(text);
    say.instruction = [] { return std::unique_ptr<Instruction>(new Say()); };
    catalog.add(std::move(say));

    Host host(catalog);
    host.objectNamer = [](const Object& o) { return o.name(); };
    host.load(std::string_view(R"({
      "format": "strand.event/0", "id": "door", "name": "Door",
      "triggers": [{ "type": "core.event.on-command@1", "params": { "command": "open" } }],
      "instructions": [
        { "type": "game.say@1", "params": { "text": "Opening..." } },
        { "type": "core.control.wait-seconds@1", "params": { "seconds": 0.5 } },
        { "type": "game.say@1", "params": { "text": "Open!" } }
      ]})"), Object::named("door"));

    host.sendCommand("open");
    for (int i = 0; i < 40; i++) host.tick(1.0 / 60); // once per frame in a game
}
```

- Instructions return Steps (`Step::next()`, `Step::running()`, `Step::push("then")`…) from
  `enter`, `tick` and `child`; Conditions are `bool(NodeContext&)` and Signals `Value(NodeContext&)`.
  Errors are thrown as `StrandError` with a code.
- `Catalog::addFromJson(json, behaviours)` adds nodes from a `strand.catalog/0` file and checks that
  every node has behaviour and every behaviour has a node, so an engine shows the same nodes as the
  other engines.
- `host.objectResolver`, `host.objectNamer` and `host.logHandler` connect the Host to your objects
  and your log; `host.onRunFailed` reports runs that end with an error.
- The modules need an `Engine` (transforms, input, sounds, save files): implement it and call
  `modules::install(host, engine)`.

The C++ sources are kept in step with the Unreal plugin by `python3 tools/cpp/sync.py` (CI checks
it); the catalog data comes from the C# export (`engines/stage/catalog/stage.catalog.json`) and the
Unreal catalog (`engines/unreal/catalog/unreal.catalog.json`).
