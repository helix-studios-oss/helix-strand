#nullable enable
using Strand.Modules.Character;
using Strand.Modules.Input;
using UnityEngine;

namespace Strand.Modules.Locomotion
{
    /// <summary>The Locomotion module's world in Unity: Strand Locomotion components, the main camera and the aim input.</summary>
    public sealed class UnityLocomotionWorld : ILocomotionWorld
    {
        static StrandLocomotion? Of(object character)
        {
            var go = UnityCharacterWorld.GameObjectOf(character);
            return go != null && go.TryGetComponent<StrandLocomotion>(out var l) && l.isActiveAndEnabled ? l : null;
        }

        public bool HasLocomotion(object character) => Of(character) != null;

        public LocomotionSettings SettingsOf(object character) => Of(character)?.Settings ?? new LocomotionSettings();

        public Vec3? ViewDirection(object character)
        {
            var l = Of(character);
            if (l == null) return null;
            var state = l.Character.State;
            // A character told to look at something looks there; the player looks where the camera does.
            var looking = UnityCharacterWorld.GameObjectOf(state?.LookTarget);
            if (looking != null && looking != l.gameObject)
            {
                var from = StrandCharacter.HeadOf(l.gameObject);
                var to = StrandCharacter.HeadOf(looking) - from;
                if (to.sqrMagnitude > 1e-6f) return StrandCharacter.P(to.normalized);
            }
            if (!l.Character.PlayerControlled) return null;
            var cam = Camera.main;
            return cam != null ? StrandCharacter.P(cam.transform.forward) : (Vec3?)null;
        }

        public bool ReadAim(object character)
        {
            var l = Of(character);
            return l != null && !string.IsNullOrEmpty(l.Aiming.input) && InputBinding.IsHeld(l.Aiming.input);
        }
    }
}
