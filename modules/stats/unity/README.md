# Strand Stats

Health, stamina and other stats with modifiers, damage with defense, and timed effects, written as Strand Events. An official [Strand](../../../README.md) module by Helix Studios.

## Install (Unity)

Strand 0.6.0-preview.1 or newer must be installed first. Then, in **Window > Package Manager > + > Install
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
  attribute runs out (death), When an effect starts and ends.

Every node has a page in the Strand Guide (**Tools > Strand > Guide**). Start with the topic
*Health, damage and stats*.

## Spec

The rules every engine follows and the node list: [`spec/stats-v0.md`](../spec/stats-v0.md). The portable
C# logic is in [`core/`](../core/); `Runtime/Core` in this package is a copy made by
`tools/unity/sync-modules.py`.

## License

MIT or Apache-2.0, at your option.
