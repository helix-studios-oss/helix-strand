#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Character
{
    /// <summary>
    /// The Character module's world in Unity: characters are GameObjects with a Strand Character, and each
    /// question goes to the character's slots (Player for input, Driver for moving and colliding, Rotation for
    /// facing, Motion for settings, Ragdoll for going limp).
    /// </summary>
    public sealed class UnityCharacterWorld : ICharacterWorld
    {
        readonly List<object> characters = new List<object>();

        public static GameObject? GameObjectOf(object? obj)
        {
            if (obj is GameObject go) return go != null ? go : null;
            if (obj is Component c) return c != null ? c.gameObject : null;
            return null;
        }

        static StrandCharacter? CharacterOf(object? obj)
        {
            var go = GameObjectOf(obj);
            return go != null && go.TryGetComponent<StrandCharacter>(out var c) ? c : null;
        }

        static StrandCharacter Require(object obj) =>
            CharacterOf(obj) ?? throw new Strand.Runtime.StrandException(Strand.Runtime.ErrorCodes.InvalidValue, "not a Strand Character");

        public static Vec3 P(Vector3 v) => StrandCharacter.P(v);
        public static Vector3 V(Vec3 p) => StrandCharacter.V(p);

        public IEnumerable<object> Characters
        {
            get
            {
                characters.Clear();
                foreach (var c in StrandCharacter.Active)
                    if (c != null) characters.Add(c.gameObject);
                return characters;
            }
        }

        public bool Exists(object obj) => GameObjectOf(obj) != null;

        public bool IsPresent(object obj)
        {
            var go = GameObjectOf(obj);
            return go != null && go.activeInHierarchy;
        }

        public bool IsCharacter(object obj) => CharacterOf(obj) != null;

        public CharacterSettings SettingsOf(object character) => Require(character).Movement;

        public bool StartsAsPlayer(object character)
        {
            var c = Require(character);
            return c.State?.Player ?? c.PlayerControlled;
        }

        public CharacterInput ReadPlayerInput(object character)
        {
            var c = CharacterOf(character);
            if (c == null) return CharacterInput.None;
            var input = c.Player.Read(c);
            // Aiming, it walks steadily (the Aim's Aim Walk).
            float share = c.Aim != null ? c.Aim.WalkShare : 1f;
            return share < 1f ? new CharacterInput(input.Move * share, input.Jump, false, input.Crouch) : input;
        }

        public bool TryGetPosition(object obj, out Vec3 position)
        {
            var go = GameObjectOf(obj);
            position = go != null ? P(go.transform.position) : Vec3.Zero;
            return go != null;
        }

        public Vec3 Forward(object obj)
        {
            var go = GameObjectOf(obj);
            return go != null ? P(go.transform.forward) : Vec3.Forward;
        }

        public MoveResult Move(object character, Vec3 delta, double height, double dt)
        {
            var c = CharacterOf(character);
            return c != null ? c.Driver.Move(c, V(delta), (float)height) : default;
        }

        public void Face(object character, Vec3 direction)
        {
            var go = GameObjectOf(character);
            var d = V(direction.Flat);
            if (go != null && d.sqrMagnitude > 1e-6f) go.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
        }

        public void Teleport(object character, Vec3 position, Vec3 forward)
        {
            var c = CharacterOf(character);
            if (c == null) return;
            var d = V(forward.Flat);
            var rotation = d.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(d, Vector3.up) : c.transform.rotation;
            c.Driver.Teleport(c, V(position), rotation);
        }

        public bool HasRoom(object character, double height)
        {
            var c = CharacterOf(character);
            return c == null || c.Driver.HasRoom(c, (float)height);
        }

        public void Sync(object character, CharacterState state)
        {
            var c = CharacterOf(character);
            if (c != null) c.Motion.Sync(state.Settings, c.gameObject);
        }

        public Vec3? FacingDirection(object character, CharacterState state, Vec3 moving)
        {
            var c = CharacterOf(character);
            if (c == null) return moving.Flat.Length > 1e-9 ? moving : (Vec3?)null;
            if (c.Aim.Facing(c) is Vector3 aiming) return P(aiming);
            return c.Rotation.Facing(c, state, V(moving)) is Vector3 f ? P(f) : (Vec3?)null;
        }

        public Vec3 NextWaypoint(object character, Vec3 from, Vec3 to)
        {
            var c = CharacterOf(character);
            return c != null ? P(c.Driver.NextWaypoint(c, V(from), V(to))) : to;
        }

        public bool SetRagdoll(object character, bool on, Vec3 velocity)
        {
            var c = CharacterOf(character);
            return c != null && c.SetRagdoll(on, V(velocity));
        }
    }
}
