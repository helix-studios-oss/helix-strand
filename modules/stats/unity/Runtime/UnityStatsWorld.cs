#nullable enable
using UnityEngine;

namespace Strand.Modules.Stats
{
    /// <summary>Stats in Unity: objects with a Strand Stats have the stats and attributes it lists.</summary>
    public sealed class UnityStatsWorld : IStatsWorld
    {
        public static GameObject? GameObjectOf(object? obj)
        {
            if (obj is GameObject go) return go != null ? go : null;
            if (obj is Component c) return c != null ? c.gameObject : null;
            return null;
        }

        public bool TryGetSheet(object obj, out StatSheet sheet)
        {
            var go = GameObjectOf(obj);
            if (go != null && go.TryGetComponent<StrandStats>(out var stats))
            {
                sheet = stats.ToSheet();
                return true;
            }
            sheet = null!;
            return false;
        }

        public bool IsPresent(object obj)
        {
            var go = GameObjectOf(obj);
            return go != null && go.activeInHierarchy;
        }

        public bool Exists(object obj) => GameObjectOf(obj) != null;
    }
}
