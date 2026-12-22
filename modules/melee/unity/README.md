# Strand Melee

Close combat with combos, blocks, parries and staggers, written as Strand Events. An official [Strand](../../../README.md) module by Helix Studios.

## Install (Unity)

Strand 0.7.0-preview.1, Strand Stats 0.1.0-preview.1 and Strand Character 0.3.0-preview.1 or newer
must be installed first. Then, in
**Window > Package Manager > + > Install package from git URL**:

```
https://github.com/helix-studios-oss/helix-strand.git?path=/modules/melee/unity
```

Or open **Tools > Strand > Modules**, tab **Registry**, and install it from there (it adds Stats and Character too).

## What it adds

- **Strand Melee**: put it on a fighter. The player attacks with the left mouse button and blocks
  with the right one. Each attack has a wind-up, a strike and a recovery, damage, reach and an
  angle; the default is a three-hit combo. A raised guard stops most of the damage from the front,
  and raising it just in time parries. Without animations, give it a weapon pivot and a shield and
  they move by themselves.
- **Weapons**: each with its own combo, draw and put-away times, a holster and a hand. Attacking
  draws a put-away weapon; it goes back after a while without fighting. X draws, Q switches.
- **Defense**: a parry press with a short window, perfect dodges (a Character dodge just before a hit
  makes it miss and slows the attacker), counters that go through any guard, unblockable attacks.
- **Action Sets**: Block, Parry, Counter, Attack, Draw Weapon, Put Away and Switch Weapon are
  Character action types, so a Defense or Weapon set can be shared between characters.
- **Animation**: Animator states named after the attacks, Counter, Hit React, Draw and Sheathe, and a
  Blocking bool.
- Instructions: Attack, Charged attack, Block, Stop blocking, Parry, Cancel attack, Stagger, Select
  target, Execute, Draw weapon, Put weapon away, Switch weapon, Slow fighter, Set melee power.
  Conditions and Signals: Is attacking, Is charging, Charge, Is blocking, Is staggered, Is weapon out,
  Can counter, In reach, Has target, Is its target, Is open, Poise, Guard, Combo step, Weapon.
- Triggers on the fighter's own Events: When it attacks, When it starts charging, When it strikes,
  When its attack hits, When its attack ends, When it is hit, When it blocks, When it parries, When
  it is staggered, When its poise breaks, When its guard breaks, When its target changes, When it
  executes, When it draws, puts away or switches weapons, When it evades, When it dodges perfectly,
  When it counters.
- **Combos and charges**: combo trees with a second (heavy) button, conditions on stats, an input
  buffer, charged attacks, and **Melee Skill** assets to share an attack.
- **Feel**: cancel windows, lunges, hit pause, swept blades, side and heavy hit reactions, a weapon
  trail, and sounds and effects for swings, hits, blocks and parries.
- **Shields, guard and poise**: blocks wear a guard down until it breaks; hits wear poise down until
  the fighter is staggered.
- **Lock-on and executions**: Tab locks on a foe (attacks face it and lunge at it), and F executes a
  staggered one.
- Hits hurt through **Strand Stats** (kind `melee`), so health, defense and When it is damaged work
  the same for guns and melee.

## Demo

**Tools > Strand > Demos > Combat: Arena Trial** builds a scene where two waves of enemies come
through an arena gate: goblins and a brute that chase and swing, and a crossbow tower. The player has
a sword and shield and a spark wand. It needs the Character, Shooter and Behavior modules too (the
menu appears once they are installed).

**Tools > Strand > Demos > Modules > Melee** is a smaller scene for this module alone (with Character
and Camera): break a shield knight's guard and an armored brute's poise, then execute them; combos,
a charged slash, a spin and a lock-on camera.

Every node has a page in the Strand Guide (**Tools > Strand > Guide**). Start with the topics
*Melee combat* and *Combos, charges, targets and executions*.

## Spec

The rules every engine follows and the node list: [`spec/melee-v0.md`](../spec/melee-v0.md). The portable
C# logic is in [`core/`](../core/); `Runtime/Core` in this package is a copy made by
`tools/unity/sync-modules.py`.

## License

MIT or Apache-2.0, at your option.
