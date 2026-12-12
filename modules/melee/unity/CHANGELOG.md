# Changelog

## [0.2.0-preview.1] - Unreleased

Weapons and defense. Needs Strand 0.7, Stats 0.1 and Character 0.3.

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
  Parry, Block Hit, Draw and Sheathe, sets a Blocking bool, and cross-fades to an end state when a
  move ends. Weapons keep their size in the hand and in the holster, even on scaled bones.
- `MeleeService.Happened` tells engines about every block, parry, evaded hit and perfect dodge.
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
