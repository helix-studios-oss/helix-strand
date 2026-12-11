# Strand Quests

Quests with tasks, an on-screen tracker and a journal. An official [Strand](../../../README.md) module by Helix Studios.

## Install (Unity)

Strand 0.5.0-preview.1 or newer must be installed first. Then, in **Window > Package Manager > + > Install
package from git URL**:

```
https://github.com/helix-studios-oss/helix-strand.git?path=/modules/quest/unity
```

Or open **Tools > Strand > Modules**, tab **Registry**, and install it from there.

## What it adds

- **Quests** are assets (**Assets > Create > Strand > Quest**): id, title, description, tasks (each
  with a required amount and optional flag), task order and whether it completes by itself. Keep
  them in a `Resources` folder.
- **Strand Quest Tracker** shows tracked quests in a corner, with a banner when one starts,
  completes or fails. **Strand Quest Journal** lists every started quest. Both appear by themselves.
- Quest progress is saved with the game by the Save module.
- The modules demo **The Mushroom Gate** (Tools > Strand > Demos) lives here; it needs the
  Inventory and Dialogue modules too.

Every node has a page in the Strand Guide (**Tools > Strand > Guide**). Start with `quest.quest.start@1`, `quest.task.add-progress@1`, `quest.quest.on-change@1`.

## Spec

The rules every engine follows and the node list: [`spec/quest-v0.md`](../spec/quest-v0.md). The portable
C# logic is in [`core/`](../core/); `Runtime/Core` in this package is a copy made by
`tools/unity/sync-modules.py`.

## License

MIT or Apache-2.0, at your option.
