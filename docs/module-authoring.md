# Writing a Strand module (Unity)

This guide builds a module from an empty folder to a package in the [Module Registry](registry.md).
The complete example, guide pages included, is in [`modules/example-lights/unity`](../modules/example-lights/unity): a
**Lights** module with one node of each kind and a custom Inspector field. It compiles as is.

You need to know C# and Unity packages. You do not need to know how the Strand interpreter works:
a module only describes nodes and implements small classes.

## 1. Layout

```
com.example.strand.lights/
├── package.json                  Unity package (UPM)
├── strand-module.json            Strand manifest (registry.md §3)
├── strand-guide.json             Guide pages for your nodes (§10), optional
├── strand-guide.es.json          Translations, optional
├── README.md                     The module's guide ("docs" in the manifest)
├── LICENSE
├── Runtime/
│   ├── Example.Strand.Lights.asmdef
│   └── LightsModule.cs           IStrandNodeProvider + node classes
└── Editor/                       Optional
    ├── Example.Strand.Lights.Editor.asmdef
    ├── FlickerRateField.cs       Custom Inspector fields
    └── StrandIcons/*.png         Icons Strand does not ship (§9)
```

**package.json** depends on Strand:

```json
{
  "name": "com.example.strand.lights",
  "version": "1.0.0",
  "displayName": "Strand Lights (example module)",
  "unity": "2022.3",
  "dependencies": { "com.helixstudios.strand": "0.7.0-preview.1" }
}
```

**The runtime asmdef** references `HelixStudios.Strand.Core` and `HelixStudios.Strand.Unity`. The
Editor asmdef also references `HelixStudios.Strand.Editor` and your runtime assembly, and includes
only the Editor platform. Optional packages (the Input System, uGUI…) go in `versionDefines`, as the
Input and Tween modules do, so your module compiles without them.

