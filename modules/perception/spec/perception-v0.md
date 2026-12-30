# Strand Perception v0

The `perception` module gives guards senses and an awareness of what they watch. Engines supply
positions, lights and walls; the rules below are the same on every engine. Node ids use the
`perception.` prefix. It builds on the Behavior module (`behavior-v0.md`).

## Awareness

A guard has an awareness of each target, from 0 to 1:

| Stage | From | Meaning |
|---|---|---|
| `none` | 0 | Nothing noticed. |
| `suspicious` | 0.2 | Something is off: look around. |
| `alert` | 0.6 | Something is there: go and check. |
| `aware` | 1 | It knows where the target is: chase it. |

It watches every object with a tag (`Player`) and keeps the last position where it sensed each one.

## Rules

1. **Sight.** Visibility is the product of: the view cone (1 inside the *Primary angle*, 70°; 0.35
   inside the *Peripheral angle*, 160°; 0 outside), the distance (1 near, 0.25 at the *Sight range*, 15 m,
   and 0 beyond), the light on the target over *Light needed* (0.4), how visible the target makes itself
   (crouching, standing still, camouflage) and what lets the view through (0 a wall, 1 nothing). Under
   0.12 the target is not seen. Otherwise awareness grows by *Sight speed* (1.5) × visibility² per second.
2. **Touch.** A target within *Feel radius* (1 m) raises awareness by 3 per second, seen or not.
3. **Hearing.** A noise has a position, a radius and a tag. A guard hears it within radius × *Hearing
   factor* × (1 − din), less through walls. It keeps where it heard it and fires
   `perception.sense.on-hear@1`. A noise made by a target it watches raises its awareness, up to 0.75:
   only sight and touch make a guard aware. The one who makes a noise does not hear it. The footsteps of
   targets are noises with the tag `footsteps`, every 0.45 s.
4. **Smell.** A target can leave a trail of points that fade. A guard that smells within *Smell range*
   (5 m) raises its awareness by 0.35 × strength per second, up to 0.75.
5. **Forgetting.** *Forget delay* (5 s) after it last sensed the target, awareness falls by *Forget
   speed* (0.12) per second. The last known position stays.
6. **Evidence.** An object that was tampered with is noticed once by each guard that sees it, whatever
   its tag, and again after each new tamper.
7. Each stage change fires `perception.awareness.on-change@1` on the guard's own Events; its `stage`
   parameter filters (`any` fires on every change). Triggers fire after all the senses ran.

## Nodes

| Id | Kind | Params |
|---|---|---|
| `perception.awareness.set@1` | Instruction | `agent`, `target`, `value` (1) |
| `perception.awareness.add@1` | Instruction | `agent`, `target`, `amount` (0.25) |
| `perception.awareness.forget@1` | Instruction | `agent`, `target` |
| `perception.awareness.share@1` | Instruction | `agent`, `radius` (15), `amount` (1): guards near it take that part of its awareness |
| `perception.awareness.is@1` | Condition | `agent`, `target`, `stage` (at least) |
| `perception.awareness.value@1` | Signal (number) | `agent`, `target` |
| `perception.awareness.stage@1` | Signal (string) | `agent`, `target` |
| `perception.awareness.last-known@1` | Signal (vector3) | `agent`, `target` |
| `perception.awareness.on-change@1` | Trigger | `stage` (`any`); args `stage`, `previous`, `awareness` |
| `perception.sense.sees@1` | Condition | `agent`, `target` |
| `perception.sense.set@1` | Instruction | `agent`, `sense` (`sight`, `hearing`, `smell`, `feel`), `on` |
| `perception.sense.last-heard@1` | Signal (vector3) | `agent` |
| `perception.sense.on-hear@1` | Trigger | `tag` (empty: any); args `tag`, `position`, `loudness`, `distance` |
| `perception.noise.make@1` | Instruction | `at`, `radius` (10), `tag` |
| `perception.scent.follow@1` | Signal (vector3) | `agent`, `target` |
| `perception.light.at@1` | Signal (number) | `object` |
| `perception.light.is-lit@1` | Condition | `object`, `light` (0.4) |
| `perception.light.set-ambient@1` | Instruction | `light` (0.25) |
| `perception.din.at@1` | Signal (number) | `object` |
| `perception.din.set-ambient@1` | Instruction | `din` (0) |
| `perception.evidence.tamper@1` | Instruction | `evidence` |
| `perception.evidence.restore@1` | Instruction | `evidence` |
| `perception.evidence.is-tampered@1` | Condition | `evidence` |
| `perception.evidence.on-notice@1` | Trigger | args `position`; Target is the object |

Position Signals give the guard's own position when there is nothing to point at. Alert others and Make
a noise finish with ok = false when nobody heard; the evidence Instructions, when nothing changed.

## Unity

- **Strand Perception** goes on a guard and **Strand Stealth** on a target. A target with a Strand
  Character is quieter and harder to see when it crouches.
- **Strand Luminance**, **Strand Din**, **Strand Camouflage** and **Strand Obstruction** describe the
  place: lights that count more or less, loud spots, bushes, and glass or hedges.
- **Strand Evidence** marks an object guards can notice, and saves it with a Save State.
- **Strand Awareness HUD** draws each guard's awareness and the light and noise of the player.
