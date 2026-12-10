# Strand C# core

Engine-independent runtime for Strand Events: document model, validation, the tick-driven
interpreter and the `core` node catalog. Targets .NET Standard 2.1 with no dependencies, so Unity,
Godot .NET and MonoGame can all use it.

| Project | Purpose |
|---|---|
| `src/Strand.Core` | The runtime (`Host`, `EventInstance`, `Run`), catalog, validator and core nodes |
| `src/Strand.Conformance` | Runs the conformance cases against the core (also usable in engines) |
| `src/Strand.Cli` | `strand conformance`, `strand validate`, `strand catalog`, `strand run` |
| `tests/Strand.Core.Tests` | xUnit tests, including every conformance case |

The library targets .NET Standard 2.1; the CLI and the tests need the .NET 10 SDK.

```
dotnet test core/dotnet/Strand.sln
dotnet run --project core/dotnet/src/Strand.Cli -- conformance
```

## Using it

```csharp
var host = new Host();                                  // core catalog
var ev = host.Load(File.ReadAllText("door.strand.json"), owner: door);
ev.SendCommand("open");
host.Tick(deltaTime);                                   // once per frame
```

## Writing a node

```csharp
sealed class Countdown : Instruction
{
    long left;                                          // one instance per activation
    protected override Step Enter(InstructionContext ctx) { left = ctx.Integer("from"); return Step.Running; }
    protected override Step Tick(InstructionContext ctx) => --left > 0 ? Step.Running : Step.Next;
}

catalog.Add(NodeDescriptor.Instruction("game.timing.countdown@1", "Countdown",
    () => new Countdown(), ParamDescriptor.Integer("from", 3)));
```

Conditions and Signals are stateless: `NodeDescriptor.ForCondition(id, title, ctx => …)` and
`NodeDescriptor.ForSignal(id, title, ParamType.Number, ctx => Value.FromNumber(…))`.
