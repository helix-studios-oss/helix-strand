# Strand demos and guided tours

Every demo is a scene made only with Strand Events. Open one from **Tools > Strand > Demos**, or from the
**Demos** page of the Guide (**Tools > Strand > Guide**), which also has a page for each demo with its
objects and their Events: click one to open the demo with that object selected.

Every demo has a **guided tour** in the Guide (side bar, *Demo tours*). Its steps open the demo, press Play
and select the objects that matter, and they tick themselves as you go. The same steps are below.

**The scenes** live in `Assets/Strand Modules`, one folder per module. Building a demo again replaces its scene, so
copy it before you change it.

**The characters** are one prefab, the project asset with the label `StrandDemoCharacter` (in the sample project, a
wooden mannequin), with one color per role. Without the Character package, or with no asset with that label,
the same demos build with simple shapes and play the same.

**How to read a demo:** open it, press Play, then select an object in the Hierarchy. Its **Strand Event**
components show each Event, and while it plays the running step is highlighted. Global and Local Variables
show their live values.

## Basics: the door and the key

Menu: **Tools > Strand > Demos > Basics: Door and Key** · Scene: `Assets/Strand Modules/Basics/Basics.unity`  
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

## Module: Behavior

Menu: **Tools > Strand > Demos > Modules > Behavior** · Scene: `Assets/Strand Modules/Behavior/Behavior.unity`  
Comes with: `com.helixstudios.strand.behavior`

Four agents, four ways to decide. The red Guard is a state machine: it patrols, chases you when it sees you, searches where it lost you (a sub-behavior) and sends you back to the start. The blue Courier runs a behavior tree: it greets you while you are near, delivers a parcel with a blinking lamp, or wanders. The green Villager scores its options from its hunger and energy: eat, sleep, wander, or flee from you. The brown Builder plans how to keep its fire lit; stand by the tree and it picks sticks instead. Select an agent while playing to see its state, plan, running node and blackboard. No sounds.

**Guided tour:** Four ways to decide

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: walk near each agent and watch it react. The panel on the left lists every key. Keep it playing for the next steps.
3. Select the red **Guard**. Each state is an Event with **When a state starts**, and **Change state** moves between them. The Inspector shows the state it is in.
4. Select the blue **Courier**. *Work* is a behavior tree: **Do in order**, **Do at the same time** and **Cooldown**. The Inspector marks the node that is running.
5. Select the green **Villager**. **Do the best option** scores each **Option** from its hunger and energy and does the best one.
6. Select the brown **Builder**. **Plan and act** chains actions (**Action**) to reach its goal (**Goal**): keep the fire lit.
7. Read *States without a graph*, *Behavior trees*, *Decisions* and *Goals and plans*.

## Module: Camera

Menu: **Tools > Strand > Demos > Modules > Camera** · Scene: `Assets/Strand Modules/Camera/Camera.unity`  
Comes with: `com.helixstudios.strand.camera`

The Camera module alone, around the Character demo's platform: third person, first person, top down, a fixed side shot, an orbit and a lock-on, with blends, zoom, shoulder switch, shake, kick and a shot that follows the ragdoll.

**Guided tour:** The Camera module

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: **1** to **6** change the shot, **Q** shakes, **E** kicks and **H** sends the body flying. **Esc** frees the cursor to click in the Editor. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Main Camera**. Each number is a tiny Event with **Change shot**; the shots themselves are set up in the Inspector.
4. Select **Platform**. When the body lands, **On collision** shakes the camera with **Shake camera**.
5. Select **Player**. The super hit follows the flight with its own shot, then **Revert to previous shot** gives the camera back.
6. Read *Main Camera and Shot Cameras* and *Shake, kick and zoom*.

## Module: Character

Menu: **Tools > Strand > Demos > Modules > Character** · Scene: `Assets/Strand Modules/Character/Character.unity`  
Comes with: `com.helixstudios.strand.character`

