# Strand demos and guided tours

Every demo is a scene made only with Strand Events. Open one from **Tools > Strand > Demos**, or from the
**Demos** page of the Guide (**Tools > Strand > Guide**), which also has a page for each demo with its
objects and their Events: click one to open the demo with that object selected.

Every demo has a **guided tour** in the Guide (side bar, *Demo tours*). Its steps open the demo, press Play
and select the objects that matter, and they tick themselves as you go. The same steps are below.

**How to read a demo:** open it, press Play, then select an object in the Hierarchy. Its **Strand Event**
components show each Event, and while it plays the running step is highlighted. Global and Local Variables
show their live values.

## Learn Strand

These come with the base package. Start with Basics, then the quiz, then the shooter.

### Basics: the door and the key

Menu: **Tools > Strand > Demos > Basics: Door and Key** · Scene: `Assets/Strand Demos/Scenes/1 Basics.unity`  
Comes with: `com.helixstudios.strand`

Pick up a key, watch the lamp turn green and open the door. Small Events that each do one thing.

**Guided tour:** The door and the key

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: **K** picks up the key and **Space** opens the door. Try the door before and after. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Key**. *Pick up the key* waits for **K** with **On press**, remembers it with **Set variable** and hides the key.
4. Select **Lamp**. It never asks for the key: **On variable change** runs its Event when the variable changes, and **If** picks the color.
5. Select **Door**. One Event, two answers: with the key, **If** opens it with **Move by**; without it, **Else** says it is locked.
6. Select **Game**. **F5** saves with **Save game** and **F9** loads with **Load game**.
7. Read the recipe *Door and key*, then *Variables* and *Saving the game*. Try it: change the door's move so it slides to the side.

### Intermediate: Trivia Rush

Menu: **Tools > Strand > Demos > Intermediate: Trivia Rush** · Scene: `Assets/Strand Demos/Scenes/2 Intermediate - Trivia Rush.unity`  
Comes with: `com.helixstudios.strand`

A five-round quiz with a timer, a score and a saved best score. Each question is an object that knows its text and its answer.

**Guided tour:** Read a real game

1. Open the Intermediate demo: a quiz made only with Strand Events.
2. Press Play and answer a few questions with the mouse.
3. Select **Game** and read its Events: the round loop starts the timer with **Send command** and waits with **Wait until** until *answered* is true.
4. Read the recipe *A quiz question* and add your own question by duplicating one under *Questions*. Every other demo has its own guided tour in *Demos*.

### Advanced: Nebula Run

Menu: **Tools > Strand > Demos > Advanced: Nebula Run** · Scene: `Assets/Strand Demos/Scenes/3 Advanced - Nebula Run.unity`  
Comes with: `com.helixstudios.strand`

A vertical space shooter: waves of enemies, lasers, explosions, a power-up, lives, levels and a saved high score. Every bullet and enemy is a prefab with its own Events.

**Guided tour:** Nebula Run

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: move with the arrows or **WASD** and hold **Space** to fire. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Ship**. *Fly* moves it with **Move with input**; *Fire* asks **Is held** and spawns a laser with **Spawn**.
4. Select **Spawner**. *Waves* is a **While** loop: it waits, rolls **Chance** to pick an enemy and spawns it at a random spot.
5. Select **Game**. It answers commands like *Game over* with **On command**, counts the levels and keeps the high score with **Save game**.
6. Lasers and enemies are prefabs in *Assets/Strand Demos/3 Advanced*: open one to read *Fly down* and *Get hit*. Then read *Bullets, enemies and hits* and *Self, Target and other objects*.

## Games with modules

Small games where several modules work together. Each needs the package it comes with.

### Behavior: The Night Watch

Menu: **Tools > Strand > Demos > Behavior: The Night Watch** · Scene: `Assets/Strand Demos/Scenes/5 Behavior - The Night Watch.unity`  
Comes with: `com.helixstudios.strand.behavior` · Modules in its Events: Behavior

Steal an idol from a guarded courtyard. The guard has states (patrol, investigate, chase, search), sees with a field of view that crates block, and hears your whistle and the hens, who flee from you and cluck.

