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

A `<Gamepad>/…` binding reads every connected gamepad (Xbox, PlayStation, Switch Pro and others),
so a second pad works too. Gamepad buttons are named by position: `buttonSouth` is A on Xbox, Cross
on PlayStation and B on Switch.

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

## Button prompts

The module shows the right button for the device in use: Space on the keyboard, A on an Xbox pad,
Cross on a PlayStation pad, B on a Switch Pro Controller. It switches when the player presses a
button, pushes a stick or moves the mouse.

- **Strand > Input Prompt** (component): put it on a UI Image, pick the **Binding** (the same text as
  any binding field, such as `<Keyboard>/c|<Gamepad>/buttonEast`) and it shows the picture of the
  part the device uses. Without a picture (`wasd`) it writes the name in its **Label** (a Text).
- **Input Prompts** (asset, Create > Strand > Input Prompts): the pictures of one kind of device, a
  list of bindings and sprites. Strand loads every set in a `Resources` folder. It ships Keyboard &
  Mouse, Xbox (also used for other gamepads), PlayStation and Switch sets, made from Kenney's Input
  Prompts (CC0). Give your own set a higher **Priority** to replace them.
- Gamepad buttons are named by position, as in the Input System: `<Gamepad>/buttonSouth` is A on
  Xbox, Cross on PlayStation and B on Switch.
- Scripts: `InputDevices.Current` and `InputDevices.Changed` tell the device in use;
  `InputPrompts.Sprite(binding, kind)` and `InputPrompts.Label(binding, kind)` give the picture and
  the name ("A", "Cross", "Left Shift").

Joy-Cons: on a PC a Joy-Con is not a gamepad for the Input System. Through Steam Input or a
driver such as BetterJoy it reads as a gamepad (and shows those pictures); its own name picks the
Switch pictures.
