# Strand Destruction v0

The `destruction` module cuts limbs off characters and breaks objects into pieces. Engines cut the
models and throw the pieces; the rules below are the same on every engine. Node ids use the
`destruction.` prefix. It needs the Stats module (`stats-v0.md`): losing a lethal limb empties the
character's health.

## Limbs

`head`, `left-arm`, `left-forearm`, `right-arm`, `right-forearm`, `left-leg`, `left-shin`, `right-leg`,
`right-shin`. An arm takes its forearm along, and a leg its shin.

| Rule of a character | Default | Meaning |
|---|---|---|
| Allowed | every limb | The limbs that can come off. |
| Lethal | head, legs and shins | Losing one of these empties its health. |
| When | `Wounds` | `Wounds`: the damage a limb takes adds up, and at *Limb health* it comes off. `KillingBlow`: only the hit that kills it, or one on the dead body. `Never`: only Sever a limb. |
| Limb health | 40 | Damage a limb takes before it comes off (`Wounds`). |
| Chance | 1 | 0 to 1: how often a hit that could sever does. |

## Rules

1. **Hits.** A hit has a point, a direction, damage and a force. On a destructible object it takes
   health. On a character it wounds the limb at that point: none on the trunk, except for a blade or a
   blast, which take the nearest limb. Damage of 0 or less does nothing.
2. **Severing.** The limb and the ones below it that are still on come off as one piece, thrown along
   the direction (outward when there is none) with the force. A limb that is already off, or that the
   model cannot lose, does nothing. `destruction.event.on-sever@1` fires on the character's own Events
   before a lethal limb empties its health.
3. **Mending** puts every limb back and forgets every wound.
4. **Breaking.** An object with *Health* (30) breaks when it reaches 0, or at once with Break. A hit
   that does not break it can knock pieces off; when nothing of it stands any more, it counts as broken.
   `destruction.event.on-break@1` fires on the object's own Events. Damage to a broken object does nothing.
5. **Coming back.** *Respawn* seconds after breaking (0: never), or with Rebuild, the object is whole
   again where it started, with full health.
6. A blade that breaks an object can give the plane of its cut: the object falls in two along it.

## Nodes

| Id | Kind | Params |
|---|---|---|
| `destruction.limb.sever@1` | Instruction | `character`, `limb` (`random`: one still on), `force` (6), `from` (it flies away from this object) |
| `destruction.limb.mend@1` | Instruction | `character` |
| `destruction.limb.is-severed@1` | Condition | `character`, `limb` (`any`) |
| `destruction.object.damage@1` | Instruction | `object`, `amount` (10), `force` (4), `from` |
| `destruction.object.break@1` | Instruction | `object`, `force` (4), `from` |
| `destruction.object.rebuild@1` | Instruction | `object` |
| `destruction.object.is-broken@1` | Condition | `object` |
| `destruction.event.on-sever@1` | Trigger | `limb` (`any`); args `limb`, `lethal`; Other is who cut it |
| `destruction.event.on-break@1` | Trigger | Other is what broke it |

The Instructions finish with ok = false when they changed nothing.

## Unity

- **Strand Dismember** holds a character's rules and cuts its skinned mesh by bone weights; the limb is
  jointed like a ragdoll and both cuts get a cap.
- **Strand Destructible** holds an object's rules. Its mesh is cut into pieces once, when the level
  starts, and every object made of the same mesh shares them. It can also explode, which hurts and
  pushes what is near and breaks other destructibles.
- With the Shooter or the Melee module installed, their hits reach both components by themselves.
