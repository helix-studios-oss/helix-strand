# Engine adapters

| Engine | Language | Uses | Milestone |
|---|---|---|---|
| [Unity](unity/com.helixstudios.strand/) | C# | `core/dotnet` | M2 ✅ |
| [Godot (.NET)](godot/) | C# | `core/dotnet` | M5 ✅ |
| MonoGame | C# | `core/dotnet` | M6 |
| LÖVE | Lua | native port of the spec | M8 |
| Unreal | C++ | native port of the spec | M10 |

An adapter provides: lifecycle and Triggers, object references, time, saving and the editor.
It is "supported" when it passes the [conformance suite](../conformance/).
