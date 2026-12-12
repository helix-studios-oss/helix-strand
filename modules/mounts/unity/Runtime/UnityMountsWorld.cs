#nullable enable
using System.Collections.Generic;
using Strand.Modules.Character;
using UnityEngine;

namespace Strand.Modules.Mounts
{
    /// <summary>
    /// Mounts in Unity: Strand Mounts move over colliders (ground probes under the front and hind feet, sphere casts
    /// for walls), Strand Riders sit on their Seat transforms, and room to get on and off is checked with capsules.
    /// </summary>
    public sealed class UnityMountsWorld : IMountsWorld
    {
        static GameObject? GameObjectOf(object? obj) => UnityCharacterWorld.GameObjectOf(obj);

        static T? Get<T>(object? obj) where T : Component
        {
            var go = GameObjectOf(obj);
            return go != null && go.TryGetComponent<T>(out var c) ? c : null;
        }

        static Vector3 V(Vec3 v) => StrandCharacter.V(v);
        static Vec3 P(Vector3 v) => StrandCharacter.P(v);

        public void Mounts(List<object> into)
        {
            foreach (var m in StrandMount.Active)
                if (m != null) into.Add(m.gameObject);
        }

        public bool IsPresent(object obj)
        {
            var go = GameObjectOf(obj);
            return go != null && go.activeInHierarchy;
        }

        public bool IsMount(object obj) => Get<StrandMount>(obj) != null;

        public MountSettings SettingsOf(object mount) => Get<StrandMount>(mount)?.Settings ?? new MountSettings();

        public RiderSettings? RiderOf(object character)
        {
            var r = Get<StrandRider>(character);
            return r != null && r.isActiveAndEnabled ? r.Settings : null;
        }

        public bool TryGetPose(object obj, out Vec3 position, out Vec3 forward)
        {
            var go = GameObjectOf(obj);
            if (go == null)
            {
                position = Vec3.Zero;
                forward = Vec3.Forward;
                return false;
            }
            position = P(go.transform.position);
            var f = go.transform.forward;
            f.y = 0f;
            forward = f.sqrMagnitude > 1e-6f ? P(f.normalized) : Vec3.Forward;
            return true;
        }

        public bool Grounded(object mount, bool airborne) => Get<StrandMount>(mount)?.IsGrounded(airborne) ?? true;

        public MountMoveResult Move(object mount, MountStep step, double heading, bool airborne, double dt)
        {
            var m = Get<StrandMount>(mount);
            return m != null ? m.Move(step, heading, airborne, (float)dt) : default;
        }

        public void Teleport(object mount, Vec3 position, double heading) => Get<StrandMount>(mount)?.Teleport(V(position), (float)heading);

        public Vec3 SeatRoot(object mount, object rider)
        {
            var m = Get<StrandMount>(mount);
            var r = Get<StrandRider>(rider);
            if (m == null) return Vec3.Zero;
            return P(m.SeatRoot(r != null ? r.SeatedHips : new Vector3(0f, 0.65f, 0f)));
        }

        public double GroundAt(object mount, object rider, Vec3 point)
        {
            var m = Get<StrandMount>(mount);
            return m != null ? m.GroundAt(V(point), GameObjectOf(rider)?.transform) : point.Y;
        }

        public bool IsClear(object mount, object rider, Vec3 feet)
        {
            var m = Get<StrandMount>(mount);
            var r = Get<StrandRider>(rider);
            if (m == null) return false;
            float radius = r != null ? r.Tracks.radius : 0.28f;
            float height = r != null ? (float)r.Character.Movement.Height : 1.8f;
            return m.IsClear(V(feet), GameObjectOf(rider)?.transform, radius, height);
        }

        public void PlaceRider(object mount, object rider, in RiderPlacement placement)
        {
            var m = Get<StrandMount>(mount);
            var r = Get<StrandRider>(rider);
            if (m != null && r != null) m.PlaceRider(r.transform, r.SeatedHips, placement);
        }

        public void ShowPhase(object mount, object rider, RidePhase phase, MountSide side)
        {
            var m = Get<StrandMount>(mount);
            var r = Get<StrandRider>(rider);
            if (m != null && r != null) r.ShowPhase(m, phase, side);
        }

        public bool TryReadRiderInput(object rider, out RiderButtons buttons)
        {
            var r = Get<StrandRider>(rider);
            if (r != null) return r.TryReadInput(out buttons);
            buttons = default;
            return false;
        }
    }
}