**Guided tour:** The Night Watch

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: steal the idol and get out. **Q** whistles to lure the guard. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Guard**. *Spot the player* runs on **When it sees**, *Hear a noise* on **When it hears**, and each state (*Patrol*, *Chase*, *Search*) on **When a state starts**.
4. Select **Player**. *Whistle* makes a noise the guard can hear with **Make a noise**.
5. Select **Hen 1**. It picks between wandering and fleeing with **Do the best option**, and its clucks are noises the guard hears too.
6. Read *Seeing, hearing and walking* and *States without a graph*. The *Module: Perception* demo adds light, cover and suspicion.

### Camera: Camera Tour

Menu: **Tools > Strand > Demos > Camera: Camera Tour** · Scene: `Assets/Strand Demos/Scenes/8 Camera - Camera Tour.unity`  
Comes with: `com.helixstudios.strand.camera` · Modules in its Events: Camera, Character

A park with a station for each type of Shot Camera, all set up in the Inspector: a third person camera over the shoulder, a fixed tower camera that turns to you, a follow track along a gallery, a group shot around a circle of totems, an anchor peek on a lookout deck, lock-on, aiming, first person, an animation shot over the gate and camera shake. Zones change shots with no Events; buttons do it with a few, and Revert goes back.

**Guided tour:** The camera park

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: walk through the stations. **Q** locks on, **F** aims, **X** switches shoulder and **V** goes first person. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Player**. *Lock on* points the shot at a target with **Set what the shot looks at**; *Aim* and *First person* use **Change shot** and **Revert to previous shot**.
4. Select **Lever**. Opening the gate changes the shot with **Change shot**, zooms with **Change field of view** and shakes with **Shake camera**.
5. Select **Gate Dolly**. **When this animation ends** waits for the animated shot to end, then gives the camera back.
6. The stations change shots with **Camera Zone** components, set up in the Inspector. Read *Main Camera and Shot Cameras*.

### Character: Cloud Climb

Menu: **Tools > Strand > Demos > Character: Cloud Climb** · Scene: `Assets/Strand Demos/Scenes/6 Character - Cloud Climb.unity`  
Comes with: `com.helixstudios.strand.traversal` · Modules in its Events: Character, Traversal

A course of floating islands for a Strand Character: stepping stones, a moving lift, a ladder, a double-jump feather, a ledge to catch and a zip line down to the cloud island. Coins, checkpoints, footsteps and landings, all with Events.

**Guided tour:** Cloud Climb

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: climb to the cloud island. Hold **Space** to jump higher, **Q** dashes. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Player**. *Footsteps*, *Jump sound* and *Hard landing* hang on **When it takes a step**, **When it jumps** and **When it lands**; *Grab* and *Zip* on **When it grabs**.
4. Select **Feather**. Taking it changes the jump with **Set jump**: one more jump in the air.
5. Select **Kill Zone**. A fall sends you back to the last checkpoint with **Teleport**.
6. Read *Ladders, ledges and zip lines* and *Parkour*. Try it: select **Jump Pad** and raise the force of its **Launch**.

### Combat: Arena Trial

Menu: **Tools > Strand > Demos > Combat: Arena Trial** · Scene: `Assets/Strand Demos/Scenes/7 Combat - Arena Trial.unity`  
Comes with: `com.helixstudios.strand.melee` · Modules in its Events: Behavior, Character, Melee, Shooter, Stats

Two waves of enemies come through the arena gate. Fight with a sword and shield (combos, blocks, parries) and a spark wand; goblins and a brute chase you and swing, a crossbow tower shoots, and health bars show who is winning. Melee, Shooter, Stats, Character and Behavior working together, all with Events.

**Guided tour:** Arena Trial

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: survive both waves. The left mouse attacks, the right one blocks and **F** casts a spark. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Game**. *Waves* sends a command to each enemy and waits with **Wait until** until they are all down.
4. Select **Goblin 1**. *Charge* runs to you with **Move to**, *Swing* attacks with **Attack** when **In reach**, and *Die* runs on **When an attribute runs out**.
5. Select **Crossbow**. A tower that shoots: **Aim at** and **Fire** in a loop.
6. Read *Melee combat* and *Health, damage and stats*.

### Modules: The Mushroom Gate

Menu: **Tools > Strand > Demos > Modules: The Mushroom Gate** · Scene: `Assets/Strand Demos/Scenes/4 Modules - The Mushroom Gate.unity`  
Comes with: `com.helixstudios.strand.quest` · Modules in its Events: Dialogue, Inventory, Quest

A small village with Dialogue, Quest and Inventory: talk to the guard, accept his quest, pick mushrooms, loot a chest, drink a potion and open the gate. Save and load keep it all.

