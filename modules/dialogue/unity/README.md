# Strand Dialogue

Conversations written as Strand Events, with choices and a dialogue box. An official [Strand](../../../README.md) module by Helix Studios.

## Install (Unity)

Strand 0.8.0-preview.1 or newer must be installed first. Then, in **Window > Package Manager > + > Install
package from git URL**:

```
https://github.com/helix-studios-oss/helix-strand.git?path=/modules/dialogue/unity
```

Or open **Tools > Strand > Modules**, tab **Registry**, and install it from there.

## What it adds

- **Say** and **Narrate** show lines; **Choice** with **Option** nodes inside lets the player answer.
  Conversations read top to bottom like any Event; If, variables and quest states pick what is said.
- Lines carry an *Expression* (a portrait of the actor), a *Gesture* (an Animator state), a *Camera*
  shot, a voice clip, a tag, and **bold**, *italic*, colors and {variables} in the text.
- Choices with a timer, options shown once, greyed out until earned or hidden after they were picked,
  shuffled answers; **Random line** for greetings and barks; **Bubble** for speech over a head.
- Tags (**Mark visited**, **Was visited**, **Forget visited**) remember what was said; they, the picked
  options and the box style are saved with the Save module.
- **Strand Dialogue Actor** (an asset) and **Strand Speaker** (a component) give a character its name,
  color, portraits per expression, babble voice, camera shot and gesture layer.
- **Strand Dialogue UI**: the box, in four styles (classic, chat, pixel, neon), with typing, the history
  of the conversation (H), a continue input (Space, Enter, a click or the gamepad's south button) and
  options picked with a click, the arrows or the number keys. It appears by itself; add it to the scene
  to change it.
- Without a box (servers, tests, the MCP simulator), conversations play headless.
- A demo: **Tools > Strand > Demos > Modules > Dialogue**.

Every node has a page in the Strand Guide (**Tools > Strand > Guide**). Start with `dialogue.line.say@1`, `dialogue.choice.menu@1`, `dialogue.choice.option@1` and the topic *Actors, menus, bubbles and styles*.

## Spec

The rules every engine follows and the node list: [`spec/dialogue-v0.md`](../spec/dialogue-v0.md). The portable
C# logic is in [`core/`](../core/); `Runtime/Core` in this package is a copy made by
`tools/unity/sync-modules.py`.

## License

MIT or Apache-2.0, at your option.
