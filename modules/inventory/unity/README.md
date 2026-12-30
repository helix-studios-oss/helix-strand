# Strand Inventory

Items, bags and an inventory window. An official [Strand](../../../README.md) module by Helix Studios.

## Install (Unity)

Strand 0.8.0-preview.1 or newer must be installed first. Then, in **Window > Package Manager > + > Install
package from git URL**:

```
https://github.com/helix-studios-oss/helix-strand.git?path=/modules/inventory/unity
```

Or open **Tools > Strand > Modules**, tab **Registry**, and install it from there.

## What it adds

- **Items** are assets (**Assets > Create > Strand > Item**): id, name, icon, description, stack size,
  consumed on use, and free properties (price, heal). Keep them in a `Resources` folder.
- **Bags** belong to objects. Add **Strand Inventory** to set a title, slots and starting items.
- **Kinds**: an item's *Parent* makes it a kind of another item (a sword is a Weapon). It inherits the parent's
  icon, color, price and properties, and triggers that name the parent fire for it too.
- **Grid bags**: tick *Grid* and items cover their Width × Height of cells (a sword 1 × 3, a shield 2 × 2).
  Bags can be sorted and expanded, and have a weight limit.
- **Values per copy**: one sword's durability, one wand's charges. Such a copy keeps its values when it moves
  or is saved.
- **Sockets**: items with sockets take gems; a gem's numbers add to the item's, its price too.
- **Cooldowns and a hotbar**: items wait between uses, alone or in groups. **Strand Hotbar** shows slots with
  keys; the player drags items onto it.
- **Money and shops**: **Strand Currency** assets (copper, silver, gold), money in every bag, and
  **Strand Shop** to buy and sell at a shop's rates.
- **Crafting**: **Strand Recipe** assets made at a station (anvil, alchemy); items with parts can be dismantled.
- **Equipment**: **Strand Equipment** shows worn items on the character's bones.
- **Strand Inventory UI**: one window for a bag (a list with tabs per kind, or a grid), two bags side by side, a
  shop or a crafting station. Click, drag, a right-click menu, tooltips, amounts, sorting. It appears by
  itself; add it to the scene to change its look or the Escape key.
- With a **Save State** on the object, its bag is saved and loaded with the game: items, where they sit, their
  own values, gems, money and the hotbar.

Every node has a page in the Strand Guide (**Tools > Strand > Guide**). Start with `inventory.item.add@1`,
`inventory.ui.toggle@1`, `inventory.ui.open-shop@1` and the topics *Kinds, grids and copies*, *Money and shops*
and *Crafting and equipment*. To see it all at work, open **Tools > Strand > Demos > Modules > Inventory**.

## Spec

The rules every engine follows and the node list: [`spec/inventory-v0.md`](../spec/inventory-v0.md). The portable
C# logic is in [`core/`](../core/); `Runtime/Core` in this package is a copy made by
`tools/unity/sync-modules.py`.

## License

MIT or Apache-2.0, at your option.
