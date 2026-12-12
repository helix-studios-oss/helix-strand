# Strand Freeflow v0

The `freeflow` module runs freeflow fights: a fighter (a Strand Character) against a group of enemies
that take turns to attack. Engines move bodies and play animations; the rules below are the same on
every engine. Node ids use the `freeflow.` prefix. It builds on the Character module
(`../../character/spec/character-v0.md`): every move takes control of the character (rule 13 there) and
gives it back when the fighter is free again, and its buttons can be Character actions of kind
`module` with handler `freeflow` (rule 15 there lets them start while a move holds the character).
Damage goes through the Stats module.

## Objects

| Object | What it is |
|---|---|
| Fighter | A character with freeflow settings (reach, combo, counter, evade, perfect dodge, damage, moves). |
| Enemy | A body with health, movement, attacks, a daze meter and its reaction states. |
| Fight | A fighter, its enemies, a start radius and the turn settings. |

A **move** is an Animator state plus its timing in seconds of the clip: *start*, *impact*, *end*, an
optional second *impact* and the *speed* it plays at. A blow lands when the clip reaches its impact.

## Phases

| Fighter | Enemy | Fight |
|---|---|---|
| `free`, `striking`, `countering`, `evading`, `stunning`, `takedown`, `hit`, `dead` | `circling`, `approach`, `attacking`, `hit`, `stunned`, `down`, `getting-up`, `dead` | `waiting`, `fighting`, `won`, `lost` |

## Rules

1. **Starting.** A fight waits until its fighter comes within *Start radius* (8 m; 0: at once) of a
   standing enemy, or Begin fight. Then it fires `freeflow.event.on-fight-start@1` on the fight's
   Events. It is won when every enemy is dead and lost when the fighter dies, firing
   `freeflow.event.on-fight-end@1` (`won`).
2. **Buttons and buffer.** A press (Strike, Counter, Evade, Stun, Takedown; pressed together, Takedown
   wins, then Counter, Evade, Stun and Strike) is done at once when the fighter may act, or kept *Buffer time*
   (0.35 s) and done as soon as it may. A free fighter may do anything; during a glide or a takedown
   nothing; Counter may cut into a strike or a stun; anything else waits for the move's end.
   Out of a fight only Strike and Evade work.
3. **Targets.** A strike picks the enemy in the held direction (the nearest one without a direction)
   within *Max strike range* (5.5 m), keeping the current target when it is still in front. An enemy
   lying down within *Ground range* (3.2 m) is a ground target. No target: the blow hits the air, which
   counts as a miss and breaks the combo.
4. **Strikes.** The fighter glides to *Stop distance* (1 m) from the target over *Min travel* to *Max
   travel* (0.13 to 0.25 s, by distance) while the move plays at least *Min lead* (0.1 s) before the
   impact; walls stop the glide. Targets within *Close range* (2.3 m) get the close blows in turn,
   farther ones a far blow. Every *Heavy every*-th blow (5), and a blow that will finish the last
   enemy, is a finisher (heavy). Strikes on a stunned enemy are a beatdown: close blows played
   *Beatdown speed* (×1.7) faster. A blow takes *Blow damage* (34) and dazes and pushes by its kind
   (rule 9). A glide cannot be hit.
5. **Combo.** Every landed blow adds 1. A miss, a hit taken or *Combo window* (1.6 s) without landing
   breaks it. At *Freeflow combo* (8) moves play *Freeflow boost* (×1.18) faster; at *Takedown combo*
   (6) a takedown is ready (spent by it); every 10 blows is a milestone. Each moment fires
   `freeflow.event.on-combo@1`.
6. **Turns and warnings.** Enemies circle between *Ring min* and *Ring max* (3.2 to 5.5 m), strafing
   and keeping apart. After *First delay* (1.2 s), and then every *Min delay* to *Max delay* (0.55 to
   1.45 s), the fight gives one circling enemy its turn (two together with chance *Double chance*, 0.4,
   when three or more stand; at most *Max attackers*, 2). It warns (`freeflow.event.on-telegraph@1`,
   the warning marker on), runs in at *Run speed* to *Attack reach* (1.6 m) and attacks; after
   *Approach timeout* (3 s) it gives up. No new turn starts while one is warning or during a takedown.
   An enemy blow that lands on the fighter does the enemy's *Damage* (10), plays the fighter's *Hit*
   state and pushes it back; a fighter in a glide, counter, evade or takedown cannot be hit.
7. **Counters.** Counter answers the nearest enemy whose warning is on within *Counter range* (3.2 m):
   the fighter ducks its blow (the *Duck* move), then counters it (*Counter* move): the enemy is
   knocked down and the fighter takes no damage. Another enemy's blow that comes during the counter
   (or a takedown) is held back up to *Hold while countered* (0.7 s) past its impact. With no warning in
   range Counter does nothing.
8. **Evades and perfect dodges.** Evade hops *Evade distance* (3.6 m) in *Evade duration* (0.34 s) in
   the held direction (back without one); toward an enemy in the way it vaults over it and lands
   *Vault landing* (1.5 m) behind it. An evade between *Perfect dodge before* (0.25 s) before an enemy
   blow lands and *after* (0.05 s) after, from an attacker within *Perfect dodge distance* (3.5 m), is
   perfect (at most once per *cooldown*, 0.6 s): the blow misses, the fight's enemies run at *Slow
   scale* (0.15) for *Slow seconds* (1.1 s of real time, easing back) and the next strike within
   *Dodge counter window* (1.1 s) is a dodge counter on the attacker (heavy, *Dodge counter blows*
   blows of damage). An evade may cut into a strike to be perfect. It fires `freeflow.event.on-evade@1`
   (`perfect`, `vault`).
