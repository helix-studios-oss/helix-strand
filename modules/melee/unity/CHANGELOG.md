# Changelog

## [0.2.0-preview.1] - Unreleased

Combos, charges, shields, lock-on and executions.

- Removed: the Arena Trial game. The module demo stays.
- **Combo trees**: an attack names the attack it comes *After* ("" starts a combo, * follows any) and
  the *Input* it takes (heavy: the second button, E), so slash, slash, heavy can branch to another
  finisher. A *Condition* (a Stats formula such as stamina >= 25) has to hold. An *Input Buffer*
  drops presses that come too early in an attack.
- **Charged attacks**: an attack with a *Charge* starts when its button is held that long; a tap does
  the plain attack. **Melee Skill** assets (Create > Strand > Melee > Skill) hold one attack to add to
  weapons or fighters.
- **Feel**: *Cancel* windows (which parts a block or a dodge can cut), *Lunge* toward the target (or *Root Motion*: the attack's animation moves the fighter),
  *Hit Pause* (both freeze for a moment on a hit; on by default, 0.06 s), *Sweep* (the blade itself is
  checked frame by frame), side and heavy hit reactions, a weapon trail, and swing, hit, block and
  parry sounds and effects (new Feedback section).
- **Shields, guard and poise**: shields with block arc, reduction, parry window, push and cooldown;
  blocked hits wear the guard down until it breaks (a stagger and no blocking for the cooldown); hits
  wear poise down, so a fighter with poise shrugs off light hits until it breaks.
- **Lock-on**: Target and Next Target buttons (Tab, Q) and the Select target node; attacks face the
  target (*Face Target*, on by default) and lunge at it; a marker can float over it.
- **Executions and grabs**: the Execute node takes hold of an open foe (staggered, or anything with
  stats that is not a fighter), plays the Execute and Executed states, lands the blow and can throw
  it. An attack's recovery gives way to it.
- New nodes: Charged attack, Select target, Execute; Is charging, Charge, Has target, Is its target,
  Poise, Guard, Is open; When its attack ends, When it starts charging, When it is hit, When its poise
  breaks, When its guard breaks, When its target changes, When it executes.
- Demo: **Tools > Strand > Demos > Modules > Melee** (needs Character and Camera): a shield knight to
  break, an armored brute with poise, dummies, a charged skill and a lock-on camera.

## [0.2.0-preview.1] - Unreleased

Weapons and defense. Needs Strand 0.8, Stats 0.1 and Character 0.3.

- **Weapons** section on Strand Melee: weapons with their own combo, draw and put-away times and the
  moments the weapon moves between holster and hand. An attack takes a put-away weapon out first;
  it goes back after a while without fighting (longer with an enemy near). The player draws with X
  and switches with Q. With a holster and a hand bone the model moves there by itself, and the hand
  reaches for the holster with IK.
- **Defense**: a parry press (a short window, then an opening if nothing came), perfect dodges (a
  Character dodge just before a hit makes it miss and slows the attacker), counters (after a parry or
  a perfect dodge: double damage, through any guard, a longer stagger) and unblockable attacks.
- **Slow motion** per fighter: the Slow Instruction and perfect dodges slow one fighter and its
  Character and Animator, not the whole game.
- **Action Sets**: the action types Block (held), Parry, Counter, Attack, Draw Weapon, Put Away and
  Switch Weapon go in a Character Action Set, so a set Defense or Weapon can be shared between
  characters.
- **Animation** section: plays the Animator states named after the attacks, Counter, Hit React,
  Draw and Sheathe, sets a Blocking bool, and cross-fades to an end state when a move ends.
- The Inspector is laid out in sections (Attacks, Defense, Weapons, Player, Hits, Animation, Simple
  Visuals) with buttons to try the moves in Play mode, and a component icon.
- New nodes: Parry, Draw weapon, Put weapon away, Switch weapon, Slow fighter; Is weapon out, Can
  counter; Weapon; When it draws, puts away, switches weapons, evades, dodges perfectly, counters.
  Parameters naming a weapon offer a menu of the fighter's weapons.

### Fixed
- The editor assembly did not reference Stats, so the Melee inspector failed to compile (CS0234)
  and Unity kept the previous scripts.
- Arena Trial: a wave ends when every enemy of it is down. An enemy killed early (the gate is open
  during wave 1) left the second wave waiting forever.

## [0.1.0-preview.1] - 2026-12-11

First preview. Attacks with wind-up, strike and recovery, combos, blocks and parries, staggers that
interrupt attacks, reach and angle checks, player buttons, and a weapon and shield that move without
animations. The combat demo Arena Trial (with Character, Shooter and Behavior). See the
[README](README.md).