**Guided tour:** The Mushroom Gate

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: talk to the guard with **E**, pick the mushrooms, loot the chest and open the gate. **F5** saves, **F9** loads. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Guard**. A **Choice** starts the quest with **Start quest**; when you bring the mushrooms, **Remove item** takes them.
4. Select **Mushroom 1**. Picking it adds an item with **Add item** and counts for the quest with **Add task progress**.
5. Select **Gate**. It opens by itself when the quest is done: **When a quest changes**.
6. Read *Saving the game*: one save keeps the quest, the backpack and the variables.

## One scene per module

One scene for each module, to see all it can do. Each needs the package it comes with.

### Module: Behavior

Menu: **Tools > Strand > Demos > Modules > Behavior** · Scene: `Assets/Strand Demos/Modules/Behavior.unity`  
Comes with: `com.helixstudios.strand.behavior` · Modules in its Events: Behavior, Character

Four agents, four ways to decide. The red Guard is a state machine: it patrols, chases you when it sees you, searches where it lost you (a sub-behavior) and sends you back to the start. The blue Courier runs a behavior tree: it greets you while you are near, delivers a parcel with a blinking lamp, or wanders. The green Villager scores its options from its hunger and energy: eat, sleep, wander, or flee from you. The yellow Builder plans how to keep its fire lit; stand by the tree and it picks sticks instead. Select an agent while playing to see its state, plan, running node and blackboard. No sounds.

**Guided tour:** Four ways to decide

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: walk near each agent and watch it react. The panel on the left lists every key. Keep it playing for the next steps.
3. Select the red **Guard**. Each state is an Event with **When a state starts**, and **Change state** moves between them. The Inspector shows the state it is in.
4. Select the blue **Courier**. *Work* is a behavior tree: **Do in order**, **Do at the same time** and **Cooldown**. The Inspector marks the node that is running.
5. Select the green **Villager**. **Do the best option** scores each **Option** from its hunger and energy and does the best one.
6. Select the yellow **Builder**. **Plan and act** chains actions (**Action**) to reach its goal (**Goal**): keep the fire lit.
7. Read *States without a graph*, *Behavior trees*, *Decisions* and *Goals and plans*.

### Module: Camera

Menu: **Tools > Strand > Demos > Modules > Camera** · Scene: `Assets/Strand Demos/Modules/Camera.unity`  
Comes with: `com.helixstudios.strand.camera` · Modules in its Events: Camera, Character

The Camera module alone, around the Character demo's platform: third person, first person, top down, a fixed side shot, an orbit and a lock-on, with blends, zoom, shoulder switch, shake, kick and a shot that follows the ragdoll.

**Guided tour:** The Camera module

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: **1** to **6** change the shot, **Q** shakes, **E** kicks and **H** sends the body flying. **Esc** frees the cursor to click in the Editor. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Main Camera**. Each number is a tiny Event with **Change shot**; the shots themselves are set up in the Inspector.
4. Select **Platform**. When the body lands, **On collision** shakes the camera with **Shake camera**.
5. Select **Player**. The super hit follows the flight with its own shot, then **Revert to previous shot** gives the camera back.
6. Read *Main Camera and Shot Cameras* and *Shake, kick and zoom*. Then walk the park in *Camera: Camera Tour*.

### Module: Character

Menu: **Tools > Strand > Demos > Modules > Character** · Scene: `Assets/Strand Demos/Modules/Character.unity`  
Comes with: `com.helixstudios.strand.character` · Modules in its Events: Character

The Character module alone, on a round platform: walk, run, jump, crouch and every action of an Action Set (dodge, roll, slide, wave, prone, walk toggle, an idle gesture).

**Guided tour:** The Character module

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: try **Shift**, **Space**, **C**, **Alt**, **V** and **Z**, then **H** for a super hit. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Player**. *Look at the ball* turns the head with **Look at**. *H super hit* pushes the body with **Push**, drops it into **Start ragdoll** and stands it up with **Recover from ragdoll**.
4. Walking, jumping and the actions need no Events: they are settings of the **Strand Character** component and its Action Set. Read *Characters that move* and *Jumps, landings and steps*.

### Module: Core toolbox

Menu: **Tools > Strand > Demos > Modules > Core** · Scene: `Assets/Strand Demos/Modules/Core.unity`  
Comes with: `com.helixstudios.strand.character` · Modules in its Events: Character

