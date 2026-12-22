#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Unity
{
    /// <summary>
    /// Reused copies of prefabs. Spawn with Reuse takes a copy that is off instead of making a new one,
    /// and Destroy turns a pooled copy off and gives it back. Copies start over in their When enabled
    /// Triggers. The pool forgets copies of a scene when it unloads (they are destroyed with it).
    /// </summary>
    public static class StrandPool
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<GameObject, Stack<GameObject>> free = new Dictionary<GameObject, Stack<GameObject>>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static GameObject? holder;

        /// <summary>A copy of a prefab, reused when one is free.</summary>
        public static GameObject Take(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            GameObject? go = null;
            if (free.TryGetValue(prefab, out var stack))
                while (stack.Count > 0 && go == null) go = stack.Pop(); // skips copies destroyed with their scene
            go ??= Make(prefab);
            if (holder != null && go.transform.parent == holder.transform) go.transform.SetParent(null, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.SetActive(true);
            return go;
        }

        /// <summary>Makes copies ahead of time, turned off, until the pool has <paramref name="count"/> free ones.</summary>
        public static void Prepare(GameObject prefab, int count)
        {
            if (!free.TryGetValue(prefab, out var stack)) free[prefab] = stack = new Stack<GameObject>();
            while (stack.Count < count) stack.Push(Make(prefab));
        }

        // A new copy, off and marked as pooled before it wakes, so its first When enabled already sees the mark.
        static GameObject Make(GameObject prefab)
        {
            if (holder == null)
            {
                // Copies are made inside an object that is off, so they don't wake up (or run On start) until taken.
                holder = new GameObject("Strand Pool");
                holder.SetActive(false);
            }
            var copy = Object.Instantiate(prefab, holder.transform);
            copy.name = prefab.name;
            copy.AddComponent<StrandPooled>().prefab = prefab;
            copy.SetActive(false);
            return copy;
        }

        /// <summary>Gives a pooled copy back (turned off). False when the object is not a pooled copy.</summary>
        public static bool Return(GameObject go)
        {
            if (go == null || !go.TryGetComponent<StrandPooled>(out var pooled) || pooled.prefab == null) return false;
            go.SetActive(false);
            if (!free.TryGetValue(pooled.prefab, out var stack)) free[pooled.prefab] = stack = new Stack<GameObject>();
            if (!stack.Contains(go)) stack.Push(go);
            return true;
        }

        /// <summary>How many free copies a prefab has.</summary>
        public static int FreeCount(GameObject prefab) => free.TryGetValue(prefab, out var stack) ? stack.Count : 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            free.Clear();
            holder = null;
        }
    }
}
