# Changelog

## [0.1.0-preview.1] - 2026-12-30

First version. Needs Strand 0.8, Strand Stats 0.1 and Strand Character 0.3.

- A demo and its guided tour.
- Fixed: a blow starts where its **Start** says. Its clip skipped ahead when the blow had its own speed.
- **Strand Freeflow Fighter**, next to the player's Strand Character: **Reach & Glide**, **Combo**,
  **Counter & Stun**, **Evade**, **Perfect Dodge**, **Damage**, **Moves** (Animator states with the
  start, impact and end seconds of their clips), **Animation**, **Player** (buttons) and **Effects**.
- **Strand Freeflow Enemy**: **Health & Damage**, **Movement** (the ring it keeps around the fighter),
  **Attacks**, **Daze**, **Animation** and **Warning** (a marker over its head, blue when the fighter
  can counter).
- **Strand Freeflow Director**: **Fight** (fighter, enemies, start radius), **Turns** (delays, double
  attacks, most attackers at once) and **Camera** (a fight shot shown while the fight is on).
- Strikes glide to the enemy picked by the direction held and land on the impact frame; close and far
  blows, a heavy finisher every few blows and on the last enemy, blows on enemies lying down. Counters
  duck the attack and knock the enemy down; evades hop away or vault over an enemy; a perfect dodge
  slows the enemies and readies a dodge counter; stuns daze a group for a beatdown; a full combo
  readies a takedown, and a lying enemy can always be finished on the ground.
- Enemies circle, take turns to run in and attack, stagger by the force of each blow, fill a daze
  meter, get stunned and knocked down and get up again. Damage goes through Strand Stats (or the
  enemy's own Health).
- Character Action Set actions: Strike, Counter, Evade, Stun, Takedown.
- With the Strand Camera module: a **Fight** shot type that orbits the fighter and pulls back as the
  enemies spread out, shown by the Director while the fight is on; blows shake the camera.
- GameObject > Strand > Freeflow > Fight, Enemy, Fight Shot; GameObject > Strand > Character > Add
  Freeflow Fighter. The Inspectors have buttons to try each move while playing.
- Nodes: Freeflow action, Enemy attacks, Begin fight, Slow enemies; Fighter is, Takedown ready, Enemy
  is, Fight is; Combo, Best combo, Enemies left; When its blow lands, When it is hit in a fight, When it
  counters, When it evades, When the combo grows, When it warns of an attack, When it is dazed, When it
  is knocked down, When the fight starts, When the fight ends.
