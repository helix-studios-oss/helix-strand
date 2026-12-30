# Changelog

## [0.1.0-preview.1] - 2026-12-30

First version. Needs Strand 0.8 and Strand Character 0.3.

- A demo and its guided tour.
- **Strand Mount**: **Gaits**, **Turning**, **Jump & Breath**, **Ground & Walls**, **Seat**, **Getting On
  & Off**, **Called**, **Animation** (`MT_` states, jump windows) and **Sounds**, with Play buttons for
  Neigh, Shake, Jump, Rest and Throw off.
- **Strand Rider**: **Getting On & Off** (Rider Tracks), **Player** (Mount and Whistle buttons),
  **Animation** (`RD_` states, stride phase lock) and **Hands & Feet** (stirrup, knee and rein IK), with
  Play buttons for Get on, Get off and Whistle.
- **Rider Tracks** asset, measured from the rider's get-on and get-off clips with one button.
- Gaits by speed with hysteresis, turning on the spot, leaning into turns, breath that runs out at a
  gallop and comes back, jumps on the arc of the clips, walls that stop or slow the mount.
- Getting on from the nearest free side along the clip's path; getting off waits for the mount to stop
  and uses the side it got on from, or another with room; a boxed-in mount refuses.
- Whistle: the nearest free mount in range neighs, comes and stops beside the rider, or gives up.
- 20 nodes: 7 instructions, 2 conditions, 3 signals and 8 triggers.
