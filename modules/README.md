# Modules

A module adds Triggers, Instructions, Conditions and Signals to Strand. Read
[docs/registry.md](../docs/registry.md) for the manifest and registry formats and
[docs/module-authoring.md](../docs/module-authoring.md) to write one.

| Folder | Package | Status |
|---|---|---|
| [inventory](inventory/) | `com.helixstudios.strand.inventory` | 0.2.0-preview.1: items, bags, inventory window, saving |
| [quest](quest/) | `com.helixstudios.strand.quest` | 0.2.0-preview.1: quests and tasks, tracker, journal, saving |
| [dialogue](dialogue/) | `com.helixstudios.strand.dialogue` | 0.2.0-preview.1: lines, choices, speakers, dialogue box |
| [behavior](behavior/) | `com.helixstudios.strand.behavior` | 0.2.0-preview.1: states, sight and hearing, movement, patrol routes, decisions |
| [character](character/) | `com.helixstudios.strand.character` | 0.3.0-preview.1: player and scripted characters set up in the Inspector (walk, run, jump, crouch, dash), Action Sets (dodge, roll, slide, gestures, prone, idle gestures), follow camera |
| [traversal](traversal/) | `com.helixstudios.strand.traversal` | 0.2.0-preview.1: ladders, ledges, zip lines and parkour (vault, step and climb up, slide, jump up and drop to ledges, jump down; needs Character) |
| [stats](stats/) | `com.helixstudios.strand.stats` | 0.2.0-preview.1: stats and modifiers, health and other attributes, damage with defense, timed effects, health bar |
| [shooter](shooter/) | `com.helixstudios.strand.shooter` | 0.2.0-preview.1: guns with ammo, reloading, spread, pellets, projectiles and blasts (needs Stats) |
| [melee](melee/) | `com.helixstudios.strand.melee` | 0.2.0-preview.1: attacks with wind-up, strike and recovery, combos, blocks, parries, staggers, weapons that are drawn and put away, perfect dodges with slow motion and counters (needs Stats and Character) |
| [camera](camera/) | `com.helixstudios.strand.camera` | 0.3.0-preview.1: Shot Cameras set up in the Inspector (third person, first person, follow, fixed, lock-on, follow track, group, anchor peek, animation), a Main Camera that changes and reverts shots with blends, wall avoidance, shake, kick and zoom |
| [locomotion](locomotion/) | `com.helixstudios.strand.locomotion` | 0.1.0-preview.1: gaits with forward, sideways and backward speeds, facing where it goes or the camera, aiming, overlays laid over the legs (clip regions, hand IK, props) for Strand Characters |
| [interaction](interaction/) | `com.helixstudios.strand.interaction` | 0.1.0-preview.1: buttons, levers, valves, things to pick up and carry, crates to push, seats and cover that Strand Characters use with hand IK; focus, prompts and When used |
| [ragdoll](ragdoll/) | `com.helixstudios.strand.ragdoll` | 0.1.0-preview.1: hits that swing a limb or knock the body down, falls, get-ups from the back or the belly and limp body parts for Strand Characters |
| [freeflow](freeflow/) | `com.helixstudios.strand.freeflow` | 0.1.0-preview.1: freeflow fights for Strand Characters: strikes that glide to the enemy pointed at, counters on warned attacks, evades and vaults, perfect dodges with slow motion, stuns, takedowns, a combo meter, enemies that take turns and a Fight camera shot (needs Stats and Character) |
| [mounts](mounts/) | `com.helixstudios.strand.mounts` | 0.1.0-preview.1: horses and other mounts for Strand Characters: walk, trot, canter and gallop by speed, breath for galloping, jumps on the arc of the clips, getting on and off from the nearest free side along the animation, stirrup and rein IK, whistles that call the mount (needs Character) |
| [perception](perception/) | `com.helixstudios.strand.perception` | 0.1.0-preview.1: guards with awareness in stages, sight that depends on light and cover, hearing under the din, scent, touch and evidence (needs Behavior) |
| [destruction](destruction/) | `com.helixstudios.strand.destruction` | 0.1.0-preview.1: limbs that come off, objects that break into pieces and come back, explosions (needs Stats) |
| [vfx](vfx/) | `com.helixstudios.strand.vfx` | 0.1.0-preview.1: effects made from the body when a character dies (needs Stats); Unity only, without a portable core |
| [example-lights](example-lights/unity/) | `com.example.strand.lights` | Example module used by the authoring guide |

Each official module has:

- `spec/<id>-v0.md`: the rules every engine follows, and its nodes.
- `<id>.catalog.json`: the machine-readable node list (the module tests regenerate it with
  `STRAND_UPDATE_SNAPSHOTS=1`).
- `core/`: the portable C# logic (.NET Standard 2.1, no engine), tested by `tests/` with
  `dotnet test modules/Strand.Modules.slnx`.
- `unity/`: the Unity package. `Runtime/Core` is a copy of `core/` made by
  `python3 tools/unity/sync-modules.py`; edit `core/`, then sync.

Built-in modules (Tween, Audio, Input, Save & Load) live inside the Unity package under
`engines/unity/com.helixstudios.strand/Modules/`.

