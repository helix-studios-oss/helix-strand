# Strand Ragdoll v0

The `ragdoll` module decides when a Strand Character's body swings a limb, falls limp and gets up.
Engines run the bones; the rules below are the same on every engine. Node ids use the `ragdoll.`
prefix. It builds on the Character module (`character-v0.md`): going limp and standing up are
Character's Start ragdoll and Recover from ragdoll.

## Modes

A character with a ragdoll is in one mode:

| Mode | Meaning |
|---|---|
| `off` | The animation has the whole body. |
| `partial` | One part (left arm, right arm, both arms, or the head and arms) swings with physics; the rest is animated. |
| `full` | The whole body lies limp. The character is held by Character's ragdoll controller. |
| `recovering` | Back to the animation: the fallen pose (or the swinging limb) blends out. |

## Rules

1. **Hits.** A hit has an impulse (kg·m/s). Below *Partial impulse* (default 40) nothing happens.
   From it, the part nearest to the hit swings for *Partial seconds* (0.55) and then blends back over
   *Partial recover seconds* (0.3). From *Full impulse* (260) the whole body falls and the impulse
   pushes it. A hit while the body is down, or getting up, does nothing. Every hit fires
   `ragdoll.event.on-hit@1`, even one that did nothing.
2. **Held characters.** While another module controls the character (a ladder, a ledge, a parkour
   move), a hit can only swing a limb, and Fall limp fails.
3. **Falls.** Fall limp drops the body whatever the force; with *Stay down* it never gets up by itself.
   A landing at least *Landing speed* m/s fast (0: off) also drops it.
4. **Getting up.** The fallen body counts as still while its speed is under *Settle speed* (0.35 m/s).
   With *Auto get up* on, it gets up once it has been still *Settle seconds* (0.9) and down at least
   *Min fall seconds* (1.2), or after *Max fall seconds* (5) whatever its speed. Getting up stands the
   character where the body lies, from its back (face up) or its belly, fires
   `ragdoll.event.on-get-up@1` (`faceUp`), blends over *Recover seconds* (0.6) and holds the character
   still for *Get up seconds* (1.6). Get up (the Instruction) does it at once, even with Stay down.
5. **Limp parts.** Go limp leaves a part to physics until Stop going limp; a light hit does not start
   another swing meanwhile. It fails while the body is down or getting up. A knock-down ends it.
6. **Character's own nodes.** Start ragdoll (Character) puts the ragdoll in `full` with Stay down;
   Recover from ragdoll starts `recovering`.
7. Each mode change fires `ragdoll.event.on-change@1` on the character's own Events with `mode` and
   `previous`; its `mode` parameter filters (`any` fires on every change).

## Nodes

| Id | Kind | Params |
|---|---|---|
| `ragdoll.action.hit@1` | Instruction | `character`, `force` (120), `from` (object: pushes away from it; empty: backwards) |
| `ragdoll.action.fall@1` | Instruction | `character`, `force` (0), `from`, `stayDown` (false) |
| `ragdoll.action.get-up@1` | Instruction | `character`, `wait` (true: until the hold ends) |
| `ragdoll.action.limp@1` | Instruction | `character`, `part` (`left-arm`, `right-arm`, `both-arms`, `upper-body`) |
| `ragdoll.action.unlimp@1` | Instruction | `character` |
| `ragdoll.state.mode-is@1` | Condition | `character`, `mode` |
| `ragdoll.state.is-down@1` | Condition | `character` (full, or still held by the get-up) |
| `ragdoll.state.mode@1` | Signal (string) | `character` |
| `ragdoll.event.on-change@1` | Trigger | `mode` (`any`); args `mode`, `previous` |
| `ragdoll.event.on-hit@1` | Trigger | args `reaction` (`off`, `partial`, `full`), `force` |
| `ragdoll.event.on-get-up@1` | Trigger | args `faceUp` |

Hit and Fall limp finish with ok = false when they caused nothing; a hit's push is horizontal plus 0.2
up, scaled by `force`.

## Unity

- **Strand Ragdoll** (next to Strand Character) implements Character's `IStrandRagdollBody`, so it
  runs Start ragdoll and Recover instead of the Character's Ragdoll section. It builds 11 bodies on a
  humanoid (hips, chest, head, upper and lower arms and legs) with capsules and CharacterJoints, or
  uses the Rigidbodies already on those bones.
- A swinging part has its colliders off and hangs from the animated body by its joints; before each
  physics step it goes back to where physics left it, after the animation only its rotation is kept.
- Going limp keeps each piece's animated speed (0.6) mixed with the character's (0.4). With *Follow
  body* the model (the Animator's object, a child of the character) is let go of the character and the
  character follows the bodies' centre; standing up puts it back.
- Face up when the chest's front points up. Standing up faces away from the head when face up, towards
  it when face down, plays the *From back* or *From belly* Animator state and blends every bone from
  the fallen pose.
