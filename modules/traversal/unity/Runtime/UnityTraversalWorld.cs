#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Traversal
{
    /// <summary>The Traversal module's world in Unity: the enabled Strand Climbables, Ledges and Zip Lines.</summary>
    public sealed class UnityTraversalWorld : ITraversalWorld
    {
        readonly List<Traversable> items = new List<Traversable>();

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
    }
}
