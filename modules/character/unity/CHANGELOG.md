# Changelog

## [Unreleased]

- **Walk to** has a **Time limit** (`seconds`): it gives up after that many seconds, with ok = false. 0, the default, never
  gives up.

## [0.3.0-preview.1] - 2026-12-30

Actions, set up in the Inspector and shared in Action Sets.

- **Actions** section on Strand Character and the **Character Action Set** asset (Assets > Create >
  Strand > Character Action Set): a list of actions, each a type picked from a searchable list with
  an id, an input and an animation. Types: **Dodge** (where the player points or back, hits miss in
  its middle), **Roll** (low, turns where it rolls), **Slide** (while running, also from the crouch
  input), **Gesture** (an animation with named moments that may hold the character still), **Stance**
  (crouch or prone as a toggle) and **Walk Toggle** (stroll). **Idle Gestures** plays gestures after
  standing still. The player does them with their buttons; a press just before landing is remembered.
- **Module actions**: other modules add their own action types to Action Sets (Melee: Block, Parry,
  Counter, Attack, Draw, Sheathe, Switch Weapon). The Character module checks when they may start and
  hands them to the module; held actions hear when the button is let go. While a module holds the
  character, its own actions still start (a freeflow strike pressed in the middle of a glide).
- **Time scale** per character: another module can slow one character (a perfect dodge slows the
  attacker) and its Animator slows with it.
- Prone: low, slow, no jumping (jump gets up to a crouch), a **Prone** Animator parameter.
- Animator Parameters plays an action's animation (a trigger or a state of that name, cross-faded) and
  goes back to what was playing when the action is cut short.
- New nodes: Do action, Stop action, Play animation, Set stance, Face, Look at; Is doing action, Is
  prone, Is invulnerable, Is idle; Current action, Stance; When an action starts, ends, reaches a moment.
  Parameters naming an action offer a menu of the character's actions.
- A locomotion hook: the Locomotion module (Strand Locomotion) shapes top speeds, sprinting and
  facing. Without it nothing changes.
- Reflexes: another module (Traversal's parkour) may take the character over before it moves, on a
  jump or crouch press.
- Set stance crouches and stands up at once, also while another module controls the character (cover).
- **Props**: Attach prop puts a prefab on a bone (hands, feet, head, chest, hips or the whole body),
  at its own size even on rigs in centimeters, with its colliders off; Remove prop. **Clothes**: Wear
  clothes binds a skinned mesh to the character's bones by name, Take off clothes removes it.
- **Targets**: Set target, Clear target, Current target, Has target and *When the target changes*,
  for lock-on and enemy selection.
- Make invulnerable for some seconds; Set busy and Is busy (arms, one arm, legs or all), so other
  Events know that a hand is taken.
- A ragdoll hook: a component that implements **IStrandRagdollBody** (the Ragdoll module's Strand
  Ragdoll) runs Start ragdoll and Recover from ragdoll instead of the Ragdoll section.
- Character Aim: **Lean** bends the spine, chest and head out to the side (*Lean Angle*), **Down
  Sight** brings a held gun to the eye in first person (its *Sight* child, or a little over the muzzle
  line, at *Down Sight Distance*), and the **Target** hook lets a module point the aim and the facing
  somewhere else than the camera (the Shooter's cursor aim).
- **Hooks** for other modules: `Busy` holds the walking and the jump, `SpeedScale` slows it, `Allow` can
  refuse an action, and a dash can end standing still.
- **Toward A Target** (Rotation) with an empty target faces the character's own one, the lock-on.
- Fixed: the jump press that lets go of a ledge, a ladder or a zip line no longer jumps as well.
- Fixed: a dash on the ground stays on the ground. It counted as being in the air after a moment.
- Fixed: with its time almost stopped, a character on the ground no longer counts as falling.
- Fixed: the bones of the Ragdoll section are smoothed between physics steps only while physics moves
  them. Before, animated bones read far from where they are seen.

## [0.2.0-preview.1] - 2026-12-12

Characters are now set up in the Inspector, in slots, like Game Creator. Needs Strand 0.8.

- **Strand Character** has five slots, each a type picked from a searchable list with its own
  settings: **Player** (Directional, Tank, Point & Click, Follow Pointer), **Motion** (speeds, jump,
  gravity and body, every number a constant or a variable), **Driver** (Character Controller or
  NavMesh Agent), **Rotation** (where it moves, the camera, a target, the pointer, tank) and
  **Animation** (Animator parameters). Below them: **IK** (look at, feet on the ground),
  **Footsteps** (sounds by surface tag) and **Ragdoll** (with a Build button for humanoids).
- Strand Character has its own icon.
- A scene with characters and no Strand Event works: Strand Character starts Strand by itself.
- **Animator Parameters** writes each parameter in the type the controller gives it (on the ground and
  crouching as 1 or 0 for float parameters), has a **Stand** parameter (the opposite of Crouching) and
  can count Vertical Speed like Move X and Move Z (Vertical Relative), so controllers built around
  -1 to 1 floats work without changes.
- **Motion Controller** can ease its moves like Game Creator's player: **Smooth** speeds (fast at
  first, gentle near the target, round turns), **Turn Smoothing** (seconds to ease in and out of a
  turn), **Face Velocity** (turn toward where it actually goes), and for jumps **Variable Height**
  (off: every jump goes the full height) and a **Cooldown** between jumps. The defaults keep 0.1's feel.
- **IK: Lean** bends a humanoid's back with its momentum: forward when it speeds up, back when it
  slows down and into the side of a turn, bone by bone.
- Animator Parameters follow exponentially over **Damping** seconds (the same at any frame rate), with
  their own **State Damping** for on-the-ground, crouching and standing floats, and an **Air Jump**
  trigger for double jumps.
- New nodes: Start ragdoll, Recover from ragdoll, Is ragdoll. Walk to follows the NavMesh with the
  NavMesh Agent driver.
- **GameObject > Strand > Character** makes a Player, a Point & Click player or a non-player
  character, ready to move.
- *Player Controlled* is now *Is Player* (scenes keep the value). The old per-character input and
  Movement fields are gone: characters made with 0.1 come back with the default inputs and speeds,
  so set them again in the Player and Motion slots if you changed them.

## [0.1.0-preview.1] - 2026-12-11

First preview. Player and scripted characters (walk, run, jump, crouch, dash), a follow camera, and
Triggers for jumps, landings and footsteps. See the [README](README.md).
