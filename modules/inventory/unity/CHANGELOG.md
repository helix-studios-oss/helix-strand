# Changelog

## [0.2.0-preview.1] - Unreleased

### Fixed

- The item a slot starts with stays on: it could be put away in the first frame.

### Added

- Kinds of items: an item's Parent; it inherits looks, price and properties, and item triggers fire for its kinds.
- Grid bags (items of several cells), sorting, expanding, weight checks (`inventory.bag.sort@1`,
  `inventory.bag.expand@1`, `inventory.bag.can-add@1`, `inventory.bag.weight@1`).
- Values per copy (`inventory.copy.set-value@1`, `inventory.copy.value@1`), kept on moves and in saves.
- Sockets: `inventory.socket.*` (attach, take out, can attach, two triggers).
- Cooldowns with groups (`inventory.cooldown.*`) and a hotbar (`inventory.hotbar.*`, **Strand Hotbar**).
- Money: **Strand Currency** assets with coins, money in every bag (`inventory.wealth.*`).
- Shops: **Strand Shop** with buy and sell rates (`inventory.shop.*`, `inventory.ui.open-shop@1`).
- Crafting and dismantling: **Strand Recipe** assets with stations (`inventory.craft.*`,
  `inventory.ui.open-crafting@1`).
- Equipment nodes: `inventory.equip.*` (put on, take off, is wearing, worn in slot, when equipment changes).
- `inventory.ui.open-transfer@1`: two bags side by side, with Take all.
- A new inventory window: list or grid, tabs per kind, drag and drop, a right-click menu, tooltips, amounts,
  sorting, prices and money, crafting, and dropping items into the world.
- The **Inventory** module demo (Tools > Strand > Demos > Modules > Inventory).

### Changed

- Saved bags now keep where items sit, their own values, gems, money and the hotbar. Older saves still load.
- Moving items keeps their own values and gems.

## [0.1.0-preview.1] - 2026-12-10

First preview. Items, bags and an inventory window. See the [README](README.md).
