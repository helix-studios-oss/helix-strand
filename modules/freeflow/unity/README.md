# Strand Freeflow

Freeflow combat for Strand Characters: strikes that glide to the enemy you point at, counters on warned
attacks, evades and vaults, perfect dodges with slow motion, stuns, takedowns, a combo meter and enemies
that take turns to attack. An official [Strand](../../../README.md) module by Helix Studios.

## Install (Unity)

Strand 0.8.0-preview.1, Strand Stats 0.1.0-preview.1 and Strand Character 0.3.0-preview.1 or newer must
be installed first. Then, in **Window > Package Manager > + > Install package from git URL**:

```
https://github.com/helix-studios-oss/helix-strand.git?path=/modules/freeflow/unity
```

Or open **Tools > Strand > Modules**, tab **Registry**, and install it from there.

## What it adds

- **Strand Freeflow Fighter**: add it to the player's Strand Character (or select the character and use
  **GameObject > Strand > Character > Add Freeflow Fighter**). Its sections:
  - **Reach & Glide**: how far a strike glides, where close blows end and far ones start, how long a
    glide takes and how long a press is kept while a blow plays.
  - **Combo**: the heavy finisher every few blows, the combo window, the combo that readies a takedown
    and the one where freeflow starts (faster blows).
  - **Counter & Stun**, **Evade** and **Perfect Dodge**: ranges, the vault over an enemy, the window of
    a perfect dodge, how much the enemies slow down and for how long.
  - **Damage**: the health a blow takes and the daze and force of each kind of blow.
  - **Moves**: each move is an Animator state with the start, impact and end seconds of its clip and
    the speed it plays at (fed to the **Speed Parameter** of the Animation section).
  - **Player**: the buttons. Leave them empty to use the Freeflow actions of a Character Action Set
    (Strike, Counter, Evade, Stun, Takedown) instead.
  - **Effects**: a prefab spawned where blows land and the camera's shake.
- **Strand Freeflow Enemy**: health and damage, movement (the ring it keeps around the fighter), its
  attacks, its daze meter, its Animator states and the warning shown over its head while its attack
  can be countered. Give it a Character Controller; with a Strand Stats its health attribute takes the
  damage.
- **Strand Freeflow Director**: holds a fight. Its enemies are its children (or a list); the fight
  starts when the fighter comes within the start radius; **Turns** sets how often enemies attack and
  how many at once; **Camera** names a Shot Camera shown during the fight.
- **GameObject > Strand > Freeflow > Fight** makes a Director with three enemies, **Enemy** one enemy.
- With the Strand Camera module: a **Fight** shot type (orbits the fighter and pulls back as the
  enemies spread out) and **GameObject > Strand > Freeflow > Fight Shot**, which gives it to the
  selected Director. Blows shake the camera.
- Instructions: Freeflow action, Enemy attacks, Begin fight, Slow enemies. Conditions and Signals:
  Fighter is, Takedown ready, Enemy is, Fight is, Combo, Best combo, Enemies left. Triggers: When its
  blow lands, When it is hit in a fight, When it counters, When it evades, When the combo grows, When
  it warns of an attack, When it is dazed, When it is knocked down, When the fight starts, When the
  fight ends.

No animations come with it: point **Moves** and the enemies' **Animation** at your own states.

The rules are in [`spec/freeflow-v0.md`](../spec/freeflow-v0.md). Every node has a page in the Strand
Guide (**Tools > Strand > Guide**).

## Demo

**Tools > Strand > Demos > Modules > Freeflow** (needs the Character module): four fighters who take turns to attack: strikes, counters, dodges, stuns
and takedowns.