**strand-module.json** is described in [registry.md §3](registry.md#3-the-manifest-strand-modulejson).
The id you choose there (`lights`) is the prefix of every node.

## 2. The provider

Strand finds every class that implements `IStrandNodeProvider` and has a public parameterless
constructor, in any assembly. It calls `AddNodes` once when the catalog is built.

```csharp
using Strand.Catalog;
using Strand.Runtime;
using Strand.Unity;
using Strand.Values;
using UnityEngine;
using static Strand.Catalog.ParamDescriptor;   // Number(), Object(), Enum()…

public sealed class LightsModule : IStrandNodeProvider
{
    public void AddNodes(NodeCatalog catalog)
    {
        catalog.Add(NodeDescriptor.Instruction("lights.light.switch@1", "Switch light", () => SwitchLight.Shared,
                Object("target"), Enum("state", "on", "on", "off"))
            .WithDescription("Turns the Light on the target (or its children) on or off.")
            .WithIcon("lightbulb")
            .WithSummary("Turn {target} {state}"));
    }
}
```

> With `using static ParamDescriptor` and `using UnityEngine`, the names `Object`, `Vector3` and
> `Color` mean the parameter factories. Write `UnityEngine.Object.Destroy`,
> `UnityEngine.Vector3.Lerp` and so on for the Unity types.

### Node ids

`<module>.<group>.<name>@<version>`, all lowercase with `-`: `lights.light.flicker@1`,
`inventory.item.add@1`. The group is a noun that sorts nodes in the menus (`transform`, `item`,
`channel`). The version starts at 1 and only goes up when the behavior changes in a way that would
break saved Events (registry.md §3).

### Parameters

| Factory | Type in the Inspector | Read with |
|---|---|---|
| `Number("speed", 1)` | number | `ctx.Number("speed")` |
| `Integer("count", 3)` | whole number | `ctx.Integer("count")` |
| `String("name", "")` | text | `ctx.Text("name")` |
| `Bool("loop", false)` | toggle | `ctx.Bool("loop")` |
| `Enum("mode", "wait", "wait", "continue")` | dropdown (default first, then the values) | `ctx.Enum("mode")` |
| `Vector2("dir")`, `Vector3("offset", 0, 1, 0)` | vector | `ctx.Vector("offset")` (a list of numbers) |
| `Color("tint", "#FFFFFF")` | color | `ctx.Color("tint")` (`#RRGGBB` text) |
| `Object("target")` | Self / Target / Object… | `Targets.GameObject(ctx, "target")` |
| `Asset("clip")` | asset field | `Targets.Asset<AudioClip>(ctx, "clip")` |
| `Any("value", null)` | any value | `ctx.Any("value")` |
| `Instructions("then")`, `Conditions("when")` | nested lists | `Step.Push("then")`, `ctx.Check("when")` |

A parameter with a `null` default is **required**: the validator reports `missing-parameter` when an
Event leaves it empty. Every value parameter can also take a Signal instead of a literal; `ctx.*`
evaluates it for you.

### Presentation

Strand's Inspector shows each node as one sentence with an icon. Give every node:

| Method | Example | Used for |
|---|---|---|
| `WithDescription` | "Turns the light on and off at random…" | Tooltips, the picker, the catalog export, agents |
| `WithIcon` | `"zap"` | A [Lucide](https://lucide.dev) icon name |
| `WithSummary` | `"Flicker {target} for {seconds} s[ {mode}]"` | The sentence in the Inspector |
| `WithLabel` (param) | `Number("seconds").WithLabel("Duration")` | Field label |
| `WithHint` (param) | `.WithHint("audio")` | A special field (§7) |
| `WithOptionLabel` (enum) | `.WithOptionLabel("wait", "and wait")` | How a value reads in the sentence and dropdown |
| `WithDeprecated` | `"Use lights.light.switch@2."` | Hides the node from menus, shows OLD on existing ones |

Summary templates (`spec/catalog-v0.md`): `{param}` shows the value; `[ … ]` is shown only when a
parameter inside it is not at its default; `{{` `}}` `[[` `]]` are literal brackets. Name only real
parameters: the Strand tests fail otherwise.

Write sentences that read like an instruction to a person: "Play {clip} on {channel}", not
"AudioPlay clip channel". Use option labels so enums read naturally: "Flicker Lamp for 2 s and wait".

## 3. Instructions

An Instruction is a class that derives from `Instruction` and overrides `Enter`. Each method
returns a `Step`:

| Step | Meaning |
|---|---|
| `Step.Next` | Finished, ok. The list goes on |
| `Step.Fail` | Finished, not ok. The next Else / Else if runs |
| `Step.Running` | Not finished. `Tick` is called on the next frames until it returns something else |
| `Step.Push("then")` | Run a nested list param, then `ChildEnded` is called |
| `Step.JumpTo(Jump.Exit)` | Exit, Restart, Break, Continue or Stop (execution spec §7) |

```csharp
sealed class Flicker : Instruction
{
    Light? light;
    double end, nextChange, rate;

    protected override Step Enter(InstructionContext ctx)
    {
        light = LightsModule.FindLight(ctx, "target");
        end = ctx.Now("game") + ctx.Number("seconds");
        rate = System.Math.Max(1, ctx.Number("rate"));
        return Tick(ctx);
    }

    protected override Step Tick(InstructionContext ctx)        // every frame while Running
    {
        double now = ctx.Now("game");
        if (now >= end) { light!.enabled = true; return Step.Next; }
        if (now >= nextChange) { light!.enabled = Random.value > 0.4f; nextChange = now + 1.0 / rate; }
        return Step.Running;
    }

    protected override void Cancel(InstructionContext ctx)      // the run was stopped while waiting
    {
        if (light != null) light.enabled = true;
    }
}
```

Rules:

- **Override with `protected override`.** The base methods are `protected internal` in another
  assembly, so `protected` is the accessibility you write.
- **One instance per entry, or one shared.** The factory (`() => new Flicker()`) runs each time the
  node is entered, so fields can hold that activation's state. A node with no state can return a
  shared instance (`() => SwitchLight.Shared`) to avoid allocations.
- **Always implement `Cancel` when you start something that lasts** (a tween, a sound, a coroutine).
  Runs are canceled by Stop, by the Restart reentry policy, and when the object is disabled or
  destroyed.
- **Waiting is optional.** Many nodes offer `mode`: `wait` returns `Running` until done; `continue`
  starts the work and returns `Next` at once. Tween and Audio use this pattern.
- **Errors.** Throw `StrandException(ErrorCodes.InvalidValue, "…")` for bad input (missing object,
  wrong asset type). The run stops and the Console shows the message, linked to the object.
- **Time.** Use `ctx.Now("game")` or `ctx.Now("real")`, not `Time.time`, so nodes follow the Host's
  clock (and the conformance tests' simulated time).

## 4. Conditions

A Condition answers yes or no. It must be quick and must not change anything:

```csharp
catalog.Add(NodeDescriptor.ForCondition("lights.light.is-on@1", "Light is on",
        c => LightsModule.FindLight(c, "target").enabled, Object("target"))
    .WithDescription("True when the target's Light is enabled.")
    .WithIcon("lamp").WithSummary("{target} light is on"));
```

The Inspector adds the **NOT** toggle for you; do not write "is not" variants.

## 5. Signals

A Signal computes a value when a parameter needs it. Declare the type it returns:

```csharp
catalog.Add(NodeDescriptor.ForSignal("lights.light.intensity@1", "Light intensity", ParamType.Number,
        c => Value.FromNumber(LightsModule.FindLight(c, "target").intensity), Object("target"))
    .WithIcon("sun-dim").WithSummary("Intensity of {target}"));
```

Build values with `Value.FromNumber`, `FromBool`, `FromText`, `FromVector(x, y, z)` and
`FromList`. Like Conditions, Signals must not change the game.

## 6. Triggers

A Trigger descriptor only declares the node; your code decides when it fires:

```csharp
catalog.Add(NodeDescriptor.Trigger("lights.light.on-switch@1", "On light switched", Enum("state", "on", "on", "off"))
    .WithIcon("lightbulb").WithSummary("When a light turns {state}"));

// Somewhere in your code, when it happens:
StrandRunner.FireAll("lights.light.on-switch@1",
    slot => !slot.Node.TryGetLiteral("state", out var f) || f.AsText == state,   // which Triggers match
    slot => new RunArgs(source, light.gameObject, null));                       // Source, Target, params
```

- **Filters.** Trigger params are filters (a key, a tag, a state). Read the literal value with
  `slot.Node.TryGetLiteral` and skip slots that do not match.
- **RunArgs.** The `target` becomes **Target** in the Object fields of that run. The third argument
  is a dictionary of named values that the Event reads with the Signal **Run parameter**
  (`core.args.param@1`), as On variable change does with `previous` and `value`.
- **Firing one object only.** For Triggers about the Event's own object (collisions, clicks), loop
  over `StrandRunner.TriggersOfType(id)`, keep the slots whose `slot.Component.gameObject` is the
  object, and call `slot.Fire(args)`. Copy the list first if firing can load or unload Events.
- **Polling.** For Triggers that sample something each frame (the Input module), subscribe to
  `StrandRunner.Ticked` from a `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]`
  method. `Ticked` runs once per frame, right after Strand resumes the waiting Events.

## 7. Inspector fields (Editor assembly)

Parameters with a hint get a special field. Strand ships fields for `multiline`, `variable-name`,
`tag`, `scene`, `audio` and `prefab`; the Input and Tween modules add `input` and `ease`. Register
your own from an `[InitializeOnLoad]` class:

```csharp
[InitializeOnLoad]
static class FlickerRateField
{
    static FlickerRateField() => StrandFieldDrawers.Register("flicker-rate", Draw);

    static VisualElement Draw(StrandFieldContext c)
    {
        var slider = new Slider(1, 30) { value = c.Value is double d ? (float)d : 12f, showInputField = true };
        slider.RegisterValueChangedCallback(e => c.Set((double)e.newValue));
        return slider;
    }
}
```

- `StrandFieldContext` gives the `Param`, its literal `Value` (string, double, bool, list or null),
  the `Owner` component, `Sibling("other-param")`, and `Set` / `SetAndRedraw` (both undoable).
- `StrandFieldDrawers.RegisterDescriber(hint, text => …)` changes how a text value reads in the
  sentence (the Input module shows `<Keyboard>/space` as "Space").
- `StrandFieldDrawers.RegisterAssetType(hint, typeof(AudioClip))` restricts an `Asset` field to a type.

## 8. Components and per-frame systems

Modules can add normal components, such as Save State in the Save module. Use
`[AddComponentMenu("Strand/…")]` so they group with Strand's, and keep their Inspector simple.

Static state must survive **Enter Play Mode without domain reload**: reset it in a
`[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` method. On Unity
6.7 and newer, mark static fields that you reset yourself with
`[global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]` inside
`#if UNITY_6000_7_OR_NEWER`, or the statics analyzer reports UAL0010/UAL0013.

### Inspector-first components

Official modules are set up in the Inspector, not with scripts: one main component per idea, with
types picked from a searchable list and foldout sections of settings. Strand ships the pieces
(namespace `Strand.Unity`, Editor helpers in `Strand.Unity.Editing`):

- `[StrandType("Title", Icon = "lucide-name", Description = "…", Order = 0)]` on a `[Serializable]`
  class makes it a choice for a `[SerializeReference]` field of its base type.
- `[StrandSection(Icon = "…", Title = "…")]` on a `[Serializable]` class (or a field of it) draws it
  as a foldout section with a header; a `bool enabled` field becomes the header's checkbox.
- `StrandNumber` is a number that is a constant or reads a global or local Strand variable every
  time you call `Get(gameObject)`. `StrandTarget` is None, Player, Self or an object;
  `StrandPlayer.Resolver` says who the player is (the Character module sets it).
- `[StrandInput]` (Input module) shows a string as an input binding with a menu of keys and sticks.

```csharp
[Serializable] public abstract class LampMode { public abstract float Light(float time); }

[Serializable, StrandType("Flicker", Icon = "zap", Description = "Flickers like a broken bulb.")]
public sealed class LampFlicker : LampMode
{
    public StrandNumber rate = new StrandNumber(12f);
    public override float Light(float time) => Mathf.PerlinNoise(time * rate.Get(null), 0);
}

public sealed class StrandLamp : MonoBehaviour
{
    [SerializeReference] LampMode? mode = new LampFlicker();
}
```

In the component's Editor, `StrandInspector.TypePicker(label, property, typeof(LampMode), state)`
draws the picker, `StrandInspector.Description(property)` the picked type's description and
`StrandInspector.Fields(property)` its fields, sections included. Add **GameObject > Strand > …**
menu items that make ready-to-use objects. The Camera and Character modules are complete examples.

## 9. Icons

Node icons are [Lucide](https://lucide.dev) names (ISC license). Strand ships the icons its own
nodes use. For the others, render them into your package:

```
python3 tools/unity/make-icons.py --lucide <lucide-static>/icons --package path/to/your/module
python3 tools/unity/make-meta.py path/to/your/module
```

That writes white 64 px PNGs to `Editor/StrandIcons/`; Strand finds any `StrandIcons/<name>.png`
folder and tints the icons with the node's color. You can draw your own icons the same way: white
glyph, transparent background, 64×64, named like the `WithIcon` value.

## 10. Guide pages

The **Guide** window (Tools > Strand > Guide) has a page for every node: what it is for, when to use
it, when not to, examples and tips. The **?** on each card in the Inspector and each row of the node
picker opens it. Your module adds its pages with a `strand-guide.json` file next to
`strand-module.json` (format `strand.guide/0`, schema `spec/schema/guide-v0.schema.json`):

```json
{
  "format": "strand.guide/0",
  "language": "en",
  "nodes": {
    "lights.light.switch@1": {
      "summary": "Turns a Light on or off.",
      "use": ["Lamps, alarms, a flashlight the player toggles."],
      "avoid": ["A light that blinks for a moment: [[lights.light.flicker@1|Flicker]]."],
      "examples": [
        {
          "title": "A lamp that turns on when the player arrives",
          "context": "On the lamp, with a trigger collider around it.",
          "event": {
            "name": "Turn on near the player",
            "triggers": [ { "type": "unity.physics.on-trigger-enter@1", "params": { "tag": "Player" } } ],
            "instructions": [ { "type": "lights.light.switch@1", "params": { "state": "on" } } ]
          }
        }
      ],
      "tips": ["**Bold**, `code` and links like [[core.control.if@1]] or [[term:self|Self]] work here."],
      "related": ["lights.light.flicker@1", "topic:events"]
    }
  }
}
```

- **summary** is one sentence; **use** and **avoid** are short bullets. Each example's `event` is a
  normal Event without `format` and `id`: the Guide shows it as Inspector sentences, and
  **Add to the selected object** adds it as a Strand Event.
- Text accepts `**bold**`, `` `code` ``, `## headings`, `- bullets`, `> tips` and links:
  `[[node-id]]`, `[[topic:id]]`, `[[term:id]]`, `[[lesson:id]]`, `[[module:id]]`, with an optional
  `|label`.
- A module can also add **topics** (concepts or recipes), **glossary** terms and **lessons** with
  checked steps. The Core module's `strand-guide.json` uses all of them; copy its shape.
- Translations go in `strand-guide.<language>.json` (Strand ships `es`) with the same keys; missing
  pages fall back to English.
- **Tools > Strand > Help > Check Guide Pages and Demos** checks, inside Unity, that every installed
  node has a page in every language and that every example Event is valid. Outside Unity,
  `tools/schema-check/check.py` validates the files' structure, and Strand's tests
  `EveryNodeHasAGuidePage` and `GuideExamplesAreValid` run the same checks.

## 11. Tests

- Put Edit Mode tests in a `Tests/Editor` assembly that references `UnityEngine.TestRunner`,
  `UnityEditor.TestRunner` and `nunit.framework.dll`.
- Check the catalog: `StrandCatalog.Current.TryGet("lights.light.switch@1", NodeKind.Instruction, out _)`.
- Validate sample documents: `Validator.Validate(EventDocument.Parse(json), StrandCatalog.Current)`
  must return no problems.
- Play Mode tests can load an Event with `StrandEvent` and wait frames.
- Strand's own tests `EveryNodeHasAnIconAndSummary` and `EveryNodeHasAGuidePage` cover every
  installed module.

## 12. Publish

Release with a Git tag and add your entry to the registry: [registry.md §7](registry.md#7-publishing-a-module).
Before that, run through the checklist in [registry.md §8](registry.md#8-rules-for-listed-modules):
license, clean room, ids, compatibility, presentation and documentation.
