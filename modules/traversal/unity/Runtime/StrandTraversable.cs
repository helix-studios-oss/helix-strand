#nullable enable
using System.Collections.Generic;
using Strand.Modules.Character;
using UnityEngine;

namespace Strand.Modules.Traversal
{
    /// <summary>Base of the components characters can climb, hang from or ride.</summary>
    public abstract class StrandTraversable : MonoBehaviour
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandTraversable> active = new List<StrandTraversable>();

        /// <summary>The enabled traversables.</summary>
        public static IReadOnlyList<StrandTraversable> Active => active;

        [Tooltip("Characters grab it by themselves. Off: only the Grab Instruction does.")]
        [SerializeField] bool autoGrab = true;

        public bool AutoGrab { get => autoGrab; set => autoGrab = value; }

        /// <summary>Its geometry now, in world space.</summary>
        public abstract Traversable Describe();

        protected virtual void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
        }

        protected virtual void OnDisable() => active.Remove(this);

        protected static Vec3 P(Vector3 v) => new Vec3(v.x, v.y, v.z);
    }
}
