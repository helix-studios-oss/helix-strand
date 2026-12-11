#nullable enable
using System.Collections.Generic;
using Strand.Modules.Stats;
using UnityEngine;

namespace Strand.Modules.Shooter
{
    /// <summary>How a player gun aims.</summary>
    public enum GunAim
    {
        /// <summary>Where the camera looks (the middle of the screen): third and first person.</summary>
        Camera,
        /// <summary>At the mouse cursor (or what is under it): top-down and twin-stick games.</summary>
        Mouse,
        /// <summary>Where the muzzle points.</summary>
        Muzzle,
    }

    /// <summary>
    /// Makes a GameObject a gun: the Shooter module fires it when its holder presses the fire button
    /// (player guns) or when an Instruction says so, deals damage through Strand Stats and fires its
    /// Triggers on this object's Events.
    /// </summary>
    [AddComponentMenu("Strand/Gun")]
    [DisallowMultipleComponent]
    public sealed class StrandGun : MonoBehaviour
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandGun> active = new List<StrandGun>();

        public static IReadOnlyList<StrandGun> Active => active;

        [SerializeField] GunSettings settings = new GunSettings();

        [Tooltip("Where bullets come out, pointing forward. Empty: this object.")]
        [SerializeField] Transform? muzzle = null;

        [Tooltip("Who holds it: the source of its damage, and what its bullets never hit. Empty: the nearest parent with a Strand Stats, else the root.")]
        [SerializeField] GameObject? holder = null;

        [Tooltip("The player fires it with the buttons below. Turn off for enemies and turrets (they fire with the Fire Instruction).")]
        [SerializeField] bool playerControlled = true;

        [SerializeField] string fireInput = "<Mouse>/leftButton|<Gamepad>/rightTrigger";
        [SerializeField] string reloadInput = "<Keyboard>/r|<Gamepad>/buttonWest";

        [Tooltip("How player shots aim: where the camera looks, at the mouse cursor, or where the muzzle points.")]
        [SerializeField] GunAim aim = GunAim.Camera;

        [Tooltip("What bullets and aiming can hit.")]
        [SerializeField] LayerMask hitLayers = Physics.DefaultRaycastLayers;

        [Tooltip("Draw a short line for each hitscan bullet.")]
        [SerializeField] bool tracers = true;

        [SerializeField] Color tracerColor = new Color(1f, 0.85f, 0.4f, 1f);

        [Tooltip("What flying bullets look like. Empty: a small sphere.")]
        [SerializeField] GameObject? projectilePrefab = null;

        public GunSettings Settings => settings;
        public Transform Muzzle => muzzle != null ? muzzle : transform;
        public bool PlayerControlled { get => playerControlled; set => playerControlled = value; }
        public string FireInput { get => fireInput; set => fireInput = value; }
        public string ReloadInput { get => reloadInput; set => reloadInput = value; }
        public GunAim Aim { get => aim; set => aim = value; }
        public LayerMask HitLayers { get => hitLayers; set => hitLayers = value; }
        public bool Tracers { get => tracers; set => tracers = value; }
        public Color TracerColor { get => tracerColor; set => tracerColor = value; }
        public GameObject? ProjectilePrefab { get => projectilePrefab; set => projectilePrefab = value; }

        /// <summary>Who holds it (see the field's tooltip).</summary>
        public GameObject Holder
        {
            get
            {
                if (holder != null) return holder;
                var stats = GetComponentInParent<StrandStats>();
                return stats != null ? stats.gameObject : transform.root.gameObject;
            }
            set => holder = value;
        }

        void OnEnable() => active.Add(this);
        void OnDisable() => active.Remove(this);
    }
}
