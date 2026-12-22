#nullable enable
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Inventory
{
    /// <summary>
    /// An item lying in the world (ammo, a potion, a key): whatever has a Strand Inventory and walks into it takes it
    /// into its bag. What doesn't fit stays. With Respawn above 0 it comes back after that many seconds (an ammo crate).
    /// Needs a trigger collider; one is added if it has none. With a Loot Table it gives a roll of that instead (a supply
    /// crate). Items dropped from the inventory window become pickups.
    /// </summary>
    [AddComponentMenu("Strand/Pickup")]
    [DisallowMultipleComponent]
    public sealed class StrandPickup : MonoBehaviour
    {
        [Tooltip("The item it gives.")]
        [SerializeField] StrandItem? item = null;
        [Tooltip("How many.")]
        [Min(1)] [SerializeField] int amount = 1;
        [Tooltip("Seconds until it is back once taken. 0: it is gone for good.")]
        [Min(0f)] [SerializeField] float respawn = 0f;
        [Tooltip("Optional: gives a roll of this instead of the item.")]
        [SerializeField] StrandLootTable? loot = null;
        [Tooltip("Seconds before it can be taken (an item just dropped).")]
        [Min(0f)] [SerializeField] float delay = 0f;
        [Tooltip("Turns slowly in place, so it catches the eye.")]
        [SerializeField] bool spin = true;

        int left;
        float backAt = -1f, readyAt;
        Renderer[] renderers = new Renderer[0];

        public StrandItem? Item { get => item; set => item = value; }
        public int Amount { get => amount; set => amount = Mathf.Max(1, value); }
        public float Respawn { get => respawn; set => respawn = Mathf.Max(0f, value); }
        public StrandLootTable? Loot { get => loot; set => loot = value; }
        public float Delay { get => delay; set => delay = Mathf.Max(0f, value); }

        /// <summary>
        /// Puts items in the world as a pickup: the item's Model (or a small box), that can be taken after a second.
        /// </summary>
        public static StrandPickup Drop(StrandItem item, int amount, Vector3 at)
        {
            var go = new GameObject(item.DisplayName + " (dropped)");
            go.SetActive(false);
            go.transform.position = at;
            if (item.Model != null)
            {
                var looks = Instantiate(item.Model, go.transform, false);
                foreach (var c in looks.GetComponentsInChildren<Component>(true))
                    if (c is MonoBehaviour || c is Collider || c is Rigidbody || c is AudioSource) DestroyImmediate(c);
                looks.transform.localPosition = new Vector3(0, 0.3f, 0);
            }
            else
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                DestroyImmediate(box.GetComponent<Collider>());
                box.transform.SetParent(go.transform, false);
                box.transform.localPosition = new Vector3(0, 0.2f, 0);
                box.transform.localScale = Vector3.one * 0.25f;
            }
            var pickup = go.AddComponent<StrandPickup>();
            pickup.item = item;
            pickup.amount = Mathf.Max(1, amount);
            pickup.delay = 1f;
            go.SetActive(true);
            return pickup;
        }

        void Reset()
        {
            if (!TryGetComponent<Collider>(out _)) gameObject.AddComponent<SphereCollider>().radius = 0.6f;
        }

        void Awake()
        {
            left = amount;
            readyAt = Time.time + delay;
            renderers = GetComponentsInChildren<Renderer>();
            foreach (var c in GetComponents<Collider>()) c.isTrigger = true;
            if (GetComponents<Collider>().Length == 0) { var s = gameObject.AddComponent<SphereCollider>(); s.isTrigger = true; s.radius = 0.6f; }
            // Trigger events need a body on one side: a character controller has none of its own.
            if (!TryGetComponent<Rigidbody>(out var body)) body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
        }

        void Update()
        {
            if (spin && left > 0) transform.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
            if (backAt >= 0f && Time.time >= backAt) Show(true);
        }

        void OnTriggerEnter(Collider other) => Take(other);
        void OnTriggerStay(Collider other) => Take(other);

        void Take(Collider other)
        {
            if (left <= 0 || (item == null && loot == null) || Time.time < readyAt) return;
            var taker = other.GetComponentInParent<StrandInventory>();
            if (taker == null) return;
            var service = InventoryService.Of(StrandRunner.EnsureHost());
            if (loot != null)
            {
                // A roll of the table: what doesn't fit is lost.
                foreach (var (drop, n) in loot.Roll()) service.Add(taker.Bag, InventoryModule.Register(service, drop), n);
                left = 0;
            }
            else
            {
                int added = service.Add(taker.Bag, InventoryModule.Register(service, item!), left);
                if (added <= 0) return;
                left -= added;
                if (left > 0) return;
            }
            if (respawn > 0f) { Show(false); backAt = Time.time + respawn; }
            else Destroy(gameObject);
        }

        void Show(bool on)
        {
            foreach (var r in renderers) if (r != null) r.enabled = on;
            if (on) { left = amount; backAt = -1f; }
        }
    }
}
