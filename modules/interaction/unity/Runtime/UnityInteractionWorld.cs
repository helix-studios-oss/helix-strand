#nullable enable
using System.Collections.Generic;
using Strand.Modules.Character;
using UnityEngine;

namespace Strand.Modules.Interaction
{
    /// <summary>
    /// The Interaction module's world in Unity: interactives are GameObjects with a Strand Interactive, characters
    /// that can use them have a Strand Interactor. Carried things ride in a hand bone (one hand) or in front of the
    /// character (two hands) with their physics off.
    /// </summary>
    public sealed class UnityInteractionWorld : IInteractionWorld
    {
        readonly List<Interactive> list = new List<Interactive>();

        static StrandInteractive? Of(object? obj)
        {
            var go = UnityCharacterWorld.GameObjectOf(obj);
            return go != null && go.TryGetComponent<StrandInteractive>(out var i) ? i : null;
        }

        public IEnumerable<Interactive> Interactives
        {
            get
            {
                list.Clear();
                foreach (var i in StrandInteractive.Active)
                {
                    if (i == null) continue;
                    var item = i.Describe();
                    if (item != null) list.Add(item);
                }
                return list;
            }
        }

        public Interactive? Describe(object obj) => Of(obj)?.Describe();

        public bool IsInteractor(object character)
        {
            var go = UnityCharacterWorld.GameObjectOf(character);
            return go != null && go.TryGetComponent<StrandInteractor>(out var i) && i.isActiveAndEnabled;
        }

        public void Carry(object obj, object? carrier, InteractionHand hand, Vec3 at, Vec3 forward)
        {
            var item = Of(obj);
            if (item == null) return;
            var who = UnityCharacterWorld.GameObjectOf(carrier);
            if (who != null && who.TryGetComponent<StrandInteractor>(out var interactor))
            {
                interactor.Take(item, hand);
                return;
            }
            var holder = item.Carrier != null && item.Carrier.TryGetComponent<StrandInteractor>(out var h) ? h : null;
            if (holder != null) holder.PutDown(item, StrandCharacter.V(at), StrandCharacter.V(forward));
            else item.transform.position = StrandCharacter.V(at);
        }

        public bool MoveObject(object obj, Vec3 delta)
        {
            var go = UnityCharacterWorld.GameObjectOf(obj);
            if (go == null) return false;
            var d = StrandCharacter.V(delta);
            if (go.TryGetComponent<Rigidbody>(out var body))
            {
                // Something solid in the way (a wall, another crate) stops it.
                if (d.sqrMagnitude > 1e-10f && body.SweepTest(d.normalized, out var hit, d.magnitude + 0.01f, QueryTriggerInteraction.Ignore)
                    && hit.collider.GetComponentInParent<StrandCharacter>() == null)
                    return false;
                go.transform.position += d;
                body.position = go.transform.position;
                return true;
            }
            go.transform.position += d;
            return true;
        }

        public void SetOn(object obj, bool on)
        {
            // The Strand Interactive reads its item's On every frame and turns its handle.
        }
    }
}
