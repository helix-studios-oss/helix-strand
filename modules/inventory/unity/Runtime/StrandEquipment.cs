#nullable enable
using System;
using System.Collections.Generic;
using Strand.Json;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Inventory
{
    /// <summary>
    /// Places on a character's body that show the item worn there: a pistol at the hip, a rifle on the back, a helmet.
    /// An item goes in the slot its Equip Slot names. It stays in the bag; equipped, its Model hangs from the slot's
    /// bone, and it comes off when the bag no longer has it. Using an equipment item in the inventory window puts it on
    /// or takes it off. Something else can hide a worn item meanwhile (a gun in its hands: see <see cref="SetHeld"/>).
    /// </summary>
    [AddComponentMenu("Strand/Equipment")]
    [DisallowMultipleComponent]
    public sealed class StrandEquipment : MonoBehaviour
    {
        [Serializable]
        public sealed class Slot
        {
            [Tooltip("What items name in their Equip Slot: hip, back, head.")]
            public string name = "hip";
            [Tooltip("The bone it hangs from (a Humanoid's). With At set, that instead.")]
            public HumanBodyBones bone = HumanBodyBones.Hips;
            [Tooltip("Optional: the transform it hangs from, instead of the bone.")]
            public Transform? at;
            [Tooltip("Where the model sits, in the bone's space.")]
            public Vector3 position;
            [Tooltip("How the model turns, in the bone's space.")]
            public Vector3 rotation;
            [Tooltip("The item it wears at the start (the bag needs one).")]
            public StrandItem? item;

            [NonSerialized] public StrandItem? worn;
            [NonSerialized] public GameObject? shown;
        }

        [SerializeField] List<Slot> slots = new List<Slot>();

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandEquipment> active = new List<StrandEquipment>();

        public static IReadOnlyList<StrandEquipment> Active => active;

        // Items something else holds now (a gun in its hands): their worn models hide.
        readonly HashSet<string> held = new HashSet<string>(StringComparer.Ordinal);
        // Loaded slots whose item isn't in the bag yet (the bag may load after): slot → item id.
        // What the bag held at its last change, so an item picked up again goes back into its free slot.
        readonly HashSet<string> had = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string, string> pending = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // Worn models sliding into their slot from where something let go of them (a gun put away): where they start, in the bone's space, and since when.
        readonly Dictionary<Slot, (Vector3 Position, Quaternion Rotation, float Since)> sliding = new Dictionary<Slot, (Vector3, Quaternion, float)>();
        const float SlideSeconds = 0.2f;
        InventoryService? service;

        public List<Slot> Slots => slots;

        /// <summary>Something was put on or taken off (the slot).</summary>
        public event Action<Slot>? Changed;

        /// <summary>Sets the slots up from code (demo builders, tests).</summary>
        public void Configure(params Slot[] places) => slots = new List<Slot>(places);

        void OnEnable() { if (service != null) active.Add(this); }   // first by Start: before it, it wears nothing yet
        void OnDisable() => active.Remove(this);

        void Start()
        {
            service = InventoryService.Of(StrandRunner.EnsureHost());
            service.Changed += OnBagChanged;
            service.Used += OnUsed;
            foreach (var slot in slots)
                if (slot.item != null) Equip(slot.item);
            Remember();
            active.Add(this);
        }

        void Remember()
        {
            had.Clear();
            if (service != null && service.TryGetBag(gameObject, out var bag))
                foreach (var s in bag.Stacks) had.Add(s.Item.Id);
        }

        void OnDestroy()
        {
            if (service == null) return;
            service.Changed -= OnBagChanged;
            service.Used -= OnUsed;
        }

        public Slot? Find(string slotName) => slots.Find(s => string.Equals(s.name, slotName, StringComparison.OrdinalIgnoreCase));

        /// <summary>The item worn in a slot, null for none.</summary>
        public StrandItem? Worn(string slotName) => Find(slotName)?.worn;

        /// <summary>Whether it wears the item (by id) in any slot.</summary>
        public bool Wears(string itemId) => slots.Exists(s => s.worn != null && s.worn.Id == itemId);

        /// <summary>Puts the item on in its Equip Slot, taking off what was there. False without such a slot, or when its bag lacks the item.</summary>
        public bool Equip(StrandItem item)
        {
            var slot = item != null ? Find(item.EquipSlot) : null;
            if (slot == null || !Has(item!)) return false;
            if (slot.worn == item) return true;
            var old = slot.worn;
            Clear(slot);
            slot.worn = item;
            slot.shown = Show(slot, item!);
            Refresh(slot);
            Changed?.Invoke(slot);
            if (old != null) Announce(old, slot, false);
            Announce(item!, slot, true);
            return true;
        }

        /// <summary>Takes off what a slot wears. False when it wore nothing.</summary>
        public bool Unequip(string slotName)
        {
            var slot = Find(slotName);
            if (slot?.worn == null) return false;
            var old = slot.worn;
            Clear(slot);
            Changed?.Invoke(slot);
            Announce(old, slot, false);
            return true;
        }

        /// <summary>
        /// Hides a worn item while something else holds it (a gun in its hands), and shows it again: with
        /// <paramref name="from"/> (what held it), it slides from there into its slot instead of appearing in it.
        /// </summary>
        public void SetHeld(string itemId, bool isHeld, Transform? from = null)
        {
            if (string.IsNullOrEmpty(itemId) || (isHeld ? !held.Add(itemId) : !held.Remove(itemId))) return;
            foreach (var slot in slots)
            {
                if (slot.worn == null || slot.worn.Id != itemId) continue;
                Refresh(slot);
                if (!isHeld && from != null && slot.shown != null && slot.shown.transform.parent is Transform bone)
                    sliding[slot] = (bone.InverseTransformPoint(from.position), Quaternion.Inverse(bone.rotation) * from.rotation, Time.time);
            }
        }

        void LateUpdate()
        {
            if (sliding.Count == 0) return;
            foreach (var slot in new List<Slot>(sliding.Keys))
            {
                var (position, rotation, since) = sliding[slot];
                float k = Mathf.SmoothStep(0f, 1f, (Time.time - since) / SlideSeconds);
                if (slot.shown == null) { sliding.Remove(slot); continue; }
                if (k >= 1f) sliding.Remove(slot);
                slot.shown.transform.localPosition = Vector3.Lerp(position, slot.position, k);
                slot.shown.transform.localRotation = Quaternion.Slerp(rotation, Quaternion.Euler(slot.rotation), k);
            }
        }

        bool Has(StrandItem item)
        {
            var s = service ?? InventoryService.Of(StrandRunner.EnsureHost());
            return s.TryGetBag(gameObject, out var bag) && s.TryGetItem(item.Id, out var def) && bag.Count(def) > 0;
        }

        /// <summary>Fires "When equipment changes" for this character.</summary>
        void Announce(StrandItem item, Slot slot, bool on)
        {
            var host = StrandRunner.Host;
            if (host == null) return;
            var inventory = InventoryService.Of(host);
            var definition = InventoryModule.Register(inventory, item);
            var parameters = new Dictionary<string, Strand.Values.Value>
            {
                ["item"] = Strand.Values.Value.FromText(definition.Id),
                ["name"] = Strand.Values.Value.FromText(definition.Name),
                ["slot"] = Strand.Values.Value.FromText(slot.name),
                ["worn"] = Strand.Values.Value.FromBool(on),
            };
            host.FireAll(EquipmentNodes.OnChange,
                (ev, t) => inventory.MatchesItem(t, definition) && inventory.MatchesBag(ev, t, inventory.BagOf(gameObject), "character")
                    && (!t.TryGetLiteral("change", out var c) || c.Kind != Strand.Values.ValueKind.Text || c.AsText == "any" || c.AsText == (on ? "on" : "off")),
                _ => new Strand.Runtime.RunArgs(null, gameObject, parameters));
        }

        void Clear(Slot slot)
        {
            if (slot.shown != null) Destroy(slot.shown);
            slot.shown = null;
            slot.worn = null;
        }

        void Refresh(Slot slot)
        {
            if (slot.shown != null) slot.shown.SetActive(slot.worn != null && !held.Contains(slot.worn.Id));
        }

        /// <summary>A copy of the item's Model on the slot's bone: only its looks (no scripts, colliders or bodies).</summary>
        GameObject? Show(Slot slot, StrandItem item)
        {
            var parent = slot.at != null ? slot.at : GetComponentInChildren<Animator>()?.GetBoneTransform(slot.bone);
            if (item.Model == null || parent == null) return null;
            // Made under an inactive holder, so none of its scripts wake before they go.
            var holder = new GameObject("Worn");
            holder.SetActive(false);
            var made = Instantiate(item.Model, holder.transform, false);
            foreach (var c in made.GetComponentsInChildren<Component>(true))
                if (c is MonoBehaviour || c is Collider || c is Rigidbody || c is AudioSource) DestroyImmediate(c);
            made.name = item.DisplayName + " (worn)";
            made.transform.SetParent(parent, false);
            made.transform.localPosition = slot.position;
            made.transform.localRotation = Quaternion.Euler(slot.rotation);
            // The model's own size, whatever the bone's scale.
            var s = parent.lossyScale;
            var own = item.Model.transform.localScale;
            made.transform.localScale = new Vector3(own.x / Mathf.Max(1e-4f, s.x), own.y / Mathf.Max(1e-4f, s.y), own.z / Mathf.Max(1e-4f, s.z));
            Destroy(holder);
            return made;
        }

        /// <summary>What it wears, for save files: <c>{"hip": "pistol", …}</c>.</summary>
        public JsonValue Write()
        {
            var worn = new List<KeyValuePair<string, JsonValue>>();
            foreach (var slot in slots)
                if (slot.worn != null) worn.Add(new KeyValuePair<string, JsonValue>(slot.name, JsonValue.FromString(slot.worn.Id)));
            return JsonValue.FromObject(worn);
        }

        /// <summary>Wears what a save file says (slots it doesn't name come off).</summary>
        public void Read(JsonValue saved)
        {
            pending.Clear();
            foreach (var slot in slots)
            {
                string? id = saved.GetString(slot.name);
                if (id == null) { Unequip(slot.name); continue; }
                if (slot.worn != null && slot.worn.Id == id) continue;
                Unequip(slot.name);
                pending[slot.name] = id;
            }
            WearPending();
        }

        void WearPending()
        {
            if (pending.Count == 0) return;
            var s = service ?? InventoryService.Of(StrandRunner.EnsureHost());
            foreach (var slotName in new List<string>(pending.Keys))
                if (s.TryGetItem(pending[slotName], out var def) && def.Source is StrandItem asset && Equip(asset)) pending.Remove(slotName);
        }

        void OnBagChanged(Bag bag)
        {
            if (!ReferenceEquals(bag.Owner, gameObject)) return;
            WearPending();
            foreach (var slot in slots)
                if (slot.worn != null && !Has(slot.worn)) { var old = slot.worn; Clear(slot); Changed?.Invoke(slot); Announce(old, slot, false); }
            foreach (var s in bag.Stacks)
                if (!had.Contains(s.Item.Id) && s.Item.Source is StrandItem asset && !string.IsNullOrEmpty(asset.EquipSlot)
                    && Find(asset.EquipSlot) is Slot free && free.worn == null)
                    Equip(asset);
            Remember();
        }

        void OnUsed(Bag bag, ItemDefinition item)
        {
            if (!ReferenceEquals(bag.Owner, gameObject) || !(item.Source is StrandItem asset) || string.IsNullOrEmpty(asset.EquipSlot)) return;
            if (Worn(asset.EquipSlot) == asset) Unequip(asset.EquipSlot);
            else Equip(asset);
        }
    }
}