9. **Daze and reactions.** Each kind of blow has a daze and a force (Strike 14/8, Heavy 30/26, Counter
   35/26, Stun 40/6, Takedown 0/40). Daze (less the enemy's *Resistance*) fills the meter, which drains
   at *Decay rate* after *Decay delay*; at *Daze threshold* (80) it breaks: the enemy is stunned for
   *Daze seconds* (4; repeat dazes last ×*Repeat factor*) and fires `freeflow.event.on-dazed@1`. An
   enemy that survives a blow flinches (strike), is beaten down (strike while stunned), is stunned
   (stun), or is knocked down (heavy, counter, takedown); one lying down takes ground hits. One that
   does not survive dies (strike) or flies back (the rest). Down, it lies *Down seconds* (2.3) and gets
   up in *Get up seconds* (1.1).
10. **Stuns.** Stun dazes the enemy in front within *Stun range* (3.5 m) and every enemy within *Stun
    radius* (2.6 m) of it, for *Stun seconds* (3).
11. **Takedowns.** With a takedown ready, Takedown finishes the enemy in front in one move. On an enemy
    lying down within *Ground range* it is a ground takedown, ready at any combo and not spending it.
    Takedowns cannot be interrupted.
12. **Slow motion.** Slow enemies (and a perfect dodge) runs the fight's enemies on their own clock:
    their animations, movement and timers, while the fighter keeps its pace. The slowest request wins.
13. **Damage.** Blows go through Stats `Damage` with *Kind* (`melee`) when the target has a health
    attribute; otherwise the enemy's own *Health* (100). Every landed blow fires
    `freeflow.event.on-hit@1` on the fighter and `freeflow.event.on-hurt@1` on who it lands on.

## Nodes

| Id | Kind | Params |
|---|---|---|
| `freeflow.fighter.press@1` | Instruction | `fighter`, `action` (`strike`, `counter`, `evade`, `stun`, `takedown`) |
| `freeflow.fighter.is@1` | Condition | `fighter`, `state` (a fighter phase) |
| `freeflow.fighter.takedown-ready@1` | Condition | `fighter` |
| `freeflow.fighter.combo@1` | Signal (number) | `fighter` |
| `freeflow.fighter.best-combo@1` | Signal (number) | `fighter` |
| `freeflow.enemy.attack@1` | Instruction | `enemy` (ok = false when it cannot attack now) |
| `freeflow.enemy.is@1` | Condition | `enemy`, `state` (an enemy phase, or `dazed`) |
| `freeflow.fight.begin@1` | Instruction | `fight` (ok = false when it already started or cannot) |
| `freeflow.fight.slow-enemies@1` | Instruction | `fight`, `scale` (0.2), `seconds` (1) |
| `freeflow.fight.is@1` | Condition | `fight`, `state` (a fight phase) |
| `freeflow.fight.enemies-left@1` | Signal (number) | `fight` |
| `freeflow.event.on-hit@1` | Trigger | `kind` (`any`); args `kind`, `combo`, `beatdown` |
| `freeflow.event.on-hurt@1` | Trigger | args `kind`, `damage` |
| `freeflow.event.on-counter@1` | Trigger | args `dodge` |
| `freeflow.event.on-evade@1` | Trigger | args `perfect`, `vault` |
| `freeflow.event.on-combo@1` | Trigger | `event` (`any`, `freeflow`, `takedown-ready`, `milestone`); args `event`, `combo` |
| `freeflow.event.on-telegraph@1` | Trigger | args `attack` |
| `freeflow.event.on-dazed@1` | Trigger | args `seconds` |
| `freeflow.event.on-knocked-down@1` | Trigger | (on the enemy) |
| `freeflow.event.on-fight-start@1` | Trigger | (on the fight) |
| `freeflow.event.on-fight-end@1` | Trigger | args `won` |

Object params default to Self. Triggers fire on the Events of the object named in their description
(the fighter, the enemy or the fight); Target is the other side.

## Unity

- **Strand Freeflow Fighter** (needs Strand Character), **Strand Freeflow Enemy** and **Strand
  Freeflow Director** carry the settings in Inspector sections. A Director's enemies are its children
  unless it lists them; its fighter is the player's unless it names one.
- Moves cross-fade to their state on the first Animator layer that has it, from the move's start
  second, and set the *Speed parameter* (`ActionSpeed`) to the move's speed; when the fighter is free
  again the layer goes back to its *End state* (`Empty`). Enemies feed their walk to `MoveX`/`MoveY`
  (1 = walk, 2.5 = run) and play their reaction states by name; missing states are skipped.
- Glides and evades are stopped by walls (a 0.25 m sphere cast at 0.9 m on *Glide blockers*);
  enemies, characters and moving bodies never stop them. The fighter passes through an enemy while it
  glides at it or the enemy lies down.
- Enemies walk with their Character Controller (with gravity). Their warning is an object of their own
  or a marker over the head, blue when the fighter is in counter range and orange when not.
- With the Strand Camera module: the **Fight** shot type orbits the fighter like Third Person, pulling
  back from *Base distance* (5.2 m) to *Max distance* (8.5 m) as the farthest enemy within *Group
  radius* (12 m) goes from 3 to 10 m away. The Director changes to its *Fight shot* when the fight
  starts and back *Linger* (2.5 s) after it ends; blows shake the camera (heavier blows more, and
  widen the view).
