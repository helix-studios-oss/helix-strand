#nullable enable
using System.Collections.Generic;
using Strand.Modules.Input;
using UnityEngine;

namespace Strand.Modules.Character
{
    /// <summary>
    /// The Character module's world in Unity: characters are GameObjects with a Strand Character; they move
    /// with their Character Controller, ride what they stand on when it moves, and read the player's input
    /// with Strand input bindings, turned by the main camera.
    /// </summary>
    public sealed class UnityCharacterWorld : ICharacterWorld
    {
        readonly List<object> characters = new List<object>();
        readonly Collider[] overlaps = new Collider[16];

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

        public static Vec3 P(Vector3 v) => new Vec3(v.x, v.y, v.z);
        public static Vector3 V(Vec3 p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);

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

        public bool StartsAsPlayer(object character) => Require(character).PlayerControlled;

        public CharacterInput ReadPlayerInput(object character)
        {
            var c = CharacterOf(character);
            if (c == null) return CharacterInput.None;
            var stick = Vector2.ClampMagnitude(InputBinding.Vector(c.MoveInput), 1f);
            Vector3 move;
            var cam = Camera.main;
            if (c.CameraRelative && cam != null)
            {
                var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
                forward.Normalize();
                var right = Vector3.Cross(Vector3.up, forward);
                move = right * stick.x + forward * stick.y;
            }
            else move = new Vector3(stick.x, 0, stick.y);
            return new CharacterInput(P(move), InputBinding.IsHeld(c.JumpInput), InputBinding.IsHeld(c.RunInput), InputBinding.IsHeld(c.CrouchInput));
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
            if (c == null) return default;
            var controller = c.Controller;
            var t = c.transform;

            // Ride what it stands on: follow how it moved and turned since the last frame.
            var motion = V(delta);
            if (c.Ground != null)
            {
                var spin = c.Ground.rotation * Quaternion.Inverse(c.GroundRotation);
                var carried = c.Ground.position + spin * (t.position - c.GroundPosition);
                motion += carried - t.position;
                float yaw = spin.eulerAngles.y;
                if (Mathf.Abs(Mathf.DeltaAngle(0, yaw)) > 0.01f) t.rotation = Quaternion.Euler(0, yaw, 0) * t.rotation;
            }

            float h = Mathf.Max((float)height, controller.radius * 2f);
            if (!Mathf.Approximately(controller.height, h))
            {
                controller.height = h;
                controller.center = new Vector3(controller.center.x, h / 2f, controller.center.z);
            }

            c.Ground = null;
            var flags = controller.enabled ? controller.Move(motion) : CollisionFlags.None;
            bool grounded = (flags & CollisionFlags.Below) != 0;
            if (c.Ground != null)
            {
                c.GroundPosition = c.Ground.position;
                c.GroundRotation = c.Ground.rotation;
            }
            return new MoveResult(grounded, (flags & CollisionFlags.Above) != 0, (flags & CollisionFlags.Sides) != 0);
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
            var controller = c.Controller;
            bool was = controller.enabled;
            controller.enabled = false;
            c.transform.position = V(position);
            var d = V(forward.Flat);
            if (d.sqrMagnitude > 1e-6f) c.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
            controller.enabled = was;
            c.Ground = null;
            Physics.SyncTransforms();
        }

        public bool HasRoom(object character, double height)
        {
            var c = CharacterOf(character);
            if (c == null) return true;
            var controller = c.Controller;
            float r = controller.radius * 0.95f;
            var feet = c.transform.position;
            var bottom = feet + Vector3.up * (controller.height - r);
            var top = feet + Vector3.up * Mathf.Max((float)height - r, controller.height - r);
            if (top.y <= bottom.y + 0.001f) return true;
            int n = Physics.OverlapCapsuleNonAlloc(bottom, top, r, overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (overlaps[i] != null && !overlaps[i].transform.IsChildOf(c.transform) && overlaps[i] != controller) return false;
            return true;
        }
    }
}
