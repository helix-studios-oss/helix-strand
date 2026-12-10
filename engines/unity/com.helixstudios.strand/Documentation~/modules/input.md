# Input module

One **binding** field for keyboard, mouse, gamepad or Input Actions, on both the Input System and
the legacy Input Manager. Node ids start with `input.`.

## Bindings

| Write | Means |
|---|---|
| `<Keyboard>/space`, `<Keyboard>/k`, `<Keyboard>/leftShift`, `<Keyboard>/f5` | A key |
| `<Mouse>/leftButton`, `<Mouse>/rightButton` | A mouse button |
| `<Gamepad>/buttonSouth`, `<Gamepad>/start`, `<Gamepad>/rightTrigger` | A gamepad button |
| `action:Player/Jump` | An Input Action from the project-wide actions (Input System 1.8 or newer) |
| `wasd`, `arrows`, `<Gamepad>/leftStick`, `action:Player/Move` | A direction (for the **Direction** Signal) |

The field has a menu with common choices and shows them in plain words in the card ("Space",
"Left Shift").

## Nodes

| Node | Kind | Use it for |
|---|---|---|
| **On press** | Trigger | Actions on a key or button: jump, interact, pause, shoot |
| **On release** | Trigger | Charged actions (release to throw), stop running |
| **Is held** | Condition | Continuous actions inside loops: run while Shift is held, aim |
| **Direction** | Signal (vector2) | Movement from WASD, arrows, a stick or a Vector2 action |
| **Pointer position** | Signal (vector2) | Mouse or touch position in screen pixels |

Prefer **On press** to polling **Is held** in **On tick**: the Trigger only runs when something
happens. The 0.1 nodes *On key down* and *Is key held* still work but are deprecated.
