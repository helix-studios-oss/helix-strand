# Strand Dialogue

Conversations written as Strand Events, with choices and a dialogue box. An official [Strand](../../../README.md) module by Helix Studios.

## Install (Unity)

Strand 0.5.0-preview.1 or newer must be installed first. Then, in **Window > Package Manager > + > Install
package from git URL**:

```
https://github.com/helix-studios-oss/helix-strand.git?path=/modules/dialogue/unity
```

Or open **Tools > Strand > Modules**, tab **Registry**, and install it from there.

## What it adds

- **Say** and **Narrate** show lines; **Choice** with **Option** nodes inside lets the player answer.
  Conversations read top to bottom like any Event; If, variables and quest states pick what is said.
- **Strand Speaker** gives a character its name, color and portrait.
- **Strand Dialogue UI**: the box at the bottom of the screen, with typing, a continue input
  (Space, Enter, a click or the gamepad's south button) and options picked with a click, the arrows
  or the number keys. It appears by itself; add it to the scene to change it.
- Without a box (servers, tests, the MCP simulator), conversations play headless.

Every node has a page in the Strand Guide (**Tools > Strand > Guide**). Start with `dialogue.line.say@1`, `dialogue.choice.menu@1`, `dialogue.choice.option@1`.

## Spec

The rules every engine follows and the node list: [`spec/dialogue-v0.md`](../spec/dialogue-v0.md). The portable
C# logic is in [`core/`](../core/); `Runtime/Core` in this package is a copy made by
`tools/unity/sync-modules.py`.

## License

MIT or Apache-2.0, at your option.
