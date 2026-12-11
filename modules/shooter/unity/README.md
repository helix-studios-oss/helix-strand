# Strand Shooter

Guns with ammo, reloading, spread, hitscan and flying bullets, written as Strand Events. An official [Strand](../../../README.md) module by Helix Studios.

## Install (Unity)

Strand 0.6.0-preview.1 and Strand Stats 0.1.0-preview.1 or newer must be installed first. Then, in
**Window > Package Manager > + > Install package from git URL**:

```
https://github.com/helix-studios-oss/helix-strand.git?path=/modules/shooter/unity
```

Or open **Tools > Strand > Modules**, tab **Registry**, and install it from there (it adds Stats too).

## What it adds

- **Strand Gun**: put it on a weapon. The player fires with the left mouse button or the right
  trigger and reloads with R; it aims where the camera looks, at the mouse cursor or with the
  muzzle. Damage, fire rate, automatic fire, magazines and spare ammo, reload time, spread and
  pellets (shotguns), range, flying bullets with gravity and blasts.
- Instructions: Fire (bursts too), Reload, Add ammo, Set ammo, Aim at, Set gun damage. Conditions and
  Signals: Is reloading, Has ammo, Ammo, Spare ammo.
- Triggers on the gun's own Events: When it fires, When a shot hits, When it reloads, When it is
  empty.
- Bullets hurt through **Strand Stats** (kind `bullet`), so health, defense and When it is damaged
  work the same for guns and melee.

Every node has a page in the Strand Guide (**Tools > Strand > Guide**). Start with the topic
*Guns and shooting*.

## Spec

The rules every engine follows and the node list: [`spec/shooter-v0.md`](../spec/shooter-v0.md). The portable
C# logic is in [`core/`](../core/); `Runtime/Core` in this package is a copy made by
`tools/unity/sync-modules.py`.

## License

MIT or Apache-2.0, at your option.