The Character module alone, on a round platform: walk, run, jump, crouch and every action of an Action Set (dodge, roll, slide, wave, prone, walk toggle, an idle gesture).

**Guided tour:** The Character module

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: try **Shift**, **Space**, **C**, **Alt**, **V** and **Z**, then **H** for a super hit. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Player**. *Look at the ball* turns the head with **Look at**. *H super hit* pushes the body with **Push**, drops it into **Start ragdoll** and stands it up with **Recover from ragdoll**.
4. Walking, jumping and the actions need no Events: they are settings of the **Strand Character** component and its Action Set. Read *Characters that move* and *Jumps, landings and steps*.

## Module: Core toolbox

Menu: **Tools > Strand > Demos > Modules > Core** · Scene: `Assets/Strand Modules/Core/Core.unity`  
Comes with: `com.helixstudios.strand.character`

The everyday tools of Strand in one place. Walk near a coin and press F: the nearest one goes into a list, and the line at the top counts them and says how far the next is. B finds the crates around you, colors each one and blows them away. G throws balls that are reused instead of made again. H (or the Hat toggle) puts a hat on the character's head. Tab locks on to the nearest dummy, which turns to face you. The Game speed slider and the Hat toggle are tied to variables both ways. Press ` for the console and type spawn 5. Select Game while playing to see its lists and objects. No sounds.

