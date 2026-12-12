#nullable enable
using Strand.Modules.Character;
using UnityEngine;

namespace Strand.Modules.Ragdoll
{
    /// <summary>The Ragdoll module's world in Unity: characters with a Strand Ragdoll.</summary>
    public sealed class UnityRagdollWorld : IRagdollWorld
    {
        static StrandRagdoll? Of(object? obj)
        {
            var go = UnityCharacterWorld.GameObjectOf(obj);
            return go != null && go.TryGetComponent<StrandRagdoll>(out var r) && r.isActiveAndEnabled ? r : null;
        }

        static Vector3 V(Vec3 p) => StrandCharacter.V(p);

        public bool HasRagdoll(object character) => Of(character)?.HasBody == true;
        public RagdollSettings? SettingsOf(object character) => Of(character)?.Settings;
        public double BodySpeed(object character) => Of(character)?.BodySpeed() ?? 0;
        public bool FaceUp(object character) => Of(character)?.IsFaceUp() ?? true;

        public void Swing(object character, RagdollChain? chain, Vec3 point, Vec3 impulse) => Of(character)?.Swing(chain, V(point), V(impulse));
        public void EndSwing(object character) => Of(character)?.EndSwing();
        public void Push(object character, Vec3 impulse, Vec3 point) => Of(character)?.Push(V(impulse), V(point));
    }
}
