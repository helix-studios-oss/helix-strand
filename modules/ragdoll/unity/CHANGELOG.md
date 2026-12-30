# Changelog

## [0.1.0-preview.1] - 2026-12-30

First version. Needs Strand 0.8 and Strand Character 0.3.

- Fixed: a character that already had a ragdoll (Unity's wizard, or the Character module's Build Ragdoll) with the
  Rigidbody of its trunk on the Spine hung in the air when it fell. That body is the chest now.
- A demo and its guided tour.
- **Strand Ragdoll**, next to a Strand Character with a humanoid model: **Body** (build at start or use
  the bones' Rigidbodies, mass, ground, follow the body), **Reactions** (swing and knock-down impulses,
  swing time and blend, landing speed), **On The Ground** (get up by itself, settle speed and times)
  and **Get Up** (states from the back and the belly, blend, hold). Its Inspector has buttons to try it
  while playing.
- A hit swings the limb nearest to it (an arm, or the head and arms) while the rest stays animated, or
  drops the whole body with the speed it had; the character follows the body and gets up where it
  lies, blending from the fallen pose.
- GameObject > Strand > Character > Add Ragdoll.
- Fixed: while the animation moved the body, its bones read far from where they are seen (a sword missed
  what it went through). They are smoothed between physics steps only while physics moves them.
- Nodes: Ragdoll hit, Fall limp, Get up, Go limp, Stop going limp; Ragdoll is, Is down, Ragdoll mode;
  When the ragdoll changes, When the body is hit, When it gets up.
