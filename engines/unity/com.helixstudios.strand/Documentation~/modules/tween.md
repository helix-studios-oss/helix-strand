# Tween module

Animates a value over time with an easing curve: position, rotation, scale, color and opacity.
Node ids start with `tween.`.

## Instructions

| Node | Changes | Notes |
|---|---|---|
| **Move to** | Position, to an exact point | `space`: world or local |
| **Move by** | Position, by an offset from where it is | Good for doors, platforms, jumps |
| **Rotate to** | Rotation, to Euler angles | Takes the short way |
| **Rotate by** | Rotation, by Euler angles | Several full turns work (`(0, 720, 0)`) |
| **Scale to** | Local scale | `(0,0,0)` with *In Back* makes a nice "pop out" |
| **Color to** | Color of a Renderer, SpriteRenderer or UI Graphic | |
| **Fade** | Opacity of a CanvasGroup, UI Graphic, SpriteRenderer or Renderer color alpha | 0 = invisible, 1 = opaque |
| **Stop tweens** | Stops every tween of an object where it is | |

Every tween Instruction has:

| Param | Meaning |
|---|---|
| `target` | Self, Target or a scene object |
| `duration` | Seconds. 0 sets the value at once |
| `ease` | One of 25 curves (preview in the field). Default *Out Cubic* |
| `mode` | **and wait** (the next Instruction starts when it ends) or **without waiting** |
| `clock` | *game* follows `Time.timeScale`; *real* ignores it (pause menus) |

A new tween on the same object and property **replaces** the running one, so a "Move to" started
while another is moving takes over from the current position. If the run is canceled (Stop, the
Restart reentry, the object disabled), its *and wait* tween stops where it is.

## Condition

**Is tweening**: true while any tween animates the object.

## Choosing a curve

| Feel | Ease |
|---|---|
| Constant speed (spinning, conveyor) | Linear |
| Natural movement, stops softly | Out Cubic, Out Quad |
| Starts and stops softly (floating, patrols) | In Out Sine, In Out Cubic |
| Anticipation before leaving | In Back |
| Overshoots and settles (UI pop-ins) | Out Back |
| Falls and bounces | Out Bounce |
| Springy | Out Elastic |
