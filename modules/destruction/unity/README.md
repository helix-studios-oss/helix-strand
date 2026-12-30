# Strand Destruction

Dismemberment and destructible objects: limbs cut off by guns, blasts and melee weapons, objects that
shatter into pieces, explosive barrels and respawns. An official [Strand](../../../README.md) module by
Helix Studios.

## Install (Unity)

Strand 0.8.0-preview.1 and Strand Stats 0.1.0-preview.1 or newer must be installed first. Strand
Shooter and Strand Melee are optional: when they are installed, their hits reach dismembered characters
and destructible objects by themselves.

## What it adds

- **Strand Dismember**: add it to a character with a humanoid model. Its sections:
  - **Limbs**: which limbs can come off (head, arms, forearms, legs, shins) and which ones are lethal
    (losing them empties the character's health), and the Animator whose humanoid bones mark them.
  - **Hits**: when a hit cuts a limb off (once the limb has taken enough damage, only with the killing
    blow, or never), the damage a limb takes before it comes off and the chance it does.
  - **Pieces**: how long cut limbs stay, the body's mass they get a share of, and how hard they fly.
  - **Gore**: the colour of the blood, how many drops spray and how long the stumps bleed, the
    material of the caps on the cuts (empty: a darker blood colour) and an optional effect prefab.

  The skinned mesh is split by its bone weights: an arm takes its forearm, a leg its shin. The limb
  flies off with physics, jointed like a ragdoll (an arm bends at the elbow), and both cuts get a cap.
  A sword takes off the limb its blade goes through, and it flies along the swing. Its Inspector has
  buttons to cut and mend limbs while playing. Models need no Read/Write.
- **Strand Destructible**: add it to an object with a mesh. Its sections:
  - **Health**: how much damage breaks it, the impact speed that breaks it at once (0: none), the
    seconds it takes to come back (0: never), and **Crumble**: on things that stand still (walls,
    pillars), hits knock off the pieces where they land, as much of it as the health they take, and
    pieces left with nothing under them fall.
  - **Pieces**: how many pieces its own mesh is cut into (or a broken prefab instead), the material of
    the inside faces, their mass, push and lifetime, and the colour of the dust. An imported model is
    cut only with **Read/Write** on in its import settings (the Inspector offers to turn it on).
  - **Explosion**: when it breaks it blows up, hurting (Strand Stats) and pushing everything in its
    radius, and breaking other destructibles (a chain of barrels).

  A sword that breaks it cuts it in two along the swing. The pieces of each mesh are cut once, when
  the level starts, and shared by every object made of it, so breaking doesn't stall the game.
- Instructions: Sever a limb, Mend limbs, Damage an object, Break an object, Rebuild an object.
  Conditions: Limb is severed, Is broken. Triggers on the object's own Events: When a limb is severed,
  When it breaks.

No sounds come with it: play your own from When a limb is severed and When it breaks.

## Demo

**Tools > Strand > Demos > Modules > Destruction** (needs the Character module): a sword and three guns against dummies that lose their limbs, and
crates, barrels, pillars and a wall that break.
