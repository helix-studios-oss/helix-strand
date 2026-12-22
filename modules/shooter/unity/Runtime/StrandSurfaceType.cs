#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Shooter
{
    /// <summary>
    /// What a surface is made of, and how bullets landing on it look and sound: metal sparks and rings, wood splinters,
    /// concrete dust. Objects get it from a Strand Surface on them (or a parent), or from their collider's physics
    /// material when one of these lists it. A shot's surface reaches Events as the "surface" arg of When a shot hits.
    /// </summary>
    [CreateAssetMenu(menuName = "Strand/Surface Type", fileName = "Surface Type", order = 360)]
    public sealed class StrandSurfaceType : ScriptableObject
    {
        [Tooltip("Its name in Events (When a shot hits gives it as \"surface\"). Empty: the asset's name in lower case.")]
        [SerializeField] string id = "";

        [Tooltip("Colliders with one of these physics materials are this surface, without a Strand Surface on them.")]
        [SerializeField] PhysicsMaterial[] materials = new PhysicsMaterial[0];

        [Header("Bullets landing on it")]
        [Tooltip("Shown where a bullet lands, facing out of the surface, instead of the gun's Impact Prefab or the built-in sparks. Removed after 2 seconds.")]
        [SerializeField] GameObject? impactPrefab = null;

        [Tooltip("One of these plays where a bullet lands, instead of the gun's Impact Sounds.")]
        [SerializeField] AudioClip[] impactSounds = new AudioClip[0];

        [Range(0f, 1f)] [SerializeField] float volume = 1f;

        [Tooltip("The built-in sparks' color (bright chips that fall).")]
        [SerializeField] Color sparks = new Color(1f, 0.82f, 0.45f, 1f);

        [Tooltip("How many sparks fly, as a share of the usual: 0 none (soft ground), 2 twice as many (metal).")]
        [Range(0f, 3f)] [SerializeField] float sparkAmount = 1f;

        [Tooltip("The built-in puff's color (dust, splinters, water).")]
        [SerializeField] Color dust = new Color(0.55f, 0.53f, 0.5f, 0.5f);

        [Tooltip("Bullets leave holes on it.")]
        [SerializeField] bool holes = true;

        [Tooltip("What its bullet holes look like. Empty: the gun's Hole Material, else a round dark spot.")]
        [SerializeField] Material? holeMaterial = null;

        [Tooltip("The size of its holes, as a share of the usual.")]
        [Range(0.2f, 3f)] [SerializeField] float holeSize = 1f;

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandSurfaceType> loaded = new List<StrandSurfaceType>();

        /// <summary>Its name in Events.</summary>
        public string Id => string.IsNullOrWhiteSpace(id) ? name.ToLowerInvariant() : id.Trim();
        public GameObject? ImpactPrefab { get => impactPrefab; set => impactPrefab = value; }
        public AudioClip[] ImpactSounds { get => impactSounds; set => impactSounds = value; }
        public float Volume { get => volume; set => volume = value; }
        public Color Sparks { get => sparks; set => sparks = value; }
        public float SparkAmount { get => sparkAmount; set => sparkAmount = value; }
        public Color Dust { get => dust; set => dust = value; }
        public bool Holes { get => holes; set => holes = value; }
        public Material? HoleMaterial { get => holeMaterial; set => holeMaterial = value; }
        public float HoleSize { get => holeSize; set => holeSize = value; }
        public PhysicsMaterial[] Materials { get => materials; set => materials = value; }

        public void Configure(string surfaceId, Color sparkColor, float sparkShare, Color dustColor, bool leavesHoles, float holeScale = 1f)
        {
            id = surfaceId;
            sparks = sparkColor;
            sparkAmount = sparkShare;
            dust = dustColor;
            holes = leavesHoles;
            holeSize = holeScale;
        }

        void OnEnable()
        {
            if (!loaded.Contains(this)) loaded.Add(this);
        }

        void OnDisable() => loaded.Remove(this);

        /// <summary>The loaded surface type with that name (any case); null when none.</summary>
        public static StrandSurfaceType? Find(string surface)
        {
            if (string.IsNullOrEmpty(surface)) return null;
            foreach (var t in loaded)
                if (t != null && string.Equals(t.Id, surface, System.StringComparison.OrdinalIgnoreCase)) return t;
            return null;
        }

        /// <summary>What a collider is made of: a Strand Surface on it or a parent, else a type listing its physics material.</summary>
        public static StrandSurfaceType? Of(Collider collider)
        {
            if (collider == null) return null;
            var marked = collider.GetComponentInParent<StrandSurface>();
            if (marked != null && marked.Type != null) return marked.Type;
            var material = collider.sharedMaterial;
            if (material == null) return null;
            foreach (var t in loaded)
                if (t != null && System.Array.IndexOf(t.materials, material) >= 0) return t;
            return null;
        }

        /// <summary>A collider's surface name for Events: its type's, else its physics material's name in lower case, else empty.</summary>
        public static string NameOf(Collider collider)
        {
            var type = Of(collider);
            if (type != null) return type.Id;
            var material = collider != null ? collider.sharedMaterial : null;
            return material != null ? material.name.Replace(" (Instance)", "").ToLowerInvariant() : "";
        }
    }
}
