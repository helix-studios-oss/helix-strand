# Strand Perception

Stealth senses for Strand Events: guards build up awareness of their targets and react to it.

## Install (Unity)

Strand 0.8.0-preview.1, Strand Behavior and Strand Character must be installed first. Then, in **Window > Package
Manager > + > Install package from git URL**:

```text
https://github.com/helix-studios-oss/helix-strand.git?path=/modules/perception/unity
```

## What it adds

- **Awareness**: each guard has an awareness of each target, from 0 to 1, in four stages: none, suspicious (0.2), alert (0.6) and aware (1). It fades a few seconds after the guard loses track.
- **Sight**: two view cones (a sharp middle and the corners of the eye), distance, the **light** on the target (every Light counts, through its range, cone and walls; Strand Luminance weighs one), and how visible the target makes itself: crouching, standing still, a Strand Stealth suit or a **Strand Camouflage** bush. **Strand Obstruction** lets part of the view through (glass, hedges).
- **Hearing**: Make a noise, and the footsteps of targets with a Strand Character (walk 4 m, run 8 m, sprint 12 m, crouch 1.5 m). Walls muffle noises, **Strand Din** places and the background din drown them. Noises make a guard alert at most: only sight and touch make it aware.
- **Smell**: targets with Strand Stealth can leave a fading scent trail; Scent to follow leads a guard along it.
- **Feel**: a target that comes very close is felt, even from behind or in the dark.
- **Evidence**: Tamper with evidence on a Strand Evidence object; guards that see it fire When it notices evidence. Saved with a Save State.
- **Alert others** shares a guard's awareness with the guards around it.
- **Strand Awareness HUD**: a ring and ?/! over each guard, edge arrows for guards off screen, and light and noise meters.

Components: Strand Perception (guards), Strand Stealth (targets), Strand Luminance, Strand Din, Strand Camouflage, Strand Obstruction, Strand Evidence, Strand Awareness HUD.

Works with Behavior (states, movement) and Character (crouch and footsteps). Shooter and Melee make noise through Events: On fire → Make a noise.

## Demo

**Tools > Strand > Demos > Modules > Perception** (needs the Character module): steal a gem past guards that see, hear and remember, at night.
