# Engine adapters

| Engine | Language | Uses | Milestone |
|---|---|---|---|
| [Unity](unity/com.helixstudios.strand/) | C# | `core/dotnet` | M2 ✅ |
| [Godot (.NET)](godot/) | C# | `core/dotnet` | M5 ✅ |
| [Strand Stage](stage/) (scene files, no engine) | C# | `core/dotnet` | M6 ✅ |
| [MonoGame](monogame/) | C# | `core/dotnet` + Stage | M6 ✅ |
| [LÖVE](love/) | Lua | [`core/lua`](../core/lua/) (native port) + Stage in Lua | M8 ✅ |
| [Unreal](unreal/) (preview, not yet compiled in Unreal) | C++ | [`core/cpp`](../core/cpp/) (native port) | M10 ✅ |

An adapter provides: lifecycle and Triggers, object references, time, saving and the editor.
It is "supported" when it passes the [conformance suite](../conformance/).