The everyday tools of Strand in one place. Walk near a coin and press F: the nearest one goes into a list, and the line at the top counts them and says how far the next is. B finds the crates around you, colors each one and blows them away. G throws balls that are reused instead of made again. H (or the Hat toggle) puts a hat on the character's head. Tab locks on to the nearest dummy, which turns to face you. The Game speed slider and the Hat toggle are tied to variables both ways. Press ` for the console and type spawn 5. Select Game while playing to see its lists and objects. No sounds.

**Guided tour:** The Core toolbox

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: walk to a coin and press **F**, press **B** near the crates, **G** throws balls, **H** puts on the hat and **Tab** locks on. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Game**. *Pick up the nearest coin* finds it with **Nearest** and adds it to the *collected* list with **Add to list**: watch the list grow in the Inspector.
4. Select **Player**. *Lock on* finds the nearest dummy and sets it as the target with **Set target**; *Show the target* reacts with **When the target changes**.
5. Back on **Game**, read *Blast the crates*: **Objects in area** finds what is around, **Keep where** keeps the crates, **For each** colors each one and **Explosion** throws them.
6. Press **`** and type `spawn 5`: the console runs *Console: spawn*. Read *Lists and objects* and *Zones and hits*.

### Module: Destruction

Menu: **Tools > Strand > Demos > Modules > Destruction** · Scene: `Assets/Strand Demos/Modules/Destruction.unity`  
Comes with: `com.helixstudios.strand.destruction` · Modules in its Events: Character, Destruction, Stats

Dismemberment and destructible objects with Shooter and Melee: a sword and three guns against dummies that lose their limbs (cut off with caps and blood) and fall into their ragdoll, and crates, explosive barrels, stone pillars and a plank wall that break into pieces cut from their own mesh and come back. No sounds.

**Guided tour:** Limbs and things that break

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: cut the dummies with the sword (left mouse) or take a gun with **1-3**, and break the crates and barrels. **Esc** frees the cursor to click in the Editor. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Dummy 1**. When it falls it stands up whole again: **Mend limbs** puts back the limbs it lost.
4. Limbs and breakable objects need no Events: they are the **Dismember** and **Destructible** components. To react, use **When a limb is severed** and **When it breaks**. Read *Destruction: limbs and broken objects*.

### Module: Dialogue

Menu: **Tools > Strand > Demos > Modules > Dialogue** · Scene: `Assets/Strand Demos/Modules/Dialogue.unity`  
Comes with: `com.helixstudios.strand.dialogue` · Modules in its Events: Character, Dialogue

Conversations with Character and Camera: Mira, an actor with expression portraits, answers from a menu that loops (options once, greyed until earned, random news, gestures, her own camera shot) and tours the four box styles. Rook asks for a password with a timer and shuffled answers. A sign narrates, Pip and Tess chat in bubbles while you walk, pads switch the style and H shows the history. No sounds.

**Guided tour:** Conversations

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: walk up to Mira and press **E**. Pick answers with the numbers; **H** shows the history. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Mira**. *Talk to Mira* says lines with **Say** and offers answers with **Choice** and **Option**; **Was visited** remembers what you already asked.
4. Select **Pip**. Pip and Tess chat in bubbles with **Bubble** while you keep walking.
5. Select **Player**. **When a conversation starts** stops you and **When a conversation ends** lets you walk again.
6. Read *Conversations* and *Actors, menus, bubbles and styles*. Try it: step on a pad to change the box style.

### Module: Inventory

Menu: **Tools > Strand > Demos > Modules > Inventory** · Scene: `Assets/Strand Demos/Modules/Inventory.unity`  
Comes with: `com.helixstudios.strand.inventory` · Modules in its Events: Inventory

Inventory with Character and Camera: a grid backpack where items take their own shape, kinds of items, gems in sword sockets, durability on each copy and a hotbar with potion cooldowns. Mara's stall sells and buys for gold, silver and copper; the old chest opens beside your backpack; the anvil and the alchemy table craft, and anything with parts can be taken apart. No sounds.

**Guided tour:** Backpack, shop and crafting

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: **I** opens the backpack; walk up to Mara, the chest and the anvil and press **E**. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Mara**. **E** near her opens her shop with **Open shop**, and **When an item is bought** lets her answer a sale.
4. Select **Anvil**. **Open crafting** opens the recipes it can make.
5. Select **Training Dummy**. Each hit wears down the sword you wear: **Worn in slot** finds it and **Set item value** lowers that copy's durability.
6. Items, recipes and shops are assets. Read *Items and bags*, *Money and shops* and *Crafting and equipment*.

### Module: Melee

Menu: **Tools > Strand > Demos > Modules > Melee** · Scene: `Assets/Strand Demos/Modules/Melee.unity`  
Comes with: `com.helixstudios.strand.melee` · Modules in its Events: Camera, Character, Melee, Stats

Sword combat with Character and Stats: a combo tree (taps, a heavy button that branches, a charged slash, attacks that cost stamina), blade sweeps with a trail, hit pause, lunges, lock-on with a camera that frames you and your target, a shield knight whose guard breaks, an armored brute whose poise holds until it breaks, and executions. No sounds.

**Guided tour:** Sword combat

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: slash with the left mouse, block with the right, **Tab** locks on and **F** executes an open foe. **Esc** frees the cursor to click in the Editor. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Shield Knight**. It keeps its guard up with **Block**; hit it enough and **When its guard breaks** leaves it open.
4. Select **Armored Brute**. It attacks with **Attack** when **In reach**, and **When its poise breaks** staggers it for a while.
5. Select **Player**. **F** runs **Execute**, and *Lock on* changes the camera shot on **When its target changes**.
6. The combo tree and the sword are assets, not Events. Read *Melee combat*, *Parry, perfect dodge and counter* and *Combos, charges, targets and executions*.

### Module: Perception

Menu: **Tools > Strand > Demos > Modules > Perception** · Scene: `Assets/Strand Demos/Modules/Perception.unity`  
Comes with: `com.helixstudios.strand.perception` · Modules in its Events: Behavior, Character, Perception

Stealth at night with Behavior and Character: steal the gem and get back to the gate. Guards notice you faster in lamplight, up close and when you run; bushes, tall grass (crouched) and darkness hide you, a hedge hides you but not your steps, a glass pane shows you but muffles them, a generator drowns them. A tracker follows your scent, guards alert each other, and the empty pedestal gives you away. No sounds.

**Guided tour:** Stealth at night

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: steal the gem. Crouch with **C** in the grass and the dark; run with **Shift** to hear how loud it is. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Guard West**. **When awareness changes** takes it from calm to wary to sure, and each level changes its state. **Alert others** tells the others.
4. Select **Tracker**. When it picks up your scent it follows it with **Scent to follow**, step by step.
5. Select **Gem**. Taking it marks the pedestal with **Tamper with evidence**; a guard who walks by notices with **When it notices evidence** and raises the alarm.
6. Read *Stealth: awareness and senses*. Try it: whistle with **Q** behind the generator, where the noise drowns your steps.

### Module: Quests

Menu: **Tools > Strand > Demos > Modules > Quests** · Scene: `Assets/Strand Demos/Modules/Quests.unity`  
Comes with: `com.helixstudios.strand.quest` · Modules in its Events: Character, Dialogue, Quest

Quests with Character, Camera and Dialogue: the Warden hands out a quest with a task tree (squash five slimes and their nest, then report) and an escort (Pip follows you home). Field Notes hides its tasks until you find each creature, and the Vault opens with a key or five crystals, counted from a variable. A compass, screen markers and a minimap point the way; J opens the journal with tabs and tracking. No sounds.

**Guided tour:** Quests and markers

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: talk to the Warden with **E**, then squash the slimes. **J** opens the journal. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Warden**. His answers start quests with **Start quest** and finish tasks with **Complete task**.
4. Select **Slime 1**. Squashing it counts with **Add task progress**, only while **Task is** says the task is active.
5. Select **Player**. **Show point of interest** puts a marker on the compass, on screen and on the minimap.
6. Quests and their tasks are assets. Read *Quests and tasks* and *Task trees, markers and the journal*.

### Module: Stats

Menu: **Tools > Strand > Demos > Modules > Stats** · Scene: `Assets/Strand Demos/Modules/Stats.unity`  
Comes with: `com.helixstudios.strand.stats` · Modules in its Events: Stats

RPG stats with Character: hit training dummies with a damage formula (attack + a die, with a critical chance) that their defense softens; breaking one gives experience and levels you up. Zones add effects (stacking poison, regeneration, might, a curse) and a fountain cleanses; a boulder needs a strength roll. Hearts, bars, stat texts, an effect list and floating numbers. No sounds.

**Guided tour:** RPG stats

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: hit the dummies with **F**, walk into the zones and push the boulder with **E**. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Straw Dummy**. *Hit* works out the damage with **Formula** (attack plus a die) and deals it with **Damage**; *Broken* gives experience with **Add experience**.
4. Select **Poison Pool**. **Add effect** adds a poison that stacks up to three times; how long it lasts and how often it ticks are set on the effect asset.
5. Select **Player**. **When it levels up** heals you on a new level, and **While an effect lasts** makes the poison drain stamina too.
6. Read *Health, damage and stats* and *Formulas, levels and classes*.

### Modules: Plaza

Menu: **Tools > Strand > Demos > Modules > Plaza** · Scene: `Assets/Strand Demos/Modules/Plaza.unity`  
Comes with: `com.helixstudios.strand.interaction` · Modules in its Events: Behavior, Character, Dialogue, Interaction, Inventory, Quest

Dialogue, Quest, Interaction, Behavior and Inventory around four NPCs: Rosa wants apples (and knows a pear when she sees one), Tom lost his glasses, Ivy waters her garden and Pip follows you. Everyone talks, greets and reacts.

**Guided tour:** The Plaza

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: walk up to Rosa and press **E**. Help her and Tom; **I** opens the backpack and **J** the journal. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Rosa**. **E** runs *Talk* through **When used**; she looks in your bag with **Has item** and moves the quest on with **Add task progress**.
4. Select **Tom**. Each of his states is an Event with **When a state starts**: he sits, strolls with **Walk to**, and stops to face you when you come near.
5. Select **Player**. **When something comes into focus** shows what **E** would do with the thing in front of you.
6. Read *Buttons, pickups, seats and cover*, then *Conversations*, *Quests and tasks* and *Items and bags*.

### Modules: Shooter

Menu: **Tools > Strand > Demos > Modules > Shooter** · Scene: `Assets/Strand Demos/Modules/Shooter.unity`  
Comes with: `com.helixstudios.strand.shooter` · Modules in its Events: Camera, Character, Shooter, Stats

Eight guns and what they can do: sights (down the sights, a scope, a laser), bullets that go through, a grenade arc pushed by the wind, a flamethrower, a minigun that spins up, a homing rocket, a flashlight; surfaces that answer shots their own way, leaning out of cover at a sentry turret, a top-down yard and a side gallery aimed with the mouse.

**Guided tour:** Eight guns

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: fire with the left mouse, aim with the right, **1-8** change guns and **Q / E** lean. **Esc** frees the cursor to click in the Editor. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Wind Pad**. Stepping on it sets the wind with **Set wind**: watch the grenade arc bend.
4. Select **Yard Zone**. Walking in switches to a top-down shot with **Change shot** and aims with the mouse with **Set gun aim**.
5. Select **Ammo Crate**. **Add ammo** refills the gun in your hands.
6. Each gun is an asset with its sight, bullets and sounds. Read *Guns and shooting*, *Sights, scopes and leaning* and *Flamethrowers, miniguns and rockets*.

### Modules: Shooting Range

Menu: **Tools > Strand > Demos > Modules > Range** · Scene: `Assets/Strand Demos/Modules/Range.unity`  
Comes with: `com.helixstudios.strand.shooter` · Modules in its Events: Camera, Character, Shooter, Stats

Shooter, Camera and Character together: four guns held with IK (pistol, rifle, shotgun, grenade launcher), aiming over the shoulder or in first person, reloads by hand, recoil, spread, muzzle flashes, impacts, 3D sounds, a crosshair and ammo HUD, dummies that fall into their ragdoll and stand up again, swinging plates and crates to blow up.

**Guided tour:** The Shooting Range

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: shoot the dummies and the plates. **1-4** change guns, **V** goes first person and **X** switches shoulder. **Esc** frees the cursor to click in the Editor. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Dummy 1**. When its health runs out, **When an attribute runs out** drops it into **Start ragdoll**, waits and stands it up with full health (**Fill attribute**).
4. Select **Runner**. A moving target: **Walk to** back and forth in a loop.
5. Select **Main Camera**. **V** and **X** change the shot with **Change shot** and **Switch shoulder**.
6. Read *Guns and shooting* and *Main Camera and Shot Cameras*.
