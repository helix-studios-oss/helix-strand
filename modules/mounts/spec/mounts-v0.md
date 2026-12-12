# Strand Mounts v0

The `mounts` module lets characters ride mounts. Engines move bodies against their ground and walls,
place the rider on the seat and play animations; the rules below are the same on every engine. Node ids
use the `mounts.` prefix. It builds on the Character module (`../../character/spec/character-v0.md`):
a rider is a character, and getting on takes control of it (rule 13 there) until it is back on foot.

## Objects

| Object | What it is |
|---|---|
| Mount | A body with a profile (gaits, turning, jump, breath), boarding sides, a seat and call settings. |
| Rider | A character with rider settings: track scale, radius, whistle range, and the tracks of its clips. |
| Track | The path (points and yaws, relative to the seat) a get-on or get-off clip takes, with its length in seconds. |

## Gaits

1. A mount's speed eases toward its target speed by its acceleration (braking when slowing down). The
   gait is read from the speed: idle, walk, trot, canter, gallop. Moving up a gait needs the speed past
   that gait's threshold; moving down needs it under the threshold minus a margin (hysteresis), so the
   gait does not flicker at a border.
2. The stick sets a throttle (how far it is pushed) and a direction. With **Direction** control, the
   mount turns toward the direction of the stick relative to the camera; with **Reins** control, left
   and right turn it and up and down speed it up and slow it down.
3. Run asks for a gallop, Crouch toggles a calm walk. Galloping takes breath every second; once the
   breath is out the mount is **exhausted** and canters at most until it has recovered a share of it.
   Breath comes back after a short delay when not galloping.
4. From a stand the mount turns on the spot; moving, its turn rate goes from the slow rate at a walk to
   the fast rate at a gallop, and it leans into the turn.
5. Jumping needs the ground and the cooldown over. The jump speed is `sqrt(2 * gravity * height)`; in
   the air the mount keeps its speed and steers only by the air control.
6. A wall straight ahead stops the mount; a glancing wall slows it to a walk.

## Riding

7. A rider gets on when it is within reach of a mount that is free, on the ground and nearly still.
   The side is the nearest allowed side with room for the rider's body. With no side free the rider
   stays on foot and **When it cannot get off** fires on the rider.
8. Getting on takes the rider along the track of that side, scaled by the rider's track scale and
   ending on the seat, for the track's seconds. The track's first frames settle the rider onto its
   start so it does not jump.
9. While riding, the mount moves first each tick and then the rider is placed on the seat.
10. Asked to get off, the mount brakes to a stop first. The rider uses the side it got on from if it is
    clear, else another allowed side with room. Getting off takes the rider along that side's
    get-off track, then the character is given back on the ground and faces the way the mount faces.
11. **Throw off rider** ends the ride at once; the rider falls limp when it has a ragdoll.

## Called

12. A whistle (or **Call mount**) calls the given mount, or the nearest free callable mount within the
    rider's whistle range. It neighs, then comes: at a canter while far, slowing inside the slow
    radius, and stops inside the arrive radius. It gives up after its patience runs out or when it has
    been stuck for a while.

## Poses

13. The mount's pose is Move, Jump (or JumpSlow below a speed), Fall (airborne past a short delay or not
    from a jump), Land (after a landing, for its seconds), Neigh, Shake or Graze (free and idle for a
    while). The jump pose's time runs on the jump window read from the clip (take-off, landing, length),
    so the clip's feet leave and touch the ground with the body.

## Triggers

| Trigger | Fires on | Args |
|---|---|---|
| `mounts.event.on-mount@1` | mount and rider, each with the other as target | `side` |
| `mounts.event.on-dismount@1` | mount and rider | `side`, `how` (`got-off`, `thrown`) |
| `mounts.event.on-blocked@1` | rider, mount as target | |
| `mounts.event.on-call@1` (filter `state`) | mount and caller | `state` (`coming`, `arrived`, `gave-up`, `cancelled`) |
| `mounts.event.on-gait@1` (filter `gait`) | mount, rider as target | `gait`, `from` |
| `mounts.event.on-jump@1` | mount | |
| `mounts.event.on-land@1` | mount | `impact` (fall speed) |
| `mounts.event.on-breath@1` (filter `event`) | mount | `event` (`exhausted`, `recovered`) |

## Nodes

Instructions `mounts.rider.get-on@1` (mount empty: nearest), `mounts.rider.get-off@1`,
`mounts.rider.call@1`, `mounts.mount.jump@1`, `mounts.mount.gesture@1` (`neigh`, `shake`),
`mounts.mount.rest@1` (refills breath), `mounts.mount.throw-off@1` (`ragdoll`). Conditions
`mounts.rider.is@1` (`on-foot`, `getting-on`, `riding`, `getting-off`) and `mounts.mount.is@1` (`free`,
`ridden`, `called`, `airborne`, `galloping`, `exhausted`). Signals `mounts.mount.speed@1` (m/s),
`mounts.mount.gait@1` (text) and `mounts.mount.breath@1` (0 to 1).
