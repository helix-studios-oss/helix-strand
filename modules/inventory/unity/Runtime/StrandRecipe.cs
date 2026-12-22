#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Inventory
{
    /// <summary>
    /// A crafting recipe: the items it takes and the items it makes. A station (anvil, alchemy) limits the
    /// crafting windows that list it. Keep it in a Resources folder so Strand finds it while playing.
    /// </summary>
    [CreateAssetMenu(menuName = "Strand/Recipe", fileName = "New Recipe", order = 22)]
    public sealed class StrandRecipe : ScriptableObject
    {
        [Tooltip("What Events use to name this recipe. Lowercase, no spaces: iron-sword.")]
        [SerializeField] string id = "";
        [Tooltip("Shown in the crafting window. Empty: the name of what it makes.")]
        [SerializeField] string displayName = "";
        [TextArea(2, 4)]
        [SerializeField] string description = "";
        [Tooltip("Where it is made: a crafting window opened for this station lists it. Empty: anywhere.")]
        [SerializeField] string station = "";
        [SerializeField] List<StrandInventory.Entry> ingredients = new List<StrandInventory.Entry>();
        [SerializeField] List<StrandInventory.Entry> results = new List<StrandInventory.Entry>();

        public string Id => string.IsNullOrEmpty(id) ? StrandItem.IdFrom(name) : id;
        public string Station => station;
        public List<StrandInventory.Entry> Ingredients => ingredients;
        public List<StrandInventory.Entry> Results => results;

        public string DisplayName
        {
            get
            {
                if (!string.IsNullOrEmpty(displayName)) return displayName;
                foreach (var r in results) if (r.item != null) return r.item.DisplayName;
                return name;
            }
        }

        public RecipeDefinition ToDefinition()
        {
            var r = new RecipeDefinition(Id, DisplayName) { Description = description, Station = station ?? "", Source = this };
            foreach (var e in ingredients) if (e.item != null && e.amount > 0) r.Ingredients.Add((e.item.Id, e.amount));
            foreach (var e in results) if (e.item != null && e.amount > 0) r.Results.Add((e.item.Id, e.amount));
            return r;
        }

        /// <summary>Sets it up from code (demo builders, tests).</summary>
        public void Configure(string recipeId, string recipeName, string where, (StrandItem item, int amount)[] takes, params (StrandItem item, int amount)[] makes)
        {
            id = recipeId;
            displayName = recipeName;
            station = where;
            ingredients = new List<StrandInventory.Entry>();
            foreach (var (item, amount) in takes) ingredients.Add(new StrandInventory.Entry { item = item, amount = amount });
            results = new List<StrandInventory.Entry>();
            foreach (var (item, amount) in makes) results.Add(new StrandInventory.Entry { item = item, amount = amount });
        }

        void OnValidate()
        {
            if (string.IsNullOrEmpty(id)) id = StrandItem.IdFrom(name);
        }
    }
}
