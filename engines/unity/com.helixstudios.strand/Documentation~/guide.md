# Strand guide: what to use and when

This guide explains every piece of Strand with examples of **when** to use it and **in which
context**. If you have never opened Strand, start with the **Quick Start** (`tutorial.md`) and the
Basics demo (**Tools > Strand > Demos > Basics: Door and Key**), then come back here. The same
content, with examples you can add in one click, is in the **Guide window** (**Tools > Strand > Guide**).
Every demo, with a guided tour through its Events, is listed in `demos.md`.

Contents:

1. [The model in one minute](#1-the-model-in-one-minute)
2. [Triggers: when does it start?](#2-triggers-when-does-it-start)
3. [What happens if it fires while running](#3-what-happens-if-it-fires-while-running)
4. [Instructions: doing things in order](#4-instructions-doing-things-in-order)
5. [Conditions: yes/no questions](#5-conditions-yesno-questions)
6. [Signals: values computed while running](#6-signals-values-computed-while-running)
7. [Variables: global and local](#7-variables-global-and-local)
8. [Objects: Self, Target and Object…](#8-objects-self-target-and-object)
9. [Built-in modules](#9-built-in-modules)
10. [Recipes](#10-recipes)
11. [Common mistakes and good habits](#11-common-mistakes-and-good-habits)
12. [Cheat sheet: "I want… → use…"](#12-cheat-sheet-i-want--use)

---

## 1. The model in one minute

A behavior in Strand is an **Event**: *"when something happens, do these steps in order"*.

| Piece | Question it answers | Example |
|---|---|---|
| **Event** | Which behavior is it? | "Open the door" |
| **Trigger** | When does it start? | When Space is pressed |
| **Instruction** | What does it do, step by step? | Move the door, wait 2 s, close it |
| **Condition** | Is something true? (yes or no) | Do I have the key? |
| **Signal** (ƒ) | Which value, if it is only known while running? | The value of the `coins` variable |

How an Event runs:

1. A **Trigger** fires and starts a **run**.
2. The **Instructions** run **top to bottom**. Those that finish at once (Set variable, Play
   sound…) go straight to the next one in the same frame.
3. Those that **wait** (Wait seconds, Move to… *and wait*) pause the run and resume it in later
   frames. The rest of the game keeps going.
4. When the list ends, the run ends. The Event is ready for the next Trigger.

Where it lives: a **Strand Event** component on a GameObject. An object can have **several Events**
(the key has "Spin", "Float" and "Pick up"); each one is an independent behavior.

> **Golden rule:** one Event = one behavior with a clear name. If you catch yourself writing
> "and also…", it is probably two Events.

---

## 2. Triggers: when does it start?

If an Event has **several Triggers**, it starts when **any** of them fires (an "or").

| Trigger | Fires | Use it for | Avoid it for |
|---|---|---|---|
| **On start** | Once, when the Event is enabled | Initial values, welcome messages, "forever" behaviors (a While with waits inside) | Things that need another object's On start to have run first: add *Wait frames 1* first |
| **On tick** | At the end of every frame | Truly continuous things (a simple camera, an arrow pointing at the player) | Reacting to changes: use **On variable change** or **Wait until**, which do not work every frame |
| **On command** | When someone sends that command to this Event | UI buttons (*On Click → StrandEvent.SendCommand*), one Event calling another (**Send command**), C# code | — |
| **On variable change** | The frame after a variable changes | HUDs, sounds or effects that react to state ("when coins change…") | Things that must happen in the same frame as the change: put them in the Event that changes the variable |
| **On trigger enter / exit** (tag) | When another collider enters or leaves this object's *Is Trigger* collider | Zones: pickups, checkpoints, automatic doors, water, damage areas | Physical hits: use On collision |
| **On collision** (tag) | When this object physically hits another | Bullets, falls, pushing crates, hits | Zones you walk through |
| **On press / On release** (Input) | When a key or button goes down or up | Controls: jump, interact, pause, shoot | Continuous movement: use **Is held** or the **Direction** Signal inside a loop |
| **On game loaded** (Save) | After **Load game** restores a save | Refreshing what is shown: HUD, music, messages | — |

**Tag filter.** Physics Triggers have a *tag* field: empty = any object; `Player` = only objects
with that tag. The object that entered or hit becomes the run's **Target** (section 8).

**Unity physics:** for *On trigger enter* to work, one of the two objects needs a **Rigidbody** (or
Rigidbody 2D) and the zone's collider needs **Is Trigger** on.

> 0.1's *On key down* is now **deprecated** (OLD chip): use **On press** from the Input module, which
> handles keyboard, mouse, gamepad and Input Actions with one field.

---

## 3. What happens if it fires while running

At the top of each Event is **"If it fires while running"**. It matters when the Event **waits**
(Wait, tweens *and wait*): what should happen if the Trigger fires again meanwhile?

| Option | What it does | When to use it | Example |
|---|---|---|---|
| **Ignore the new trigger** (default) | The new firing is dropped | The action must finish; also works as a **cooldown** | A door that opens, waits and closes; a trap that hurts once per second |
| **Restart from the top** | Stops the current run (cancels its tweens and *wait* sounds) and starts again | Only the latest request matters | Switching state (patrol → chase), a tooltip that follows the mouse, music that changes per zone |
| **Queue it for later** | Keeps the firing and runs it when the current run ends (up to *limit*) | Every request matters, in order | Messages or notifications one after another, dialogue lines, an animation queue |
| **Run in parallel** | Runs several copies at once (up to *limit*) | Every firing is independent | Hit effects, particles, footstep sounds, rapid fire |

---

## 4. Instructions: doing things in order

### Control flow

| Instruction | Use it when… | Example |
|---|---|---|
| **If** + **Else if** + **Else** | There are different paths depending on a Condition. *Else if* and *Else* must be **right below** the If | If I have the key, open; otherwise show "Locked" |
| **While** | Repeat **while** something holds. No Conditions = forever. **Always put a wait inside** | Patrol while not spotted; a loop "every 3 seconds" |
| **Repeat** | Repeat a fixed number of times | Blink 3 times, fire a 5-bullet burst |
| **Wait seconds** | Wait some time. *game* follows pause (`Time.timeScale`), *real* does not | Keep the door open 2 s; *real* in a pause menu |
| **Wait frames** | Wait one or a few frames | Let other objects finish their On start |
| **Wait until** | Wait **until** something is true | Until I have 10 coins, until the music ends |
| **Wait while** | Wait **while** something is true | While the player holds a button |

### Jumps: which one

All of them take optional Conditions ("exit **if**…"), so they often replace an If.

| Instruction | Effect | Example |
|---|---|---|
| **Exit this list** | Ends **the current list** (an If's *Then*, a loop body, or the Event at the top level) | "If it is already open, exit" at the start of the Event |
| **Restart this list** | Goes back to the start of the current list | Retry a sequence |
| **Break the loop** | Leaves the nearest While or Repeat | Stop patrolling when the alarm goes off |
| **Next iteration** | Skips to the next loop pass | Skip a step of the round |
| **Stop the run** | Ends the **whole** run, wherever it is | Cancel everything if the player died |

### Doing things in the game

| I need to… | Instruction | Details |
|---|---|---|
| Move, rotate or scale smoothly | **Move to / Move by / Rotate to / Rotate by / Scale to** (Tween) | *to* = an exact value, *by* = add to the current one. Pick the curve (ease) from the preview |
| Change color or opacity over time | **Color to / Fade** (Tween) | Works with Renderers, SpriteRenderers and UI |
| Cut an animation | **Stop tweens** (Tween) | Before starting a different one on the same object |
| A short sound | **Play sound** (Audio) | Channel *sfx*, *ui*, *voice*, *ambient*; *in 3D* to play from an object |
| Music | **Play music / Stop music** (Audio) | With a fade; new music replaces the old one |
| Volume (options menu) | **Set volume** (Audio) | Per channel or *master* |
| Show or hide | **Set active** (Unity) | Hiding does not delete: it can be shown again |
| Delete | **Destroy** (Unity) | Optional *delay* |
| Make copies | **Spawn** (Unity) | A prefab at an object's position, plus an offset |
| Change a UI text | **Set text** (Unity) | UI Text, TextMeshPro or Text Mesh |
| Tell the player something quickly | **Show message** (Unity) | A message at the bottom of the screen; great for prototypes |
| Call another Event | **Send command** (Unity) | Fires its *On command* Triggers with that name |
| Change scene | **Load scene** (Unity) | The scene must be in the Build list |
| Keep state | **Set variable** (Core) | See section 7 |
| Save or load the game | **Save game / Load game / Delete save** (Save) | See recipe 10.3 |
| Debug | **Log** (Core) | Writes to the Console |

### "and wait" or "without waiting"

Tween Instructions and *Play sound* have a mode:

- **and wait**: the run waits until it ends. Use it when **what follows depends** on it (open the
  door → *then* wait 2 s → close).
- **without waiting**: starts it and moves on at once. Use it to do **several things at once** (move
  and fade together: the first *without waiting*, the last *and wait*).

---

## 5. Conditions: yes/no questions

Conditions do nothing: they **ask**. They are used inside **If / Else if**, **While**, **Wait until /
Wait while** and as the optional guard of **Exit / Restart / Break / Next / Stop**.

- Several Conditions in the same list = **all** must hold (an "and").
- **Any** = **one** is enough (an "or"). **All** groups an "and" inside an Any.
- Any Condition can be inverted with **Invert (NOT)** in its ⋮ menu. No need for "Is not…" nodes.

| Condition | Question | Example |
|---|---|---|
| **Is true** | Is this value true? | ƒ `hasKey` is true |
| **Compare numbers** | `a = ≠ < ≤ > ≥ b` | ƒ `hp` ≤ 0 → die; ƒ `coins` ≥ 10 → open the portal |
| **Compare text** | Equal, different or *contains* | ƒ `weapon` = "sword" |
| **Always true / Always false** | — | Try branches without deleting anything |
| **Is active** (Unity) | Is the object active? | Is the panel already open? |
| **Has tag** (Unity) | Does the object have this tag? | Is the Target an Enemy? |
| **Is held** (Input) | Is the key or button down now? | Run with Shift |
| **Is tweening** (Tween) | Is it animating? | Don't start another animation on top |
| **Music is playing** (Audio) | Is (this) music playing? | Start exploration music only if nothing plays |
| **Save exists** (Save) | Is there a save in that slot? | Show or hide "Continue" |

---

## 6. Signals: values computed while running

Any value field can be a **literal** (you type it in the Inspector: `3`, `"Hello"`) or a **Signal**
(the ƒ button next to the field): a value computed **at the moment it runs**.

Use a Signal when you **don't know the value while designing**:

| Signal | Returns | Example |
|---|---|---|
| **Variable** | A variable's value | Show `coins`; compare `hp` |
| **Add / Subtract / Multiply** | Math | `coins` + 1; `hp` − 25; `speed` × 2 |
| **Join text** | Joined text | "Coins: " + `coins` |
| **Run parameter** | Data from the Trigger | In *On variable change*: `value` (new) and `previous` (old) |
| **Time / Frame** | Current time or frame | Measure how long the player took |
| **Position** (Unity) | An object's position | *Move to* the Target's position |
| **Name** (Unity) | An object's name | "Entered: " + Target's name |
| **Direction** (Input) | A vector from WASD, arrows or a stick | Move by input |
| **Pointer position** (Input) | Mouse or touch on screen | Aim |

Signals **nest**: *Set text* → ƒ Join ("Coins: ", ƒ Variable `coins`).

---

## 7. Variables: global and local

A variable keeps a named piece of data: a number, text, bool or vector.

| | **Global** | **Local** |
|---|---|---|
| Whose is it? | The whole game's | **One GameObject's** (all its Events share it) |
| Examples | `coins`, `hasKey`, `score`, `musicVolume`, `level` | Each enemy's `hp`, each door's `isOpen`, each guard's `alerted` |
| Initial values | A **Global Variables** asset in a `Resources` folder (**Tools > Strand > Create Global Variables**) | A **Local Variables** component on the object |
| Saved by Save | **Save game** with *globals* on | The object with **Save State** and *Local variables* on |

**Rule of thumb:** if two copies of the same object need **different values**, it is **local**. If
the UI or several different objects read it, it is **global**.

The **Local Variables** and **Global Variables** panels show **live** values in Play mode: the
fastest way to see what is going on.

### Reacting to a change: On variable change vs. asking all the time

| Way | When | Cost |
|---|---|---|
| **On variable change** | Do something **every time** it changes (HUD, sound, effect) | Runs only when it changes |
| **Wait until** | In the middle of a sequence, wait for a value | Asks once per frame, only while waiting |
| **On tick + If** | Almost never | Runs every frame, even when nothing changed |

*On variable change* hears about the change the **next frame**, once per frame even if the variable
changed several times, and does not fire if it ended with the value it had before.

---

## 8. Objects: Self, Target and Object…

Object fields offer three choices:

- **Self**: the object that has the Event. The most common.
- **Target**: "the other one" of this run: who entered the zone, who hit, who sent the command,
  the light that turned on. The Trigger sets it.
- **Object…**: a fixed scene object you drag into the field.

**Target** makes Events **reusable**: a water zone with *On trigger enter → Move Target by
(0, −1, 0)* sinks **anything** that enters, without knowing what it is.

---

## 9. Built-in modules

See **Tools > Strand > Modules** (Installed tab) for each module's nodes.

| Module | For | Key nodes |
|---|---|---|
| **Core** | Logic: flow, waits, variables, comparisons, math | If, While, Wait, Set variable, Compare numbers, Join text |
| **Unity Basics** | Unity basics | On trigger enter, Set active, Spawn, Destroy, Set text, Send command, Load scene |
| **Tween** | Movement and animation with curves | Move to, Rotate by, Scale to, Fade, Stop tweens |
| **Audio** | Sound by channel | Play sound, Play music, Set volume |
| **Input** | Keyboard, mouse, gamepad and Input Actions with one field | On press, Is held, Direction |
| **Save & Load** | Saved games | Save game, Load game, Save exists, Save State |

The **Registry** tab shows upcoming modules (Dialogue, Quests, Inventory, Stats, Behavior,
Traversal, Shooter, Melee, Camera). How they work and how to write your own: **Tools > Strand > Help**.

---

## 10. Recipes

Notation: this is how each Event reads in the Inspector. `ƒ` marks a Signal.

### 10.1 Door and key (the demo)

**Context:** something that needs a precondition to work.

```
Key › "Pick up the key"                       If it fires while running: Ignore
  ⚡ On press <Keyboard>/k
  1. Set hasKey to true
  2. Play Pickup
  3. Show message "You picked up the key! Now press Space."
  4. Scale Self to (0,0,0) in 0.35 s and wait          (ease In Back)
  5. Set Self active: false

Door › "Open the door"                        If it fires while running: Ignore
  ⚡ On press <Keyboard>/space
  1. If ƒ hasKey is true
       Move Self by (0,3,0) in 1 s and wait
       Wait 2 seconds
       Move Self by (0,−3,0) in 1 s and wait
  2. Else
       Play Locked  ·  Show message "Locked. Find the key."
```

**Why:** *hasKey* is **global** because the key and the door are different objects. *Ignore* keeps
Space presses during the opening from "opening it twice". *Set active false* instead of *Destroy*
lets **Load game** show the key again.

### 10.2 Coins with a HUD

**Context:** objects that add to a counter shown on screen.

```
Coin › "Collect"                              If it fires while running: Ignore
  ⚡ On trigger enter  tag Player
  1. Set coins to ƒ (ƒ coins + 1)
  2. Play Coin on sfx
  3. Scale Self to (0,0,0) in 0.2 s and wait
  4. Destroy Self

HUD › "Show coins"
  ⚡ On variable change  coins
  1. Set text of Self to ƒ Join ("Coins: ", ƒ Run parameter value)
```

**Why:** the coin **doesn't know** there is a HUD, and the HUD doesn't know how many coins exist:
the variable connects them. With *On variable change* the HUD only works when the number changes.
Make the coin a prefab and every copy works the same.

### 10.3 Checkpoint and saved game

**Context:** save progress at a point and load it later.

1. On the **Player**: **Add Component > Strand > Save State** with *Transform* on (saves its
   position). Objects that get hidden (keys, doors) also get Save State with *Active state*.

```
Checkpoint › "Save here"                      If it fires while running: Ignore
  ⚡ On trigger enter  tag Player
  1. Save the game                                      (slot 1, globals on)
  2. Play Saved on ui
  3. Show message "Checkpoint"
  4. Wait 3 seconds                                     (with Ignore = no 20 saves in a row)

Game › "Load"
  ⚡ On press <Keyboard>/f9
  1. Load the game
  2. Else
       Show message "No save yet."

Game › "After loading"
  ⚡ After the game loads
  1. Show message "Game loaded"
```

**Why:** *Load game* finishes "not ok" when there is no save, so an **Else** right below handles it
with no extra Condition. For a "Continue" button, use **Save exists** in an If.

### 10.4 A guard that patrols and spots you

**Context:** a behavior that changes state. Shows **local** variables, **Send command** and the
**Restart** reentry.

```
Guard › "Patrol or chase"                     If it fires while running: Restart
  ⚡ On start
  ⚡ On command alert
  1. If ƒ alerted (local) is true
       Tint Self to #FF4040 in 0.2 s
       Show message "Spotted!"
  2. Else
       While (no Conditions = forever)
         Move Self to (−4,0,0) in 2 s and wait           (ease In Out Sine)
         Wait 0.5 seconds
         Move Self to (4,0,0) in 2 s and wait
         Wait 0.5 seconds

Guard › "See the player"                      If it fires while running: Ignore
  ⚡ On trigger enter  tag Player
  1. Set alerted (local) to true
  2. Send alert to Self
```

**Why:** *alerted* is **local** because each guard has its own state. *Restart* makes the *alert*
command **cut** the patrol (canceling the running tween) and evaluate the If again from the top.
Put a **Local Variables** component on the guard with `alerted = false`.

### 10.5 A trap with a cooldown

**Context:** something that hurts, but not every frame.

```
Spikes › "Hurt"                               If it fires while running: Ignore
  ⚡ On trigger enter  tag Player
  1. Set hp to ƒ (ƒ hp − 10)
  2. Play Hurt
  3. Wait 1 seconds

Player › "Die"
  ⚡ On variable change  hp
  1. Exit this list if ƒ Run parameter value > 0
  2. Show message "Game over"
  3. Wait 2 seconds of real time
  4. Load scene "Level1"
```

**Why:** with **Ignore**, the final *Wait* works as a **cooldown**: if the player leaves and comes
back at once, the damage doesn't repeat until the second has passed. Health is read by the trap,
the HUD and the player, so it is **global**. *Exit … if* replaces a whole If when you only want to
continue in one case.

### 10.6 Platform or elevator

```
Platform › "Ride"                             If it fires while running: Ignore
  ⚡ On trigger enter  tag Player
  1. Wait 0.5 seconds
  2. Move Self by (0,4,0) in 2 s and wait               (ease In Out Cubic)
  3. Wait 3 seconds
  4. Move Self by (0,−4,0) in 2 s and wait
```

To make the player ride along in 3D, parent it to the platform or use a CharacterController that
handles it; that is physics, not Strand.

### 10.7 Countdown

```
Game › "Timer"
  ⚡ On start
  1. Set timeLeft to 60
  2. While ƒ timeLeft > 0
       Wait 1 seconds
       Set timeLeft to ƒ (ƒ timeLeft − 1)
  3. Show message "Time's up!"
  4. Wait 2 seconds
  5. Load scene "Level1"

TimerLabel › "Show time"
  ⚡ On variable change  timeLeft
  1. Set text of Self to ƒ Join ("Time: ", ƒ Run parameter value)
```

**Why:** the loop has a **Wait** inside (without one, Strand stops it after 10,000 steps). The label
reacts on its own with *On variable change*.

### 10.8 Options menu with volume

**Context:** UI buttons that change settings.

An **Options** object with one Strand Event per button. In the "Music up" **Button > On Click**:
drag the "Music up" Strand Event, choose **StrandEvent > SendCommand (string)** and type
`music-up`. "Music down" is the same with `music-down` (and *Exit … if ƒ musicVolume ≤ 0*). Volume
is kept from 0 to 100, so the label reads "Music: 70" and not long decimals.

```
Options › "Music up"
  ⚡ On command music-up
  1. Exit this list if ƒ musicVolume ≥ 100
  2. Set musicVolume to ƒ (ƒ musicVolume + 10)

Options › "Apply volume"
  ⚡ On variable change  musicVolume
  1. Set music volume to ƒ (ƒ Run parameter value × 0.01)
  2. Set text of VolumeLabel to ƒ Join ("Music: ", ƒ Run parameter value)
```

**Why:** buttons only **change the variable**; a single Event **applies** the change. If you later
add a slider or a hotkey, they change the same variable and everything keeps working. Keep
*musicVolume* global and it is saved with the game.

### 10.9 Enemy spawner

```
Spawner › "Spawn"
  ⚡ On start
  1. Repeat 5 times
       Spawn Enemy at Self + (0,0,2)
       Play Spawn in 3D
       Wait 3 seconds
```

**Why Repeat and not While:** you want **a fixed amount**. To spawn "while there are fewer than 10",
use *While ƒ enemies < 10* and have each enemy add to and subtract from `enemies`.

---

## 11. Common mistakes and good habits

- **A loop without a wait.** *While* or *Repeat* without a *Wait* inside run in one frame; Strand
  stops them after 10,000 steps with the error `budget-exceeded`. Add a wait or use *Repeat*.
- **Everything in On tick.** If something changes rarely, use *On variable change* or *Wait until*.
- **An Else away from its If.** *Else* and *Else if* look at what happened **right above**. Put
  another Instruction in between and they look at that one.
- **Forgetting reentry.** If an Event waits and its Trigger can repeat, choose: Ignore, Restart,
  Queue or Parallel (section 3).
- **Destroy when you want to load.** If an object can come back with *Load game*, hide it with
  *Set active false* and give it Save State with *Active state*.
- **Different variable names.** `hasKey` and `haskey` are two variables. The name field suggests
  existing ones: use it.
- **Using OLD nodes.** Nodes with the **OLD** chip still work, but have a replacement (the tooltip
  says which). Use the Tween and Input module nodes.
- **Testing without deleting.** *Disable* in the ⋮ menu turns an Instruction off (**OFF** chip)
  without losing it. *Copy* and *Paste below* copy nodes between Events.
- **Watching it run.** In Play mode the running Instruction is highlighted in **green**, and
  problems are marked in **orange** with the reason.

---

## 12. Cheat sheet: "I want… → use…"

| I want… | Use |
|---|---|
| Something to happen at start | **On start** |
| …when I press a key | **On press** (Input) |
| …while I hold it | **While** + **Is held** + **Wait frames 1** |
| …when the player enters a zone | **On trigger enter** tag Player |
| …when two things hit | **On collision** |
| …when a game number changes | **On variable change** |
| A UI button to do something | Button *On Click* → **SendCommand** + **On command** |
| One Event to tell another | **Send command** + **On command** |
| Do A, wait, do B | Instructions in order + **Wait seconds** or *and wait* |
| Do A and B at once | The first *without waiting*, the second *and wait* |
| Choose between paths | **If / Else if / Else** |
| Repeat N times | **Repeat** |
| Repeat forever | **While** with no Conditions + a wait inside |
| Wait for something | **Wait until** |
| Leave early if… | **Exit this list if …** |
| Count things | **Set variable** + ƒ **Add** |
| Show a number on screen | **On variable change** + **Set text** + ƒ **Join text** |
| Move smoothly to a point | **Move to** (Tween) |
| Make something appear or disappear | **Set active**, **Fade**, **Scale to** |
| A sound | **Play sound** |
| Change the music | **Play music** with a fade |
| Save / load | **Save game** / **Load game** + **Save State** |
| Data per object | **Local** variable + **Local Variables** |
| Data for the whole game | **Global** variable + **Global Variables** |
| Not too often | **Ignore** reentry + a **Wait** at the end |
| The latest request wins | **Restart** reentry |
