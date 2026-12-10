# Save & Load module

Save slots with global variables and the objects you mark with **Save State**. Node ids start with
`save.`.

## What gets saved

- **Global variables**, when *Save game* has *globals* on (default).
- Every object with a **Save State** component (Add Component > Strand > Save State), by its **id**:
  - **Local Variables**: the object's local variables.
  - **Transform**: position, rotation and scale.
  - **Active state**: whether the object is active (a picked-up key that was hidden).

Save files are JSON (`strand.save/0`) in `Application.persistentDataPath/Strand/Saves/slot-N.json`.

## Nodes

| Node | Kind | Use it for |
|---|---|---|
| **Save game** | Instruction | Checkpoints, a save key, saving on quit |
| **Load game** | Instruction | Continue, a load key. Finishes **not ok** when the slot is empty, so an **Else** right below handles "no save" |
| **Delete save** | Instruction | New game, a "delete" button |
| **Save exists** | Condition | Show or hide a "Continue" button |
| **On game loaded** | Trigger | Refresh what is shown after a load: HUD, music, messages |

## Tips

- Give every Save State a unique id. New components get one; **New id** fixes copies made with
  Duplicate.
- Hide objects that can come back instead of destroying them; destroyed objects cannot be restored.
- Events that react to variables with **On variable change** update on their own after a load,
  because loading changes the variables.
