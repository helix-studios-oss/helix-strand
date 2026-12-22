# Strand for Unity: Quick Start

Strand is open source visual scripting by Helix Studios. You build behavior in the Inspector,
without code, with five ideas:

| Concept | What it does | In the demo |
|---|---|---|
| **Event** | One behavior: its Triggers and its ordered list of Instructions | "Open the door" |
| **Trigger** | Starts the Event when something happens | Space is pressed |
| **Instruction** | One step. Steps run top to bottom; some wait | Move the door, wait 2 seconds |
| **Condition** | A yes/no question for If, While, Wait until… | Do I have the key? |
| **Signal** (ƒ) | A value computed while running | The value of the `hasKey` variable |

This page gets you going in 10 minutes. To learn **what to use and when**, with recipes, open the
**Guide** inside Unity (**Tools > Strand > Guide**). Every **?** in the Inspector, the node picker and the
Modules window opens the Guide page of that node or section.

## 1. Install

Unity 2022.3 or newer (built for Unity 6; tested on Unity 6.7). Works with the Input System
package, the legacy Input Manager, or both.

1. **Window > Package Manager > + > Add package from git URL…** and paste
   `https://github.com/helix-studios-oss/helix-strand.git?path=/engines/unity/com.helixstudios.strand`.
   Or **Install package from tarball…** with `com.helixstudios.strand-0.7.0-preview.1.tgz`, or
   **Install package from disk…** and the folder's `package.json`.
2. When it compiles, the **Tools > Strand** menu appears.

## 2. Try the demo

1. **Tools > Strand > Demos > Basics: Door and Key** creates and opens
   `Assets/Strand Demos/Scenes/1 Basics.unity`.
2. Press **Play** and try:
   - **Space** without the key: the door is locked (sound and message).
   - **K**: you pick up the key. The lamp turns from red to green **on its own**, because it reacts
     to the `hasKey` variable changing.
   - **Space** again: the door goes up, waits 2 seconds and comes down with a bounce.
   - **F5** saves, **F9** loads: the key and the door go back to how they were when you saved.
3. Select **Door**, **Key**, **Lamp** or **Game** while playing: the running Instruction is
   highlighted in **green**.

## 3. How it is built

| Object › Event | Trigger | What it does |
|---|---|---|
| Game › Welcome | On start | Shows a message with the controls |
| Game › Save with F5 | On press F5 | *Save game*, sound, message |
| Game › Load with F9 | On press F9 | *Load game*; with no save, an *Else* tells you and stops |
| Key › Spin | On start | *While* forever: *Rotate by* 360° in 2 s |
| Key › Float | On start | *While* forever: up and down with the *In Out Sine* ease |
| Key › Pick up the key | On press K | `hasKey` = true, sound, message, shrinks and hides |
| Lamp › Lamp shows the key | On start + On variable change `hasKey` | *If* has the key: green; *Else*: red |
| Door › Open the door | On press Space | *If* `hasKey`: open, wait, close. *Else*: locked sound and a shake |

`hasKey` starts as `false` thanks to the **Global Variables** asset in
`Assets/Strand Demos/1 Basics/Resources`. Key and Door have **Save State**, which is why F5/F9 remember them.

## 4. Your first Event: a jumping cube

1. **GameObject > 3D Object > Cube** at `(3, 0.5, 0)`, then **Add Component > Strand > Strand Event**.
2. **Add Trigger… > On press** and pick **J** in the field (or type `<Keyboard>/j`).
3. **Add Instruction… > Move by**: offset `(0, 1.5, 0)`, duration `0.3`, ease *Out Quad*. Add another
   with `(0, -1.5, 0)` and ease *In Quad*.
4. Play and press **J**. Try **If it fires while running**: *Queue* queues jumps; *Restart* restarts
   the jump.

**A Condition:** add an **If** with the Condition **Is held** `<Keyboard>/leftShift` and a higher jump
in its *Then*; below it, an **Else** with the normal jump (**⋮ > Copy** and **Paste below**).

**A Signal and a variable:** in an Event with *On start*, *Set variable* `jumps` = 0. After each jump,
*Set variable* `jumps` with **ƒ Add** (**ƒ Variable** `jumps` + 1). And a new Event with **On variable
change** `jumps` → *Show message* with **ƒ Join text** (`Jumps: ` + **ƒ Run parameter** `value`).

## 5. Modules and documentation

- **Tools > Strand > Modules**: installed modules (Core, Unity, Tween, Audio, Input, Save) and the
  Registry, where you can install Inventory, Quests and Dialogue.
- **Tools > Strand > Guide**: every node with what it is for, when to use it and examples you can add
  with one click; concepts, recipes, a glossary and step-by-step lessons, in English and Spanish.
- **Tools > Strand > Demos**: Basics (this demo), Intermediate (Trivia Rush, a quiz with a timer)
  and Advanced (Nebula Run, a vertical space shooter). Each module package adds its own demos: games
  that mix modules (The Mushroom Gate, The Night Watch, Cloud Climb, Arena Trial, the camera park)
  and one scene per module (Modules > Core, Character, Camera, Behavior, Shooter, Melee, Stats…).
  Every demo has a **guided tour** in the Guide, under *Demo tours*: it opens the demo, presses Play
  and walks you through the objects that matter. The full list with every tour is in `demos.md`
  (**Tools > Strand > Help > Demos and Tours**).
- **Tools > Strand > Help**: how the Module Registry works and how to write your own module.

## 6. Run the tests in Unity (optional)

Add `"testables": [ "com.helixstudios.strand" ]` to `Packages/manifest.json` (next to
`"dependencies"`), then **Window > General > Test Runner > EditMode > Run All**: the spec's 79
conformance cases plus the Unity catalog and module tests.

## 7. Common problems

| Problem | Fix |
|---|---|
| Keys do nothing | **Edit > Project Settings > Player > Active Input Handling**. With the new Input System, the *Input System* package must be installed |
| "Not running (see the Console…)" | The document is invalid. The Console says which node and parameter |
| Colors don't change | The material needs `_BaseColor` (URP/HDRP) or `_Color` (Built-in) |
| `undefined-variable` | A variable was read before it was set. Give it a starting value in **Global Variables** or **Local Variables**, or with *Set variable* on *On start* |
| On trigger enter never fires | One of the two objects needs a Rigidbody, and the zone's collider needs *Is Trigger* |
| F9 says "No save yet" | Save with F5 first. Saves go to `Application.persistentDataPath/Strand/Saves` |

## 8. Limitations of this version

- Reorder with **⋮ > Move up / Move down** (no drag and drop yet).
- No multi-object editing.
- *Show message* uses IMGUI and is meant for prototypes. For real UI use **Set text**.
