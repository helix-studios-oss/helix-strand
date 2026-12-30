# Strand Stats

Health, stamina and other stats with modifiers, damage with defense, and timed effects, written as Strand Events. An official [Strand](../../../README.md) module by Helix Studios.

## Install (Unity)

Strand 0.8.0-preview.1 or newer must be installed first. Then, in **Window > Package Manager > + > Install
package from git URL**:

```
https://github.com/helix-studios-oss/helix-strand.git?path=/modules/stats/unity
```

Or open **Tools > Strand > Modules**, tab **Registry**, and install it from there.

## What it adds

- **Strand Stats**: give a GameObject stats (max-health, attack, defense, speed…) and attributes
  that go between 0 and a stat (health, stamina, mana), with optional regeneration.
- **Strand Health Bar**: a bar above an object that shows how full an attribute is.
- Instructions: Damage, Change, Set and Fill attribute, Set stat, Add and Remove modifier, Add and
  Remove effect. Conditions and Signals: Is dead, Is attribute empty, Has effect, Stat, Attribute,
  Attribute maximum, Attribute percent.
- Triggers on the object's own Events: When it is damaged, When an attribute changes, When an
  attribute runs out (death), When an effect starts, ticks and ends, When it levels up.
- **Formulas**: a stat can be worked out from others (`base + strength * 5 + level * 10`), and the
  Formula and Formula check nodes work one out anywhere: numbers, `+ - * / % ^`, comparisons, dice
  (`2d6`), `self.` and `target.` names, and min, max, round, floor, ceil, abs, sqrt, clamp, random,
  roll and chance.
- **Progression Table** and **Class** assets: levels from experience (constant, linear, geometric or a
  list), and stats, attributes and a table shared by many characters; each can replace an entry (a trait).
- Effects with a kind (positive, negative, neutral), stacks, hidden ones, a tick every second, and
  Remove effects to clear a kind at once. Attributes can have a minimum. UI look per stat: name,
  short name, description, color and icon.
- Screen UI (uGUI): **Stat Text**, **Attribute Bar** (or experience), **Attribute Units** (hearts),
  **Effect List** and **Damage Numbers**.
- A demo scene: **Tools > Strand > Demos > Modules > Stats**.

Every node has a page in the Strand Guide (**Tools > Strand > Guide**). Start with the topics
*Health, damage and stats* and *Formulas, levels and classes*.

## Spec

The rules every engine follows and the node list: [`spec/stats-v0.md`](../spec/stats-v0.md). The portable
C# logic is in [`core/`](../core/); `Runtime/Core` in this package is a copy made by
`tools/unity/sync-modules.py`.

## License

MIT or Apache-2.0, at your option.
