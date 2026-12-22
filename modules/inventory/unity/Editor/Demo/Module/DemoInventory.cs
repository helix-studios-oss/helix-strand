#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Strand.Modules.Camera;
using Strand.Modules.Character;
using Strand.Modules.Character.Demo;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Strand.Modules.Inventory.Demo
{
    /// <summary>
    /// Inventory with Character and Camera on the studio platform: a grid backpack (I or Tab) with kinds of items,
    /// sizes, sockets, per-copy durability and a hotbar (1-5) with potion cooldowns. Mara's stall is a shop paid in
    /// gold, silver and copper; the old chest opens beside the backpack; the anvil and the alchemy table craft;
    /// a training dummy wears the worn sword down and the whetstone mends it. No sounds.
    /// Events: Editor/Demo/Data/inventory.json.
    /// </summary>
    [InitializeOnLoad]
    static class DemoInventory
    {
        const string Id = "inventory";
        const string Folder = DemoLayout.Root + "/Modules/Inventory";
        const string Scene = DemoLayout.Root + "/Modules/Inventory.unity";
        const string Data = "Packages/com.helixstudios.strand.inventory/Editor/Demo/Data/inventory.json";
        // The same bindings as the Events in Data/inventory.json.
        const string Talk = "<Keyboard>/e|<Gamepad>/buttonWest";
        const string Hit = "<Keyboard>/f|<Gamepad>/buttonNorth";
        const string Backpack = "<Keyboard>/i|<Keyboard>/tab";
        const float Radius = 18f;

        static readonly Color PlayerViolet = new Color(0.655f, 0.545f, 0.98f), Wood = new Color(0.52f, 0.36f, 0.22f), Stone = new Color(0.5f, 0.5f, 0.54f);

        static DemoInventory() => StrandDemos.Register(Info());

        [MenuItem("Tools/Strand/Demos/Modules/Inventory", false, 32)]
        static void Open() => StrandDemos.Open(StrandDemos.Find(Id) ?? Info());

        static StrandDemoInfo Info()
        {
            var info = new StrandDemoInfo
            {
                Id = Id,
                Level = "modules",
                Icon = "backpack",
                TitleEn = "Module: Inventory",
                TitleEs = "Módulo: Inventory",
                SummaryEn = "Inventory with Character and Camera: a grid backpack where items take their own shape, kinds of items, gems in sword sockets, durability on each copy and a hotbar with potion cooldowns. Mara's stall sells and buys for gold, silver and copper; the old chest opens beside your backpack; the anvil and the alchemy table craft, and anything with parts can be taken apart. No sounds.",
                SummaryEs = "Inventario con Character y Camera: una mochila en grilla donde cada objeto ocupa su forma, tipos de objetos, gemas en los engarces de la espada, durabilidad en cada copia y una barra rápida con espera entre pociones. El puesto de Mara compra y vende por oro, plata y cobre; el cofre viejo se abre al lado de la mochila; el yunque y la mesa de alquimia fabrican, y lo que tiene partes se puede desarmar. Sin sonido.",
                ControlsEn = "**WASD** moves | **I** or **Tab** backpack | **E** trades, opens and crafts | **1-5** hotbar | **F** hits the dummy | drag items, right-click for more",
                ControlsEs = "**WASD** mueve | **I** o **Tab** mochila | **E** comercia, abre y fabrica | **1-5** barra rápida | **F** golpea al muñeco | arrastrá objetos, clic derecho para más",
                ScenePath = Scene,
                Select = "Player",
                Build = Build,
            };
            info.Highlights.AddRange(new[]
            {
                InventoryIds.OpenShop, InventoryIds.OpenTransfer, InventoryIds.OpenCrafting, InventoryIds.SetValue, InventoryIds.CopyValue,
                InventoryIds.ChangeWealth, InventoryIds.WealthText, InventoryIds.Expand, InventoryIds.CanAdd, InventoryIds.OnAttach,
                InventoryIds.OnCraft, InventoryIds.OnBuy, EquipmentNodes.Worn, EquipmentNodes.OnChange,
            });
            foreach (var e in DemoData.LoadAt(Data)) info.Events.Add((e.Object, e.Document));
            return info;
        }

        sealed class Items
        {
            public StrandCurrency Gold = null!;
            public StrandItem Weapon = null!, Food = null!, Material = null!, Gem = null!;
            public StrandItem RustySword = null!, IronSword = null!, Shield = null!, Ruby = null!, Sapphire = null!;
            public StrandItem Potion = null!, Bread = null!, Apple = null!, Upgrade = null!;
            public StrandItem Ore = null!, Bar = null!, Leather = null!, Herb = null!;
        }

        static void Build()
        {
            var b = new DemoBuilder(Folder);
            var scene = DemoBuilder.NewScene();
            DemoCharacter.Studio(b, Folder, Radius);
            var world = new GameObject("Market").transform;
            var prefab = DemoCharacter.Prefab();
            var items = MakeItems(b);

            // ---- the player: a grid backpack, money, a hotbar and a sword at the hip
            var player = DemoCharacter.Character(b, "Player", new Vector3(0, 0, -8f), PlayerViolet, prefab);
            player.tag = "Player";
            var character = player.GetComponent<StrandCharacter>();
            character.Footsteps.enabled = false;
            DemoCharacter.Keep(character);
            if (!player.TryGetComponent<StrandInventory>(out var backpack)) backpack = player.AddComponent<StrandInventory>();
            backpack.Configure("Backpack", 0, (items.RustySword, 1), (items.Potion, 3), (items.Bread, 2), (items.Ore, 4), (items.Leather, 1), (items.Herb, 3));
            backpack.ConfigureGrid(8, 4);
            backpack.OpenInput = Backpack;
            backpack.MaxWeight = 40;
            backpack.StartingMoney = 150;
            backpack.Currency = items.Gold;
            EditorUtility.SetDirty(backpack);
            var hotbar = player.AddComponent<StrandHotbar>();
            hotbar.Configure(player, new[] { "<Keyboard>/1", "<Keyboard>/2", "<Keyboard>/3", "<Keyboard>/4", "<Keyboard>/5" }, items.Potion, items.Bread);
            Wear(player, items.RustySword);

            // ---- Mara's stall, north-west: a shop
            var stallAt = new Vector3(-7.5f, 0, 5f);
            Prop(b, world, "Stall Counter", stallAt + new Vector3(0, 0.5f, -0.8f), new Vector3(3.6f, 1f, 0.8f), Wood);
            Prop(b, world, "Stall Post L", stallAt + new Vector3(-1.7f, 1.4f, 0.6f), new Vector3(0.15f, 2.8f, 0.15f), Wood * 0.8f);
            Prop(b, world, "Stall Post R", stallAt + new Vector3(1.7f, 1.4f, 0.6f), new Vector3(0.15f, 2.8f, 0.15f), Wood * 0.8f);
            var awning = Prop(b, world, "Stall Awning", stallAt + new Vector3(0, 2.85f, -0.1f), new Vector3(3.9f, 0.12f, 2f), new Color(0.86f, 0.33f, 0.36f), keepCollider: false);
            awning.transform.rotation = Quaternion.Euler(-12, 0, 0);
            Prop(b, world, "Stall Apples", stallAt + new Vector3(-0.9f, 1.1f, -0.8f), new Vector3(0.5f, 0.2f, 0.4f), new Color(0.45f, 0.75f, 0.3f), keepCollider: false);
            Prop(b, world, "Stall Potions", stallAt + new Vector3(0.9f, 1.15f, -0.8f), new Vector3(0.4f, 0.3f, 0.3f), new Color(0.9f, 0.3f, 0.5f), keepCollider: false);
            var mara = Npc(b, prefab, "Mara", stallAt + new Vector3(0, 0, 0.3f), new Color(0.95f, 0.6f, 0.35f));
            mara.transform.rotation = Quaternion.LookRotation(Vector3.back);
            var stock = mara.AddComponent<StrandInventory>();
            stock.Configure("Mara's Stall", 0,
                (items.Potion, 6), (items.Bread, 10), (items.Apple, 10), (items.Ore, 12), (items.Leather, 6), (items.Herb, 10),
                (items.Ruby, 1), (items.Sapphire, 2), (items.IronSword, 1), (items.Shield, 1), (items.Upgrade, 1));
            stock.ConfigureGrid(8, 5);
            EditorUtility.SetDirty(stock);
            mara.AddComponent<StrandShop>().Configure(1f, 0.5f, false, true);
            Label(world, "Stall Label", stallAt + new Vector3(0, 4.1f, -0.3f), "MARA'S STALL", new Color(0.86f, 0.33f, 0.36f));

            // ---- the old chest, north-east: a bag beside yours
            var chest = Station(world, "Old Chest", new Vector3(7.5f, 0, 5.5f), 2.2f);
            Prop(b, chest, "Chest Box", new Vector3(0, 0.35f, 0), new Vector3(1.4f, 0.7f, 0.9f), Wood * 0.9f);
            Prop(b, chest, "Chest Lid", new Vector3(0, 0.78f, 0), new Vector3(1.45f, 0.16f, 0.95f), Wood * 0.7f);
            Prop(b, chest, "Chest Lock", new Vector3(0, 0.62f, -0.47f), new Vector3(0.18f, 0.22f, 0.05f), new Color(0.95f, 0.78f, 0.3f), keepCollider: false);
            var chestBag = chest.gameObject.AddComponent<StrandInventory>();
            chestBag.Configure("Old Chest", 0, (items.Bar, 2), (items.Sapphire, 1), (items.Apple, 4), (items.Shield, 1));
            chestBag.ConfigureGrid(6, 4);
            chestBag.StartingMoney = 40;
            chestBag.Currency = items.Gold;
            EditorUtility.SetDirty(chestBag);
            Label(world, "Chest Label", new Vector3(7.5f, 1.6f, 5.5f), "CHEST", Wood);

            // ---- crafting: the anvil (west) and the alchemy table (east)
            var anvil = Station(world, "Anvil", new Vector3(-8f, 0, -3.5f), 2.2f);
            Prop(b, anvil, "Anvil Stump", new Vector3(0, 0.3f, 0), new Vector3(0.7f, 0.6f, 0.7f), Wood * 0.8f, PrimitiveType.Cylinder);
            Prop(b, anvil, "Anvil Body", new Vector3(0, 0.75f, 0), new Vector3(0.45f, 0.3f, 0.35f), new Color(0.3f, 0.31f, 0.35f));
            Prop(b, anvil, "Anvil Top", new Vector3(0, 0.95f, 0), new Vector3(1f, 0.14f, 0.4f), new Color(0.36f, 0.37f, 0.42f));
            Label(world, "Anvil Label", new Vector3(-8f, 1.7f, -3.5f), "ANVIL", new Color(0.45f, 0.47f, 0.55f));
            var table = Station(world, "Alchemy Table", new Vector3(8f, 0, -3.5f), 2.3f);
            Prop(b, table, "Table Top", new Vector3(0, 0.8f, 0), new Vector3(1.8f, 0.1f, 0.9f), Wood);
            for (int i = 0; i < 4; i++)
                Prop(b, table, "Table Leg " + (i + 1), new Vector3(i % 2 == 0 ? -0.8f : 0.8f, 0.38f, i < 2 ? -0.35f : 0.35f), new Vector3(0.1f, 0.76f, 0.1f), Wood * 0.8f);
            Prop(b, table, "Flask Red", new Vector3(-0.45f, 1.0f, 0), new Vector3(0.22f, 0.3f, 0.22f), new Color(0.9f, 0.3f, 0.5f), PrimitiveType.Sphere, keepCollider: false);
            Prop(b, table, "Flask Blue", new Vector3(0.1f, 1.0f, 0.1f), new Vector3(0.2f, 0.28f, 0.2f), new Color(0.35f, 0.55f, 0.95f), PrimitiveType.Sphere, keepCollider: false);
            Prop(b, table, "Herb Bowl", new Vector3(0.55f, 0.9f, -0.1f), new Vector3(0.35f, 0.08f, 0.35f), new Color(0.4f, 0.65f, 0.3f), PrimitiveType.Cylinder, keepCollider: false);
            Label(world, "Alchemy Label", new Vector3(8f, 1.8f, -3.5f), "ALCHEMY", new Color(0.55f, 0.4f, 0.85f));

            // ---- the training dummy and the whetstone, north
            var dummy = Station(world, "Training Dummy", new Vector3(-1.5f, 0, 10.5f), 2.3f);
            Prop(b, dummy, "Dummy Post", new Vector3(0, 0.9f, 0), new Vector3(0.18f, 1.8f, 0.18f), Wood * 0.8f);
            Prop(b, dummy, "Dummy Body", new Vector3(0, 1.25f, 0), new Vector3(0.6f, 0.7f, 0.35f), new Color(0.85f, 0.75f, 0.5f), PrimitiveType.Capsule);
            Prop(b, dummy, "Dummy Arms", new Vector3(0, 1.45f, 0), new Vector3(1.3f, 0.12f, 0.12f), Wood * 0.8f, keepCollider: false);
            Prop(b, dummy, "Dummy Head", new Vector3(0, 1.85f, 0), new Vector3(0.38f, 0.38f, 0.38f), new Color(0.85f, 0.75f, 0.5f), PrimitiveType.Sphere, keepCollider: false);
            Label(world, "Dummy Label", new Vector3(-1.5f, 2.5f, 10.5f), "DUMMY", Wood);
            var whetstone = Station(world, "Whetstone", new Vector3(2.5f, 0, 10.5f), 2f);
            Prop(b, whetstone, "Whetstone Frame", new Vector3(0, 0.35f, 0), new Vector3(0.9f, 0.7f, 0.5f), Wood * 0.85f);
            var wheel = Prop(b, whetstone, "Whetstone Wheel", new Vector3(0, 0.85f, 0), new Vector3(0.7f, 0.08f, 0.7f), Stone, PrimitiveType.Cylinder, keepCollider: false);
            wheel.transform.localRotation = Quaternion.Euler(0, 0, 90);
            Label(world, "Whetstone Label", new Vector3(2.5f, 1.6f, 10.5f), "WHETSTONE", Stone);

            // ---- coin pouches lying around, and a crate of free bread
            var pouches = new[] { new Vector3(-3.5f, 0, -2.5f), new Vector3(4.5f, 0, 1.5f), new Vector3(-12.5f, 0, 9.5f) };
            for (int i = 0; i < pouches.Length; i++)
            {
                var pouch = Station(world, "Coin Pouch " + (i + 1), pouches[i], 0.8f);
                Prop(b, pouch, "Pouch Bag", new Vector3(0, 0.22f, 0), new Vector3(0.4f, 0.4f, 0.4f), new Color(0.6f, 0.42f, 0.25f), PrimitiveType.Sphere, keepCollider: false);
                Prop(b, pouch, "Pouch Coin", new Vector3(0.12f, 0.45f, 0), new Vector3(0.16f, 0.02f, 0.16f), new Color(0.95f, 0.78f, 0.3f), PrimitiveType.Cylinder, keepCollider: false);
            }
            var crate = Station(world, "Bread Crate", new Vector3(11.5f, 0, -8.5f), 2f);
            Prop(b, crate, "Crate Box", new Vector3(0, 0.35f, 0), new Vector3(0.9f, 0.7f, 0.9f), Wood * 1.1f);
            Prop(b, crate, "Crate Loaves", new Vector3(0, 0.75f, 0), new Vector3(0.6f, 0.15f, 0.35f), new Color(0.85f, 0.6f, 0.3f), PrimitiveType.Capsule, keepCollider: false);

            Cameras(player);
            var walking = character.Player as PlayerDirectional;
            DemoCharacter.Help("Inventory",
                DemoCharacter.HelpRow.Of(walking?.move ?? "wasd", "walk"),
                DemoCharacter.HelpRow.Of(Backpack, "backpack"),
                DemoCharacter.HelpRow.Of(Talk, "trade, open, craft, mend"),
                DemoCharacter.HelpRow.Words("1-5", "hotbar"),
                DemoCharacter.HelpRow.Of(Hit, "hit the dummy"),
                DemoCharacter.HelpRow.Of("<Mouse>/leftButton", "use, buy, sell, move"),
                DemoCharacter.HelpRow.Of("<Mouse>/rightButton", "item menu; hold: camera"),
                DemoCharacter.HelpRow.Words("Drag", "move, onto hotbar, out: drop"));

            AssetDatabase.SaveAssets();
            DemoData.Attach(DemoData.LoadAt(Data), name => GameObject.Find(name), Folder);
            b.SaveScene(scene, Scene);
            Selection.activeGameObject = player;
            Debug.Log("[Strand] The Inventory demo created at " + Scene + ". Press Play and open the backpack with I.");
        }

        /// <summary>The demo's currency, kinds, items and recipes, as assets in a Resources folder so the module finds them.</summary>
        static Items MakeItems(DemoBuilder b)
        {
            string folder = b.Sub("Resources/Inventory");
            string icons = b.Sub("Icons");
            var it = new Items();
            it.Gold = Asset<StrandCurrency>(folder, "Gold");
            it.Gold.Configure("gold", "Gold",
                new StrandCurrency.CoinEntry { name = "Copper", symbol = "c", value = 1, color = new Color(0.8f, 0.5f, 0.3f) },
                new StrandCurrency.CoinEntry { name = "Silver", symbol = "s", value = 10, color = new Color(0.8f, 0.82f, 0.88f) },
                new StrandCurrency.CoinEntry { name = "Gold", symbol = "g", value = 100, color = new Color(0.95f, 0.78f, 0.3f) });
            EditorUtility.SetDirty(it.Gold);

            // Kinds: items the others are a kind of; their values are the defaults the others inherit.
            it.Weapon = Item(folder, "Weapon", "Anything that hits. Its kinds inherit damage and durability.", null, 1, false,
                DemoBuilder.Number("damage", 5), DemoBuilder.Number("durability", 50), DemoBuilder.Number("max-durability", 50));
            it.Weapon.ConfigureMore(tint: new Color(0.6f, 0.65f, 0.75f));
            it.Food = Item(folder, "Food", "Anything you can eat.", null, 10, true, DemoBuilder.Number("heals", 5));
            it.Food.ConfigureMore(tint: new Color(0.85f, 0.6f, 0.3f));
            it.Material = Item(folder, "Material", "Raw stuff for crafting.", null, 20, false);
            it.Material.ConfigureMore(tint: new Color(0.55f, 0.55f, 0.6f));
            it.Gem = Item(folder, "Gem", "Goes in a socket and adds its damage to the weapon.", null, 5, false, DemoBuilder.Number("damage", 2));
            it.Gem.ConfigureMore(tint: new Color(0.6f, 0.4f, 0.9f));

            it.Bar = Item(folder, "Iron Bar", "Forged from ore at the anvil.", Icon(icons, "Iron Bar", Bar), 10, false);
            it.Bar.ConfigureMore(it.Material, new Color(0.62f, 0.64f, 0.7f), 12);
            it.Bar.Weight = 1;
            it.Ore = Item(folder, "Iron Ore", "Two make a bar at the anvil.", Icon(icons, "Iron Ore", Ore), 20, false);
            it.Ore.ConfigureMore(it.Material, new Color(0.5f, 0.42f, 0.38f), 4);
            it.Ore.Weight = 0.5f;
            it.Leather = Item(folder, "Leather", "Wraps a grip.", Icon(icons, "Leather", Leather), 10, false);
            it.Leather.ConfigureMore(it.Material, new Color(0.6f, 0.4f, 0.25f), 6);
            it.Herb = Item(folder, "Red Herb", "Two brew a potion at the alchemy table.", Icon(icons, "Red Herb", Herb), 20, false);
            it.Herb.ConfigureMore(it.Material, new Color(0.85f, 0.3f, 0.3f), 3);

            it.Ruby = Item(folder, "Ruby", "Adds 5 damage in a socket.", Icon(icons, "Ruby", (x, y) => Gem(x, y, Hex("#E5484D"))), 5, false, DemoBuilder.Number("damage", 5));
            it.Ruby.ConfigureMore(it.Gem, Hex("#E5484D"), 60);
            it.Sapphire = Item(folder, "Sapphire", "Adds 3 damage in a socket.", Icon(icons, "Sapphire", (x, y) => Gem(x, y, Hex("#3E7BFA"))), 5, false, DemoBuilder.Number("damage", 3));
            it.Sapphire.ConfigureMore(it.Gem, Hex("#3E7BFA"), 45);

            it.RustySword = Item(folder, "Rusty Sword", "Worn at the hip. Old, but it still cuts. Take it apart for a bar.", Icon(icons, "Rusty Sword", (x, y) => Sword(x, y, Hex("#B7835A"))), 1, false,
                DemoBuilder.Number("damage", 6), DemoBuilder.Number("durability", 40), DemoBuilder.Number("max-durability", 40));
            it.RustySword.ConfigureMore(it.Weapon, Hex("#B7835A"), 30, 1, 3, 1, it.Gem, 0, "", (it.Bar, 1));
            it.RustySword.ConfigureEquipment("hip", SwordLooks(b, "Rusty Sword", Hex("#9C6B4A")));
            it.RustySword.Weight = 3;
            it.IronSword = Item(folder, "Iron Sword", "Worn at the hip. Two sockets for gems.", Icon(icons, "Iron Sword", (x, y) => Sword(x, y, Hex("#C9D1DE"))), 1, false,
                DemoBuilder.Number("damage", 12), DemoBuilder.Number("durability", 100), DemoBuilder.Number("max-durability", 100));
            it.IronSword.ConfigureMore(it.Weapon, Hex("#C9D1DE"), 120, 1, 3, 2, it.Gem, 0, "", (it.Bar, 2));
            it.IronSword.ConfigureEquipment("hip", SwordLooks(b, "Iron Sword", Hex("#C9D1DE")));
            it.IronSword.Weight = 3;
            it.Shield = Item(folder, "Wooden Shield", "Round and heavy. Takes 2 × 2 cells. Comes apart into a bar.", Icon(icons, "Wooden Shield", Shield), 1, false, DemoBuilder.Number("defense", 4));
            it.Shield.ConfigureMore(null, Wood, 40, 2, 2, 0, null, 0, "", (it.Bar, 1));
            it.Shield.Weight = 5;

            it.Potion = Item(folder, "Health Potion", "Heals. Potions share a 4 second wait.", Icon(icons, "Health Potion", Potion), 5, true, DemoBuilder.Number("heals", 25));
            it.Potion.ConfigureMore(null, Hex("#E5487F"), 15, 1, 1, 0, null, 4f, "potion");
            it.Potion.Weight = 0.5f;
            it.Bread = Item(folder, "Bread", "A food. Eating any food runs the same Event.", Icon(icons, "Bread", Bread), 10, true);
            it.Bread.ConfigureMore(it.Food, Hex("#D9A15A"), 3);
            it.Apple = Item(folder, "Green Apple", "A food, crisp.", Icon(icons, "Green Apple", Apple), 10, true);
            it.Apple.ConfigureMore(it.Food, Hex("#7BC74D"), 2);
            it.Upgrade = Item(folder, "Backpack Upgrade", "Use it: the backpack grows a row.", Icon(icons, "Backpack Upgrade", Upgrade), 1, true);
            it.Upgrade.ConfigureMore(null, Hex("#8B6FE8"), 80, 2, 2);

            Recipe(folder, "Iron Bar", "anvil", new[] { (it.Ore, 2) }, (it.Bar, 1));
            Recipe(folder, "Iron Sword", "anvil", new[] { (it.Bar, 3), (it.Leather, 1) }, (it.IronSword, 1));
            Recipe(folder, "Health Potion", "alchemy", new[] { (it.Herb, 2) }, (it.Potion, 1));
            Recipe(folder, "Sapphire", "alchemy", new[] { (it.Herb, 4), (it.Ore, 1) }, (it.Sapphire, 1));
            foreach (var item in new[] { it.Weapon, it.Food, it.Material, it.Gem, it.Bar, it.Ore, it.Leather, it.Herb, it.Ruby, it.Sapphire, it.RustySword, it.IronSword, it.Shield, it.Potion, it.Bread, it.Apple, it.Upgrade })
                EditorUtility.SetDirty(item);
            return it;
        }

        static T Asset<T>(string folder, string name) where T : ScriptableObject
        {
            string path = $"{folder}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        static StrandItem Item(string folder, string name, string description, Sprite? icon, int stack, bool consumed, params StrandVariable[] values)
        {
            var item = Asset<StrandItem>(folder, name);
            item.Configure(StrandItem.IdFrom(name), name, description, icon, stack, consumed, values);
            return item;
        }

        static void Recipe(string folder, string name, string station, (StrandItem, int)[] takes, params (StrandItem, int)[] makes)
        {
            var recipe = Asset<StrandRecipe>(folder, "Make " + name);
            recipe.Configure(StrandItem.IdFrom("make " + name), name, station, takes, makes);
            EditorUtility.SetDirty(recipe);
        }

        /// <summary>Wears the item at the hip from the start: a slot on the hips bone, the blade down along the leg.</summary>
        static void Wear(GameObject player, StrandItem item)
        {
            var animator = player.GetComponentInChildren<Animator>();
            if (!player.TryGetComponent<StrandEquipment>(out var equipment)) equipment = player.AddComponent<StrandEquipment>();
            var slot = new StrandEquipment.Slot { name = "hip", item = item };
            if (animator != null && animator.isHuman && animator.GetBoneTransform(HumanBodyBones.Hips) is Transform hips)
            {
                var root = player.transform;
                // Tip down and back, the flat of the blade facing out.
                var turn = Quaternion.LookRotation(new Vector3(-0.12f, -1, -0.35f), Vector3.left);
                slot.position = hips.InverseTransformPoint(hips.position + root.rotation * new Vector3(-0.24f, -0.02f, -0.06f));
                slot.rotation = (Quaternion.Inverse(hips.rotation) * root.rotation * turn).eulerAngles;
            }
            equipment.Configure(slot);
            EditorUtility.SetDirty(equipment);
        }

        /// <summary>A sword's worn looks, saved once as a prefab: the blade along +Z (down the leg once worn).</summary>
        static GameObject SwordLooks(DemoBuilder b, string name, Color blade)
        {
            string path = $"{b.Sub("Prefabs")}/{name} Worn.prefab";
            var root = new GameObject(name + " Worn");
            Prop(b, root.transform, "Blade", new Vector3(0, 0, 0.42f), new Vector3(0.07f, 0.02f, 0.7f), blade, keepCollider: false, material: name + " Blade");
            Prop(b, root.transform, "Guard", new Vector3(0, 0, 0.05f), new Vector3(0.2f, 0.03f, 0.04f), new Color(0.75f, 0.6f, 0.3f), keepCollider: false, material: "Sword Guard");
            Prop(b, root.transform, "Grip", new Vector3(0, 0, -0.05f), new Vector3(0.035f, 0.035f, 0.16f), new Color(0.35f, 0.22f, 0.15f), keepCollider: false, material: "Sword Grip");
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>The demo character, standing still (no player input), with a reach zone.</summary>
        static GameObject Npc(DemoBuilder b, GameObject? prefab, string name, Vector3 at, Color color)
        {
            var go = DemoCharacter.Character(b, name, at, color, prefab);
            go.tag = "Untagged";
            var character = go.GetComponent<StrandCharacter>();
            character.PlayerControlled = false;
            character.Footsteps.enabled = false;
            DemoCharacter.Keep(character);
            var zone = go.AddComponent<SphereCollider>();
            zone.isTrigger = true;
            zone.center = new Vector3(0, 1, 0);
            zone.radius = 2.6f;
            DemoBuilder.Locals(go, DemoBuilder.Bool("in_reach"));
            if (PrefabUtility.IsPartOfPrefabInstance(go)) PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            return go;
        }

        /// <summary>An empty object with a reach trigger of its own (where its Events go), its looks as children.</summary>
        static Transform Station(Transform parent, string name, Vector3 at, float reach)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var zone = go.AddComponent<SphereCollider>();
            zone.isTrigger = true;
            zone.center = new Vector3(0, 0.6f, 0);
            zone.radius = reach;
            DemoBuilder.Locals(go, DemoBuilder.Bool("in_reach"));
            return go.transform;
        }

        /// <summary>A primitive at a spot in its parent's space.</summary>
        static GameObject Prop(DemoBuilder b, Transform parent, string name, Vector3 at, Vector3 size, Color color, PrimitiveType type = PrimitiveType.Cube,
            bool keepCollider = true, string? material = null) =>
            b.Primitive(type, name, at, size, b.Material("Inventory " + (material ?? name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', ' ')), color), parent, keepCollider: keepCollider);

        /// <summary>A third-person shot (right mouse turns it, so the cursor stays free for the window) as the main camera.</summary>
        static void Cameras(GameObject player)
        {
            var go = new GameObject("Third Person Shot");
            go.transform.SetParent(new GameObject("Shots").transform, false);
            var main = go.AddComponent<StrandShotCamera>();
            main.FieldOfView.Constant = 45;
            var third = main.Use<ShotTypeThirdPerson>();
            main.IsMain = true;
            third.thirdPerson.distance.Constant = 9f;
            third.thirdPerson.pivotHeight = 1.2f;
            third.thirdPerson.yaw = 0;
            third.thirdPerson.pitch = 35;
            third.thirdPerson.minPitch = 5;
            third.thirdPerson.maxPitch = 70;
            third.look.mouse = PlayerLook.MouseMode.WhileHeld;
            var camera = UnityEngine.Camera.main;
            if (camera == null) return;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = DemoCharacter.Background;
            camera.fieldOfView = 45;
            camera.nearClipPlane = 0.05f;
            var rotation = Quaternion.Euler(35, 0, 0);
            camera.transform.SetPositionAndRotation(player.transform.position + Vector3.up * 1.2f + rotation * Vector3.back * 9f, rotation);
            camera.gameObject.AddComponent<StrandMainCamera>().LockCursor = false;
        }

        static void Label(Transform parent, string name, Vector3 at, string text, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.rotation = Quaternion.Euler(30, 0, 0);   // facing the camera
            var mesh = go.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.font = font;
            mesh.text = text;
            color.a = 1;
            mesh.color = color;
            mesh.fontSize = 48;
            mesh.characterSize = 0.06f;
            mesh.fontStyle = FontStyle.Bold;
            mesh.anchor = TextAnchor.MiddleCenter;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        // ---- item icons, drawn in code so the package ships no image files (64 × 64, y up)

        static Color Sword(int x, int y, Color blade)
        {
            // diagonal: tip at the top right, grip at the bottom left
            float u = (x + y) / 2f, v = (x - y) / 2f;
            if (u > 22 && u < 58 && Mathf.Abs(v) < 3.2f) return Mathf.Abs(v) < 1 ? Color.Lerp(blade, Color.white, 0.4f) : blade;
            if (u > 19 && u <= 22 && Mathf.Abs(v) < 10) return Hex("#C9A04A");
            if (u > 8 && u <= 19 && Mathf.Abs(v) < 2.2f) return Hex("#6B4428");
            if (u > 5 && u <= 8 && Mathf.Abs(v) < 3.5f) return Hex("#C9A04A");
            return Color.clear;
        }

        static Color Gem(int x, int y, Color c)
        {
            float d = Mathf.Abs(x - 32) + Mathf.Abs(y - 30) * 1.2f;
            if (d >= 26) return Color.clear;
            if (d > 22) return Shade(c, 0.7f);
            return y > 34 && x < 32 ? Color.Lerp(c, Color.white, 0.45f) : c;
        }

        static Color Potion(int x, int y)
        {
            float d = Dist(x, y, 32, 24);
            if (d < 19)
            {
                if (Dist(x, y, 25, 30) < 4) return Hex("#FFE4F2");
                return y < 28 ? (d > 16.5f ? Shade(Hex("#E5487F"), 0.75f) : Hex("#E5487F")) : Hex("#C9B8E8");
            }
            if (x > 26 && x < 38 && y >= 40 && y < 52) return Hex("#C9B8E8");
            if (x > 24 && x < 40 && y >= 52 && y < 60) return Hex("#9C6B3F");
            return Color.clear;
        }

        static Color Bread(int x, int y)
        {
            float k = Mathf.Pow((x - 32) / 26f, 2) + Mathf.Pow((y - 30) / 16f, 2);
            if (k >= 1) return Color.clear;
            if ((x == 22 || x == 23 || x == 32 || x == 33 || x == 42 || x == 43) && y > 32 && y < 42) return Hex("#F2D39B");
            return k > 0.75f ? Hex("#A86B2D") : Hex("#D9A15A");
        }

        static Color Apple(int x, int y)
        {
            if (x >= 31 && x <= 33 && y >= 46 && y < 56) return Hex("#6B4428");
            if (Dist(x, y, 40, 52) < 5 && y > 49) return Hex("#3F8F3A");
            float d = Mathf.Min(Dist(x, y, 26, 28), Dist(x, y, 38, 28));
            if (d >= 16) return Color.clear;
            if (Dist(x, y, 24, 34) < 4) return Hex("#D7F5C2");
            return d > 13.5f ? Hex("#4E9A34") : Hex("#7BC74D");
        }

        static Color Ore(int x, int y)
        {
            float d = Dist(x, y, 32, 28) + 3 * Mathf.Sin(x * 0.6f) + 2 * Mathf.Cos(y * 0.7f);
            if (d >= 22) return Color.clear;
            if (Dist(x, y, 26, 32) < 3.5f || Dist(x, y, 38, 24) < 3 || Dist(x, y, 34, 36) < 2.5f) return Hex("#D9DDE5");
            return d > 18 ? Hex("#4A3C35") : Hex("#7A665A");
        }

        static Color Bar(int x, int y)
        {
            // a trapezoid ingot
            float half = 24 - (y - 18) * 0.35f;
            if (y < 18 || y > 40 || Mathf.Abs(x - 32) > half) return Color.clear;
            if (y > 36) return Hex("#E3E7EE");
            return Mathf.Abs(x - 32) > half - 3 ? Hex("#7D8594") : Hex("#AEB5C2");
        }

        static Color Leather(int x, int y)
        {
            if (x < 12 || x > 52 || y < 16 || y > 48) return Color.clear;
            if (((x - 12) % 6 == 0 && (y == 18 || y == 46)) || ((y - 16) % 6 == 0 && (x == 14 || x == 50))) return Hex("#F2D39B");
            return x < 15 || x > 49 || y < 19 || y > 45 ? Hex("#6E4426") : Hex("#9A6236");
        }

        static Color Herb(int x, int y)
        {
            if (Mathf.Abs(x - 32) < 1.5f && y > 8 && y < 40) return Hex("#3F7A35");
            float left = Mathf.Pow((x - 22) / 10f, 2) + Mathf.Pow((y - 30) / 6f, 2);
            float right = Mathf.Pow((x - 42) / 10f, 2) + Mathf.Pow((y - 22) / 6f, 2);
            if (left < 1 || right < 1) return Hex("#5DA34A");
            if (Dist(x, y, 32, 46) < 8) return Hex("#E5484D");
            return Color.clear;
        }

        static Color Shield(int x, int y)
        {
            float d = Dist(x, y, 32, 32);
            if (d >= 28) return Color.clear;
            if (d > 24) return Hex("#8A8F99");
            if (d < 6) return Hex("#C9CDD4");
            return (x / 8) % 2 == 0 ? Hex("#9C6B3F") : Hex("#B7834E");
        }

        static Color Upgrade(int x, int y)
        {
            // a backpack with a plus
            if (x > 16 && x < 48 && y > 8 && y < 46)
            {
                if (Mathf.Abs(x - 32) < 2.5f && y > 18 && y < 38 || Mathf.Abs(y - 28) < 2.5f && x > 22 && x < 42) return Hex("#FFFFFF");
                return x < 19 || x > 45 || y < 11 ? Hex("#5B44B8") : Hex("#8B6FE8");
            }
            if (Dist(x, y, 32, 48) < 9 && Dist(x, y, 32, 48) > 5 && y > 46) return Hex("#5B44B8");
            return Color.clear;
        }

        static Sprite? Icon(string folder, string name, Func<int, int, Color> pixel)
        {
            string path = $"{folder}/{name}.png";
            if (!File.Exists(path))
            {
                var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                        texture.SetPixel(x, y, pixel(x, y));
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path);
            }
            if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static float Dist(float x, float y, float cx, float cy) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
        static Color Hex(string hex) => StrandUI.Hex(hex);
        static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
    }
}