**Guided tour:** The Core toolbox

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: walk to a coin and press **F**, press **B** near the crates, **G** throws balls, **H** puts on the hat and **Tab** locks on. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Game**. *Pick up the nearest coin* finds it with **Nearest** and adds it to the *collected* list with **Add to list**: watch the list grow in the Inspector.
4. Select **Player**. *Lock on* finds the nearest dummy and sets it as the target with **Set target**; *Show the target* reacts with **When the target changes**.
5. Back on **Game**, read *Blast the crates*: **Objects in area** finds what is around, **Keep where** keeps the crates, **For each** colors each one and **Explosion** throws them.
6. Press **`** and type `spawn 5`: the console runs *Console: spawn*. Read *Lists and objects* and *Zones and hits*.

## Module: Destruction

Menu: **Tools > Strand > Demos > Modules > Destruction** · Scene: `Assets/Strand Modules/Destruction/Destruction.unity`  
Comes with: `com.helixstudios.strand.destruction`

Dismemberment and destructible objects with Shooter and Melee: a sword and three guns against dummies that lose their limbs (cut off with caps and blood) and fall into their ragdoll, and crates, explosive barrels, stone pillars and a plank wall that break into pieces cut from their own mesh and come back. No sounds.

**Guided tour:** Limbs and things that break

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: cut the dummies with the sword (left mouse) or take a gun with **1-3**, and break the crates and barrels. **Esc** frees the cursor to click in the Editor. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Dummy 1**. When it falls it stands up whole again: **Mend limbs** puts back the limbs it lost.
4. Limbs and breakable objects need no Events: they are the **Dismember** and **Destructible** components. To react, use **When a limb is severed** and **When it breaks**. Read *Destruction: limbs and broken objects*.

## Module: Dialogue

Menu: **Tools > Strand > Demos > Modules > Dialogue** · Scene: `Assets/Strand Modules/Dialogue/Dialogue.unity`  
Comes with: `com.helixstudios.strand.dialogue`

Conversations with Character and Camera: Mira, an actor with expression portraits, answers from a menu that loops (options once, greyed until earned, random news, gestures, her own camera shot) and tours the four box styles. Rook asks for a password with a timer and shuffled answers. A sign narrates, Pip and Tess chat in bubbles while you walk, pads switch the style and H shows the history. No sounds.

**Guided tour:** Conversations

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: walk up to Mira and press **E**. Pick answers with the numbers; **H** shows the history. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Mira**. *Talk to Mira* says lines with **Say** and offers answers with **Choice** and **Option**; **Was visited** remembers what you already asked.
4. Select **Pip**. Pip and Tess chat in bubbles with **Bubble** while you keep walking.
5. Select **Player**. **When a conversation starts** stops you and **When a conversation ends** lets you walk again.
6. Read *Conversations* and *Actors, menus, bubbles and styles*. Try it: step on a pad to change the box style.

## Module: Freeflow

Menu: **Tools > Strand > Demos > Modules > Freeflow** · Scene: `Assets/Strand Modules/Freeflow/Freeflow.unity`  
Comes with: `com.helixstudios.strand.freeflow`

A fight against four with two punches: point at an enemy and strike, and the fighter glides to it. A mark over a head warns of an attack: counter it or dodge. When they are all down, the fight starts again.

**Guided tour:** One against four

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: point at an enemy with **WASD** and strike with the **left mouse**; when a mark shows over a head, counter with the **right mouse** or dodge with **Alt**. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Player**. In its **Strand Freeflow Fighter**, *Moves* says which state each blow plays and at what second it lands. Its Events only show the combo: **When its blow lands** and **Combo**.
4. Select **Fight**. The enemies are its children, and **Strand Freeflow Director** gives them turns to attack. **When the fight ends** starts it again.
5. Select **Enemy 1**. Its **Strand Freeflow Enemy** has its health, how close it circles and the blow it throws.
6. Read *Freeflow fights*. Try it: raise *Max Attackers* in the director's *Turns*.

## Module: Inventory

Menu: **Tools > Strand > Demos > Modules > Inventory** · Scene: `Assets/Strand Modules/Inventory/Inventory.unity`  
Comes with: `com.helixstudios.strand.inventory`

Inventory with Character and Camera: a grid backpack where items take their own shape, kinds of items, gems in sword sockets, durability on each copy and a hotbar with potion cooldowns. Mara's stall sells and buys for gold, silver and copper; the old chest opens beside your backpack; the anvil and the alchemy table craft, and anything with parts can be taken apart. No sounds.

**Guided tour:** Backpack, shop and crafting

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: **I** opens the backpack; walk up to Mara, the chest and the anvil and press **E**. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Mara**. **E** near her opens her shop with **Open shop**, and **When an item is bought** lets her answer a sale.
4. Select **Anvil**. **Open crafting** opens the recipes it can make.
5. Select **Training Dummy**. Each hit wears down the sword you wear: **Worn in slot** finds it and **Set item value** lowers that copy's durability.
6. Items, recipes and shops are assets. Read *Items and bags*, *Money and shops* and *Crafting and equipment*.

## Module: Locomotion

Menu: **Tools > Strand > Demos > Modules > Locomotion** · Scene: `Assets/Strand Modules/Locomotion/Locomotion.unity`  
Comes with: `com.helixstudios.strand.locomotion`

One character, many ways to move: walk, run and sprint, turn to where it goes or keep looking where the camera looks, aim, and hold a rifle or a pistol over the same legs.

**Guided tour:** Gaits and overlays

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: **1** walks, **2** runs, **Shift** sprints, **R** turns with the camera and **Q** changes what it holds. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Player**. **1** and **2** run **Set gait**; **When the gait changes** tells the rest of the game.
4. In its **Strand Locomotion**, open *Gaits*. Each gait has a speed forward, sideways and back: change one while it plays.
5. Open *Overlays*. The rifle and the pistol are assets: a clip for the upper body and the object in the hand, over the same legs. Double-click one to see it.
6. Read *Gaits, strafing, aiming and overlays*. Try it: add a third overlay with a clip of your own.

## Module: Melee

Menu: **Tools > Strand > Demos > Modules > Melee** · Scene: `Assets/Strand Modules/Melee/Melee.unity`  
Comes with: `com.helixstudios.strand.melee`

Sword combat with Character and Stats: a combo tree (taps, a heavy button that branches, a charged slash, attacks that cost stamina), blade sweeps with a trail, hit pause, lunges, lock-on with a camera that frames you and your target, a shield knight whose guard breaks, an armored brute whose poise holds until it breaks, and executions. No sounds.

**Guided tour:** Sword combat

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: slash with the left mouse, block with the right, **Tab** locks on and **F** executes an open foe. **Esc** frees the cursor to click in the Editor. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Shield Knight**. It keeps its guard up with **Block**; hit it enough and **When its guard breaks** leaves it open.
4. Select **Armored Brute**. It attacks with **Attack** when **In reach**, and **When its poise breaks** staggers it for a while.
5. Select **Player**. **F** runs **Execute**, and *Lock on* changes the camera shot on **When its target changes**.
6. The combo tree and the sword are assets, not Events. Read *Melee combat*, *Parry, perfect dodge and counter* and *Combos, charges, targets and executions*.

## Module: Mounts

Menu: **Tools > Strand > Demos > Modules > Mounts** · Scene: `Assets/Strand Modules/Mounts/Mounts.unity`  
Comes with: `com.helixstudios.strand.mounts`

A hover bike to ride: get on from the nearest side, speed up through its gaits, jump, get off and whistle for it. A horse is the same component on a model with its animations.

**Guided tour:** Riding

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: **E** gets on and off, **Shift** speeds up, **Space** jumps and **U** whistles for the bike. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Hover Bike**. **Strand Mount** has its gaits, its turning and the points for the rider's hands and feet; **When its gait changes** fires when it goes from one gait to the next.
4. Select **Player**. **Strand Rider** has the keys; **When riding starts** and **When riding ends** say when it is on or off.
5. Read *Mounts*. Try it: in *Gaits* of the bike, raise *Gallop Speed*, or put your own model under it.

## Module: Perception

Menu: **Tools > Strand > Demos > Modules > Perception** · Scene: `Assets/Strand Modules/Perception/Perception.unity`  
Comes with: `com.helixstudios.strand.perception`

Stealth at night with Behavior and Character: steal the gem and get back to the gate. Guards notice you faster in lamplight, up close and when you run; bushes, tall grass (crouched) and darkness hide you, a hedge hides you but not your steps, a glass pane shows you but muffles them, a generator drowns them. A tracker follows your scent, guards alert each other, and the empty pedestal gives you away. No sounds.

**Guided tour:** Stealth at night

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: steal the gem. Crouch with **C** in the grass and the dark; run with **Shift** to hear how loud it is. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Guard West**. **When awareness changes** takes it from calm to wary to sure, and each level changes its state. **Alert others** tells the others.
4. Select **Tracker**. When it picks up your scent it follows it with **Scent to follow**, step by step.
5. Select **Gem**. Taking it marks the pedestal with **Tamper with evidence**; a guard who walks by notices with **When it notices evidence** and raises the alarm.
6. Read *Stealth: awareness and senses*. Try it: whistle with **Q** behind the generator, where the noise drowns your steps.

## Module: Quests

Menu: **Tools > Strand > Demos > Modules > Quests** · Scene: `Assets/Strand Modules/Quests/Quests.unity`  
Comes with: `com.helixstudios.strand.quest`

Quests with Character, Camera and Dialogue: the Warden hands out a quest with a task tree (squash five slimes and their nest, then report) and an escort (Pip follows you home). Field Notes hides its tasks until you find each creature, and the Vault opens with a key or five crystals, counted from a variable. A compass, screen markers and a minimap point the way; J opens the journal with tabs and tracking. No sounds.

**Guided tour:** Quests and markers

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: talk to the Warden with **E**, then squash the slimes. **J** opens the journal. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Warden**. His answers start quests with **Start quest** and finish tasks with **Complete task**.
4. Select **Slime 1**. Squashing it counts with **Add task progress**, only while **Task is** says the task is active.
5. Select **Player**. **Show point of interest** puts a marker on the compass, on screen and on the minimap.
6. Quests and their tasks are assets. Read *Quests and tasks* and *Task trees, markers and the journal*.

## Module: Ragdoll

Menu: **Tools > Strand > Demos > Modules > Ragdoll** · Scene: `Assets/Strand Modules/Ragdoll/Ragdoll.unity`  
Comes with: `com.helixstudios.strand.ragdoll`

Four bodies and four ways to hit them: a light blow swings a limb, a hard one knocks the body down, an arm goes limp, and you can fall too. Whoever falls gets up by itself, from its back or from its belly.

**Guided tour:** Hits and falls

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: **1** swings a limb, **2** knocks a body down, **3** leaves an arm limp and **F** makes you fall. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Game**. The two hits are the same Instruction, **Ragdoll hit**: only *Force* changes. How much force a body stands is in its **Strand Ragdoll**, under *Reactions*.
4. Select **Arm**. **Go limp** leaves a part of the body to physics while the rest goes on with its animation; **Stop going limp** gives it back.
5. Select **Hard**. No Event makes it stand: the component does, from its back or its belly. Its only Event listens with **When it gets up**.
6. Read *Ragdolls: hits, falls and getting up*. Try it: raise the *Force* of the first hit until it knocks **Light** down.

## Module: Stats

Menu: **Tools > Strand > Demos > Modules > Stats** · Scene: `Assets/Strand Modules/Stats/Stats.unity`  
Comes with: `com.helixstudios.strand.stats`

RPG stats with Character: hit training dummies with a damage formula (attack + a die, with a critical chance) that their defense softens; breaking one gives experience and levels you up. Zones add effects (stacking poison, regeneration, might, a curse) and a fountain cleanses; a boulder needs a strength roll. Hearts, bars, stat texts, an effect list and floating numbers. No sounds.

**Guided tour:** RPG stats

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: hit the dummies with **F**, walk into the zones and push the boulder with **E**. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Straw Dummy**. *Hit* works out the damage with **Formula** (attack plus a die) and deals it with **Damage**; *Broken* gives experience with **Add experience**.
4. Select **Poison Pool**. **Add effect** adds a poison that stacks up to three times; how long it lasts and how often it ticks are set on the effect asset.
5. Select **Player**. **When it levels up** heals you on a new level, and **While an effect lasts** makes the poison drain stamina too.
6. Read *Health, damage and stats* and *Formulas, levels and classes*.

## Module: Traversal

Menu: **Tools > Strand > Demos > Modules > Traversal** · Scene: `Assets/Strand Modules/Traversal/Traversal.unity`  
Comes with: `com.helixstudios.strand.traversal`

A small course: vault a low wall, slide under a bar, climb onto a block, hang from a ledge, go up a ladder and come down a zip line. Jump and crouch do it all; the character measures what is in front of it.

**Guided tour:** Walls, ledges and a rope

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: **Space** vaults the wall, climbs the block and grabs the ledge; **C** slides while you run; walk into the ladder to climb it. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Player**. **When it does parkour** fires on every move and **When it grabs** when it holds on to something. No Event makes the moves: **Strand Parkour** measures what is in front.
4. In its **Strand Parkour**, *Moves* turns each move on or off and *Sizes* says how high it can vault, step and climb.
5. Select **Ledge**. The box behind it is only a box: the **Strand Ledge** marks the edge. The ladder and the rope work the same way.
6. Read *Ladders, ledges and zip lines* and *Parkour*. Try it: make **High Block** lower until it climbs it instead of hanging.

## Module: VFX

Menu: **Tools > Strand > Demos > Modules > VFX** · Scene: `Assets/Strand Modules/VFX/VFX.unity`  
Comes with: `com.helixstudios.strand.vfx`

The death effect with Character and Stats: three dummies and the player break into translucent cubes that glitch, fall, bounce and go out like sparks. One dies as it stands, one falls into its ragdoll first, one bursts with bigger cubes. Everyone comes back. No sounds.

**Guided tour:** A death that glitches

1. Open the demo. The first time, it builds the scene for you.
2. **Dummy 1** is selected. In its **Strand Death Effect**, press **Preview**: the effect plays in the Scene view without entering Play mode. Change *Glitch* or the cube *Size* and preview again.
3. Press Play and kill the dummies with **1**, **2** and **3** (**K**: the three, **4**: yourself). Dummy 2 falls into its ragdoll first and breaks up on the floor. Keep it playing for the next step.
4. Select **Dummy 1**. Nothing starts its effect from Events: its health running out does. Its only Event brings it back with **When its death effect ends**, a wait and a full heal.
5. To start an effect yourself, use **Play death effect**; to bring a body back, **Restore body**. Read *Death effects: glitch cubes*.

## Modules: Plaza

Menu: **Tools > Strand > Demos > Modules > Plaza** · Scene: `Assets/Strand Modules/Plaza/Plaza.unity`  
Comes with: `com.helixstudios.strand.interaction`

Dialogue, Quest, Interaction, Behavior and Inventory around four NPCs: Rosa wants apples (and knows a pear when she sees one), Tom lost his glasses, Ivy waters her garden and Pip follows you. Everyone talks, greets and reacts.

**Guided tour:** The Plaza

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: walk up to Rosa and press **E**. Help her and Tom; **I** opens the backpack and **J** the journal. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Rosa**. **E** runs *Talk* through **When used**; she looks in your bag with **Has item** and moves the quest on with **Add task progress**.
4. Select **Tom**. Each of his states is an Event with **When a state starts**: he sits, strolls with **Walk to**, and stops to face you when you come near.
5. Select **Player**. **When something comes into focus** shows what **E** would do with the thing in front of you.
6. Read *Buttons, pickups, seats and cover*, then *Conversations*, *Quests and tasks* and *Items and bags*.

## Modules: Shooter

Menu: **Tools > Strand > Demos > Modules > Shooter** · Scene: `Assets/Strand Modules/Shooter/Shooter.unity`  
Comes with: `com.helixstudios.strand.shooter`

Eight guns and what they can do: sights (down the sights, a scope, a laser), bullets that go through, a grenade arc pushed by the wind, a flamethrower, a minigun that spins up, a homing rocket, a flashlight; surfaces that answer shots their own way, leaning out of cover at a sentry turret, a top-down yard and a side gallery aimed with the mouse.

**Guided tour:** Eight guns

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: fire with the left mouse, aim with the right, **1-8** change guns and **Q / E** lean. **Esc** frees the cursor to click in the Editor. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Wind Pad**. Stepping on it sets the wind with **Set wind**: watch the grenade arc bend.
4. Select **Yard Zone**. Walking in switches to a top-down shot with **Change shot** and aims with the mouse with **Set gun aim**.
5. Select **Ammo Crate**. **Add ammo** refills the gun in your hands.
6. Each gun is an asset with its sight, bullets and sounds. Read *Guns and shooting*, *Sights, scopes and leaning* and *Flamethrowers, miniguns and rockets*.

## Modules: Shooting Range

Menu: **Tools > Strand > Demos > Modules > Range** · Scene: `Assets/Strand Modules/Range/Range.unity`  
Comes with: `com.helixstudios.strand.shooter`

Shooter, Camera and Character together: four guns held with IK (pistol, rifle, shotgun, grenade launcher), aiming over the shoulder or in first person, reloads by hand, recoil, spread, muzzle flashes, impacts, 3D sounds, a crosshair and ammo HUD, dummies that fall into their ragdoll and stand up again, swinging plates and crates to blow up.

**Guided tour:** The Shooting Range

1. Open the demo. The first time, it builds the scene for you.
2. Press Play and try it: shoot the dummies and the plates. **1-4** change guns, **V** goes first person and **X** switches shoulder. **Esc** frees the cursor to click in the Editor. The panel on the left lists every key. Keep it playing for the next steps.
3. Select **Dummy 1**. When its health runs out, **When an attribute runs out** drops it into **Start ragdoll**, waits and stands it up with full health (**Fill attribute**).
4. Select **Runner**. A moving target: **Walk to** back and forth in a loop.
5. Select **Main Camera**. **V** and **X** change the shot with **Change shot** and **Switch shoulder**.
6. Read *Guns and shooting* and *Main Camera and Shot Cameras*.
