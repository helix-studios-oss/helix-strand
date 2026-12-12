#nullable enable
using System.Collections.Generic;
using Strand.Modules.Character;
using UnityEngine;

namespace Strand.Modules.Traversal
{
    /// <summary>
    /// The Traversal module's world in Unity: the enabled Strand Climbables, Ledges and Zip Lines, and parkour
    /// for Strand Characters with a Strand Parkour (physics rays that skip the character's own colliders).
    /// </summary>
    public sealed class UnityTraversalWorld : ITraversalWorld, IParkourWorld
    {
        readonly List<Traversable> items = new List<Traversable>();
        readonly RaycastHit[] hits = new RaycastHit[16];
        readonly Collider[] overlaps = new Collider[8];

        public IEnumerable<Traversable> Traversables
        {
            get
            {
                items.Clear();
                foreach (var t in StrandTraversable.Active)
                    if (t != null && t.isActiveAndEnabled) items.Add(t.Describe());
                return items;
            }
        }

        public Traversable? Describe(object obj)
        {
            var go = obj as GameObject ?? (obj as Component)?.gameObject;
            return go != null && go.TryGetComponent<StrandTraversable>(out var t) ? t.Describe() : null;
        }
    
        // ---- parkour

        static StrandParkour? ParkourOf(object character)
        {
            var go = UnityCharacterWorld.GameObjectOf(character);
            return go != null && go.TryGetComponent<StrandParkour>(out var p) && p.isActiveAndEnabled ? p : null;
        }

        public bool HasParkour(object character) => ParkourOf(character) != null;

        public ParkourSettings SettingsOf(object character) => ParkourOf(character)?.Settings ?? new ParkourSettings();

        public bool Cast(object character, Vec3 origin, Vec3 direction, double length, out ProbeHit hit)
        {
            hit = default;
            var p = ParkourOf(character);
            var self = UnityCharacterWorld.GameObjectOf(character)?.transform;
            int mask = p != null ? (int)p.Probes.layers : ~0;
            int count = Physics.RaycastNonAlloc(StrandCharacter.V(origin), StrandCharacter.V(direction).normalized, hits, (float)length, mask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var h = hits[i];
                if (self != null && h.collider.transform.IsChildOf(self)) continue;
                if (h.distance >= best) continue;
                best = h.distance;
                hit = new ProbeHit { Point = StrandCharacter.P(h.point), Normal = StrandCharacter.P(h.normal), Distance = h.distance, Hint = StrandParkourSurface.HintOf(h.collider) };
                found = true;
            }
            return found;
        }

        public bool Fits(object character, Vec3 feet, double radius, double height)
        {
            var p = ParkourOf(character);
            var self = UnityCharacterWorld.GameObjectOf(character)?.transform;
            int mask = p != null ? (int)p.Probes.layers : ~0;
            float r = (float)radius;
            var f = StrandCharacter.V(feet);
            int count = Physics.OverlapCapsuleNonAlloc(f + Vector3.up * (r + 0.08f), f + Vector3.up * Mathf.Max(r + 0.1f, (float)height - r), r, overlaps, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (self == null || !overlaps[i].transform.IsChildOf(self))
                    return false;
            return true;
        }
    }
}
