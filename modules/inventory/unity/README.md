# Strand Inventory

Items, bags and an inventory window. An official [Strand](../../../README.md) module by Helix Studios.

## Install (Unity)

Strand 0.5.0-preview.1 or newer must be installed first. Then, in **Window > Package Manager > + > Install
package from git URL**:

```
https://github.com/helix-studios-oss/helix-strand.git?path=/modules/inventory/unity
```

Or open **Tools > Strand > Modules**, tab **Registry**, and install it from there.

## What it adds

- **Items** are assets (**Assets > Create > Strand > Item**): id, name, icon, description, stack size,
  consumed on use, and free properties (price, heal). Keep them in a `Resources` folder.
- **Bags** belong to objects. Add **Strand Inventory** to set a title, slots and starting items.
- **Strand Inventory UI**: a window with the bag's items; clicking one uses it. It appears by itself;
  add it to the scene to change columns, slot size or the Escape key.
- With a **Save State** on the object, its bag is saved and loaded with the game.

Every node has a page in the Strand Guide (**Tools > Strand > Guide**). Start with `inventory.item.add@1`, `inventory.ui.toggle@1`, `inventory.item.on-used@1`.

## Spec

The rules every engine follows and the node list: [`spec/inventory-v0.md`](../spec/inventory-v0.md). The portable
C# logic is in [`core/`](../core/); `Runtime/Core` in this package is a copy made by
`tools/unity/sync-modules.py`.

## License

MIT or Apache-2.0, at your option.
