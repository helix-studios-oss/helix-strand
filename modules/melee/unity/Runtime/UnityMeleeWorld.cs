#nullable enable
using System;
using System.Collections.Generic;
using Strand.Modules.Input;
using Strand.Modules.Stats;
using UnityEngine;

namespace Strand.Modules.Melee
{
    /// <summary>
    /// Melee in Unity: Strand Melee components, physics overlaps for what an attack reaches, Rigidbody
    /// pushes, and the component's animation, weapons and simple visuals.
    /// </summary>
    public sealed class UnityMeleeWorld : IMeleeWorld
    {
        readonly Collider[] overlaps = new Collider[64];
        readonly List<MeleeTarget> found = new List<MeleeTarget>();
        readonly Dictionary<GameObject, int> seen = new Dictionary<GameObject, int>();

        static GameObject? GameObjectOf(object? obj)
        {
            if (obj is GameObject go) return go != null ? go : null;
            if (obj is Component c) return c != null ? c.gameObject : null;
            return null;
        }

        internal static StrandMelee? MeleeOf(object? obj)
        {
            var go = GameObjectOf(obj);
            return go != null && go.TryGetComponent<StrandMelee>(out var m) ? m : null;
        }

        StrandMelee Require(object obj) => MeleeOf(obj) ?? throw new InvalidOperationException("not a fighter");

        static Vector3 V(Vec3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);
        static Vec3 P(Vector3 v) => new Vec3(v.x, v.y, v.z);

        public bool IsFighter(object obj) => MeleeOf(obj) != null;

        public MeleeSettings SettingsOf(object fighter) => Require(fighter).BuildSettings();

        public IEnumerable<object> PlayerFighters
        {
            get
            {
                foreach (var m in StrandMelee.Active)
                    if (m != null && m.PlayerControlled && m.isActiveAndEnabled) yield return m.gameObject;
            }
        }

        public bool IsPresent(object obj)
        {
            var go = GameObjectOf(obj);
            return go != null && go.activeInHierarchy;
        }

        /// <summary>The middle of an object: its Character Controller's center, else its colliders' or renderers' bounds.</summary>
        static Vector3 MiddleOf(GameObject go)
        {
            if (go.TryGetComponent<CharacterController>(out var cc)) return go.transform.TransformPoint(cc.center);
            var collider = go.GetComponentInChildren<Collider>();
            if (collider != null) return collider.bounds.center;
            var renderer = go.GetComponentInChildren<Renderer>();
            return renderer != null ? renderer.bounds.center : go.transform.position;
        }

        public bool TryGetPose(object obj, out Vec3 middle, out Vec3 forward)
        {
            var go = GameObjectOf(obj);
            if (go == null) { middle = Vec3.Zero; forward = Vec3.Forward; return false; }
            middle = P(MiddleOf(go));
            forward = P(go.transform.forward);
            return true;
        }

        /// <summary>The object a collider belongs to for damage: the nearest Strand Stats, else its Rigidbody; null for the rest (floors, walls).</summary>
        static GameObject? Owner(Collider c)
        {
            var stats = c.GetComponentInParent<StrandStats>();
            if (stats != null) return stats.gameObject;
            var body = c.attachedRigidbody;
            return body != null && !body.isKinematic ? body.gameObject : null;
        }

        static Vector3 ClosestPoint(Collider c, Vector3 to)
        {
            bool exact = c is BoxCollider || c is SphereCollider || c is CapsuleCollider || (c is MeshCollider m && m.convex);
            return exact ? c.ClosestPoint(to) : c.bounds.ClosestPoint(to);
        }

        public IEnumerable<MeleeTarget> Nearby(object attacker, Vec3 center, double radius)
        {
            found.Clear();
            seen.Clear();
            var self = GameObjectOf(attacker);
            var mask = MeleeOf(attacker)?.HitLayers ?? (LayerMask)Physics.DefaultRaycastLayers;
            var c = V(center);
            int n = Physics.OverlapSphereNonAlloc(c, (float)radius + 0.5f, overlaps, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var col = overlaps[i];
                if (self != null && col.transform.IsChildOf(self.transform)) continue;
                var owner = Owner(col);
                if (owner == null || owner == self) continue;
                var point = ClosestPoint(col, c);
                if (seen.TryGetValue(owner, out int index))
                {
                    // Several colliders: keep the closest point.
                    if ((point - c).sqrMagnitude < (V(found[index].Point) - c).sqrMagnitude) found[index] = new MeleeTarget(owner, P(point));
                    continue;
                }
                seen[owner] = found.Count;
                found.Add(new MeleeTarget(owner, P(point)));
            }
            return found;
        }

        public bool TryReadInput(object fighter, out MeleeInput input)
        {
            var m = MeleeOf(fighter);
            if (m == null || !m.PlayerControlled) { input = MeleeInput.None; return false; }
            input = new MeleeInput(Held(m.AttackInput), Held(m.BlockInput), Held(m.DrawInput), Held(m.SwitchInput));
            return true;
        }

        static bool Held(string binding) => !string.IsNullOrEmpty(binding) && InputBinding.IsHeld(binding);

        public void Push(object obj, Vec3 point, Vec3 impulse)
        {
            var go = GameObjectOf(obj);
            if (go == null) return;
            var body = go.GetComponentInParent<Rigidbody>();
            if (body != null && !body.isKinematic) body.AddForceAtPosition(V(impulse), V(point), ForceMode.Impulse);
        }

        public void ShowPhase(object fighter, MeleePhase phase, int attack, double seconds, bool blocking) =>
            MeleeOf(fighter)?.Show(phase, attack, (float)seconds, blocking);

        public void ShowWeapon(object fighter, int weapon, bool inHand) => MeleeOf(fighter)?.ShowWeapon(weapon, inHand);

        public void ShowSlow(object fighter, double scale) => MeleeOf(fighter)?.ShowSlow((float)scale);
    }
}
