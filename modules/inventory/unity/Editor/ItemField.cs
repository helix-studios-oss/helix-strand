#nullable enable
using System.Collections.Generic;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Strand.Modules.Inventory.Editing
{
    /// <summary>
    /// Inspector field for parameters with the hint "item": a text field for the item id with a menu of
    /// every item asset in the project. Sentences show the item's name instead of its id.
    /// </summary>
    [InitializeOnLoad]
    static class ItemField
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static Dictionary<string, StrandItem>? cache;

        static ItemField()
        {
            StrandFieldDrawers.Register("item", Draw);
            StrandFieldDrawers.RegisterDescriber("item", Describe);
            EditorApplication.projectChanged += () => cache = null;
        }

        /// <summary>Every item asset in the project by id (the first one wins when two share an id).</summary>
        internal static Dictionary<string, StrandItem> Items()
        {
            if (cache != null) return cache;
            cache = new Dictionary<string, StrandItem>();
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(StrandItem)))
            {
                var asset = AssetDatabase.LoadAssetAtPath<StrandItem>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null && !string.IsNullOrEmpty(asset.Id) && !cache.ContainsKey(asset.Id)) cache[asset.Id] = asset;
            }
            return cache;
        }

        static string Describe(string id)
        {
            if (string.IsNullOrEmpty(id)) return "any item";
            return Items().TryGetValue(id, out var item) ? item.DisplayName : id;
        }

        static VisualElement Draw(StrandFieldContext c)
        {
            return StrandFieldDrawers.TextWithMenu(c, () =>
            {
                var menu = new GenericMenu();
                var items = new List<StrandItem>(Items().Values);
                items.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, System.StringComparison.OrdinalIgnoreCase));
                foreach (var item in items)
                {
                    string id = item.Id;
                    menu.AddItem(new GUIContent($"{item.DisplayName}   ({id})"), Equals(c.Value, id), () => c.SetAndRedraw(id));
                }
                if (items.Count == 0)
                    menu.AddDisabledItem(new GUIContent("No items yet: Assets > Create > Strand > Item"));
                menu.AddSeparator("");
                menu.AddItem(new GUIContent("New item…"), false, () => CreateItem(c));
                return menu;
            }, "The item's id. Pick one from the menu or type it.");
        }

        static void CreateItem(StrandFieldContext c)
        {
            var item = StrandResourceAssets.Create<StrandItem>("Items", "New Item", "Save the item in a Resources folder so Strand finds it while playing.");
            if (item == null) return;
            var so = new SerializedObject(item);
            so.FindProperty("id").stringValue = StrandItem.IdFrom(item.name);
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            cache = null;
            c.SetAndRedraw(item.Id);
            EditorGUIUtility.PingObject(item);
        }
    }
}
