# Changelog

## [0.1.0-preview.1] - Unreleased

First version. Needs Strand 0.7 and Strand Stats 0.1.

- **Strand Dismember**, on a character with a humanoid model: **Limbs** (which come off, which are
  lethal), **Hits** (cut when wounded enough, only with the killing blow, or never; limb health,
  chance), **Pieces** (lifetime, mass, push, spin) and **Gore** (blood, drops, bleeding, caps, effect).
  The skinned mesh is split by its bone weights; cut limbs fly off with physics, with caps and blood.
- **Strand Destructible**, on an object with a mesh: **Health** (health, breaking impact speed,
  respawn), **Pieces** (count, broken prefab, inside material, mass, push, lifetime, dust) and
  **Explosion** (radius, damage, force, effect). The mesh is cut into closed pieces with inside faces.
- Strand Shooter bullets and blasts and Strand Melee strikes reach both by themselves. A blade takes off
  the limb it goes through (its path through the swing is followed) and cuts what it breaks in two.
- Cut limbs are jointed like a ragdoll: an arm bends at the elbow, a leg at the knee.
- **Crumble** (Health): standing things lose the pieces where they are hit, and pieces left hanging fall.
- Pieces are cut when the level starts and shared by objects of the same mesh: no stall when breaking.
- Nodes: Sever a limb, Mend limbs, Damage an object, Break an object, Rebuild an object; Limb is
  severed, Is broken; When a limb is severed, When it breaks.
