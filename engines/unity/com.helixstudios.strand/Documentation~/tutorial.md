# Strand for Unity: tutorial

Strand is open source visual scripting by Helix Studios. You build behavior in the Inspector,
without code, with five ideas:

| Concept | What it does | In the demo |
|---|---|---|
| **Event** | One behavior: its Triggers and its ordered list of Instructions | "Open the door" |
| **Trigger** | Starts the Event when something happens | Space is pressed |
| **Instruction** | One step. Steps run top to bottom; some wait | Move the door, wait 2 seconds |
| **Condition** | A yes/no question used by If, While, Wait until… | Do I have the key? |
| **Signal** (ƒ) | A value computed while running | The value of the `hasKey` variable |

> This is the **0.1 MVP**. What is missing is listed under "Limitations".

## 1. Install

Unity 2022.3 or newer (built for Unity 6; tested on Unity 6.7, 6000.7.0f1). Works with the Input System package, the legacy Input
Manager, or both.

1. Open a project (a test project is best).
2. **Window > Package Manager**, then **+**:
   - **Install package from tarball…** and pick `com.helixstudios.strand-0.1.0-preview.2.tgz`, or
   - **Install package from disk…** and pick `package.json` inside the `com.helixstudios.strand` folder.
3. When it compiles, the **Tools > Strand** menu appears.

## 2. Try the demo

1. **Tools > Strand > Create Basic Demo Scene** creates `Assets/Strand Demo/Strand Basic Demo.unity`.
2. Press **Play**. **Space** with no key: the door is locked and shakes. **K** picks up the key and
   the lamp turns green. **Space** again: the door opens, waits 2 seconds and closes.
3. Select **Door** while playing: the running Instruction is highlighted in **green** in the Inspector.
   Log messages go to the Console.

## 3. How the demo is built

- **Game › Welcome:** *On start* → *Set variable* `hasKey` = false → *Show message*.
- **Key › Spin:** *On start* → *While* (no Conditions = always) → *Rotate by* 360° in 2 s.
- **Key › Pick up the key:** *On key down k* → set `hasKey` = true → lamp green → message → *Set active* false on *Self*.
- **Door › Open the door:** *On key down space* → *If* (*Is true* of **ƒ Variable hasKey**) move up, wait,
  move down; *Else* message, red lamp and a small shake. Reentry is *Ignore new requests*.

## 4. Your first Event: a jumping cube

1. **GameObject > 3D Object > Cube** at `(3, 0.5, 0)`, then **Add Component > Strand > Strand Event**.
2. **Add Trigger… > On key down**, key `j`.
3. **Add Instruction… > Move by**: offset `(0, 1.5, 0)`, duration `0.3`. Add another with `(0, -1.5, 0)`.
4. Play and press **J**. Try the reentry options: *Queue requests* queues jumps; *Restart from the top* restarts.

**A Condition:** add an **If** with the Condition **Is key held** `left-shift` and a higher jump in
its *Then*; add an **Else** below it and move the normal jump into it (**⋮ > Copy**, then **Paste**).

**A Signal:** set a number variable `jumps` to 0 on start; after each jump use **Set variable** with
**ƒ Add** (**ƒ Variable** `jumps` + 1) and **Show message** with **ƒ Join text** (`Jumps: ` + **ƒ Variable** `jumps`).

## 5. Good to know

- *Exit* ends the current list only; *Stop* ends the whole run; *Restart* goes back to the top of the list.
- A loop without any wait is stopped after 10,000 steps (`budget-exceeded`).
- *Self* is the Event's object, *Target* the other object of the Trigger, *Object…* any scene object.
- The header shows "✓ Ready to run" or the problems; cards with problems get an orange edge.
- *On command* Triggers fire from code or a UI Button via `StrandEvent.SendCommand("name")`.
- Each Event is stored as JSON (**Document (JSON)** to copy and paste it).

## 6. Run the tests in Unity

Add `"testables": [ "com.helixstudios.strand" ]` to `Packages/manifest.json`, then
**Window > General > Test Runner > EditMode > Run All**: the 76 conformance cases of the spec plus
the Unity catalog tests.

## 7. Limitations

Reorder with **⋮ > Move up/down** (no drag and drop yet), no multi-object editing, a small Unity
catalog, no save/load, audio or animation nodes yet; *Show message* uses IMGUI.
