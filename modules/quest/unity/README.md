# Strand Quests

Quests with tasks, an on-screen tracker and a journal. An official [Strand](../../../README.md) module by Helix Studios.

## Install (Unity)

Strand 0.5.0-preview.1 or newer must be installed first. Then, in **Window > Package Manager > + > Install
package from git URL**:

```
https://github.com/maxshdev/helix-strand.git?path=/modules/quest/unity
```

Or open **Tools > Strand > Modules**, tab **Registry**, and install it from there.

## What it adds

- **Quests** are assets (**Assets > Create > Strand > Quest**): id, title, description, tasks and
  how they open (together, in order, any one of them, or by hand), and whether the quest completes
  by itself. Keep them in a `Resources` folder.
- **Task trees**: a task can be a step of an earlier task, with its own order. A task can be
  optional, hidden until it is done, read its progress from a global number variable, and have a
  color and an icon. A quest can be hidden from every view.
- **Strand Quest Tracker** shows tracked quests in a corner, as a tree, with a banner when one
  starts, completes or fails. **Strand Quest Journal** has tabs (Active, Done, Failed, All), the task
  tree and buttons to track a quest or track only it. Both appear by themselves.
- **Points of interest**: a **Strand Quest Point** marks an object on the **compass**, the **screen
  markers** (with distance, waiting at the screen's edge when off screen) and the **minimap** while
  its quest or task is active. The three appear by themselves.
- Quest progress is saved with the game by the Save module.
- Demos (**Tools > Strand > Demos**): **Modules > Quests** (Character, Camera and Dialogue too: a
  task tree, an escort, hidden discoveries and a key-or-toll vault) and **The Mushroom Gate**
  (Inventory and Dialogue too).

Every node has a page in the Strand Guide (**Tools > Strand > Guide**). Start with `quest.quest.start@1`, `quest.task.add-progress@1`, `quest.quest.on-change@1` and the topic *Task trees, markers and the journal*.

## Spec

The rules every engine follows and the node list: [`spec/quest-v0.md`](../spec/quest-v0.md). The portable
C# logic is in [`core/`](../core/); `Runtime/Core` in this package is a copy made by
`tools/unity/sync-modules.py`.

## License

MIT or Apache-2.0, at your option.
