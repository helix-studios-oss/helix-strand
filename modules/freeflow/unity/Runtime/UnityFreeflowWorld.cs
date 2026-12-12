#nullable enable
using System.Collections.Generic;
using Strand.Modules.Character;
using UnityEngine;

namespace Strand.Modules.Freeflow
{
    /// <summary>
    /// Freeflow in Unity: Strand Freeflow Fighters (on Strand Characters), Strand Freeflow Enemies and Strand Freeflow
    /// Directors; glides stop at walls (sphere casts), enemies walk with their Character Controllers, and every
    /// move plays on the Animator layer that has its state.
    /// </summary>
    public sealed class UnityFreeflowWorld : IFreeflowWorld
    {
        readonly RaycastHit[] hits = new RaycastHit[32];

        static GameObject? GameObjectOf(object? obj) => UnityCharacterWorld.GameObjectOf(obj);

        static T? Get<T>(object? obj) where T : Component
        {
            var go = GameObjectOf(obj);
            return go != null && go.TryGetComponent<T>(out var c) ? c : null;
        }

        static Vector3 V(Vec3 v) => StrandCharacter.V(v);
        static Vec3 P(Vector3 v) => StrandCharacter.P(v);

        public bool IsPresent(object obj)
        {
            var go = GameObjectOf(obj);
            return go != null && go.activeInHierarchy;
        }

        public bool IsFighter(object obj) => Get<StrandFreeflowFighter>(obj) != null;
        public bool IsEnemy(object obj) => Get<StrandFreeflowEnemy>(obj) != null;
        public bool IsFight(object obj) => Get<StrandFreeflowDirector>(obj) != null;

        public FreeflowSettings SettingsOf(object fighter) =>
            Get<StrandFreeflowFighter>(fighter)?.BuildSettings() ?? new FreeflowSettings();

        public FreeflowEnemySettings EnemySettingsOf(object enemy) =>
            Get<StrandFreeflowEnemy>(enemy)?.BuildSettings() ?? new FreeflowEnemySettings();

        public FreeflowFightSettings FightSettingsOf(object fight) =>
            Get<StrandFreeflowDirector>(fight)?.BuildSettings() ?? new FreeflowFightSettings();

        public void Fights(List<object> into)
        {
            foreach (var d in StrandFreeflowDirector.Active)
                if (d != null) into.Add(d.gameObject);
        }

        public void EnemiesOf(object fight, List<object> into)
        {
            var d = Get<StrandFreeflowDirector>(fight);
            if (d == null) return;
            foreach (var e in d.Enemies)
                if (e != null) into.Add(e.gameObject);
        }

        public object? FighterOf(object fight)
        {
            var f = Get<StrandFreeflowDirector>(fight)?.Fighter;
            return f != null ? f.gameObject : null;
        }

        public bool TryReadInput(object fighter, out FreeflowInput input)
        {
            var f = Get<StrandFreeflowFighter>(fighter);
            if (f != null) return f.TryReadInput(out input);
            input = default;
            return false;
        }

        public bool TryGetPose(object obj, out Vec3 position, out Vec3 forward)
        {
            var go = GameObjectOf(obj);
            if (go == null) { position = Vec3.Zero; forward = Vec3.Forward; return false; }
            position = P(go.transform.position);
            forward = P(go.transform.forward);
            return true;
        }

        public Vec3 BodyOf(object enemy)
        {
            var e = Get<StrandFreeflowEnemy>(enemy);
            if (e != null) return P(e.Body());
            var go = GameObjectOf(enemy);
            return go != null ? P(go.transform.position) : Vec3.Zero;
        }

        public void Place(object obj, Vec3 position)
        {
            var go = GameObjectOf(obj);
            if (go == null) return;
            if (go.TryGetComponent<StrandCharacter>(out var c))
            {
                c.Driver.Teleport(c, V(position), go.transform.rotation);
                return;
            }
            if (go.TryGetComponent<StrandFreeflowEnemy>(out var e))
            {
                e.Place(V(position));
                return;
            }
            go.transform.position = V(position);
        }

        public void Move(object enemy, Vec3 delta, double dt)
        {
            var e = Get<StrandFreeflowEnemy>(enemy);
            if (e != null) e.Walk(V(delta), (float)dt);
            else
            {
                var go = GameObjectOf(enemy);
                if (go != null) go.transform.position += V(delta);
            }
        }

        public void Face(object obj, Vec3 forward)
        {
            var go = GameObjectOf(obj);
            var d = V(forward.Flat);
            if (go != null && d.sqrMagnitude > 1e-6f) go.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
        }

        public Vec3 ClampGlide(object fighter, Vec3 from, Vec3 to)
        {
            var go = GameObjectOf(fighter);
            if (go == null) return to;
            var f = go.GetComponent<StrandFreeflowFighter>();
            var mask = f != null ? f.GlideBlockers : (LayerMask)Physics.DefaultRaycastLayers;
            var a = V(from);
            var b = V(to);
            var flat = b - a;
            flat.y = 0f;
            float length = flat.magnitude;
            if (length < 1e-4f) return to;
            const float radius = 0.25f;
            var dir = flat / length;
            var origin = a + Vector3.up * 0.9f;
            int n = Physics.SphereCastNonAlloc(origin, radius, dir, hits, length, mask, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                var col = h.collider;
                if (col == null || col.transform.IsChildOf(go.transform)) continue;
                // Bodies never stop a glide: enemies, other characters and things that move.
                if (col is CharacterController || col.GetComponentInParent<StrandFreeflowEnemy>() != null) continue;
                if (col.attachedRigidbody != null && !col.attachedRigidbody.isKinematic) continue;
                if (h.distance <= 0f && h.point == Vector3.zero) continue; // started inside it
                if (h.distance < nearest) nearest = h.distance;
            }
            if (nearest == float.MaxValue) return to;
            float t = Mathf.Max(0f, nearest - 0.05f) / length;
            return P(Vector3.Lerp(a, b, t));
        }

        public void Play(object obj, string state, double from, double speed, double fade)
        {
            var go = GameObjectOf(obj);
            if (go == null) return;
            if (go.TryGetComponent<StrandFreeflowFighter>(out var f)) f.Play(state, (float)from, (float)speed, (float)fade);
            else if (go.TryGetComponent<StrandFreeflowEnemy>(out var e)) e.Play(state, (float)from, (float)speed, (float)fade);
        }

        public void ShowMove(object enemy, double x, double y) =>
            Get<StrandFreeflowEnemy>(enemy)?.ShowMove((float)x, (float)y, Time.deltaTime);

        public void ShowTelegraph(object enemy, bool on, bool counterable) =>
            Get<StrandFreeflowEnemy>(enemy)?.ShowTelegraph(on, counterable);

        public void ShowTimeScale(object obj, double scale) =>
            Get<StrandFreeflowEnemy>(obj)?.ShowTimeScale((float)scale);

        public void ShowHit(object attacker, object target, Vec3 point, HitKind kind, int combo)
        {
            var a = GameObjectOf(attacker);
            var t = GameObjectOf(target);
            if (a == null || t == null) return;
            var p = V(point);
            if (a.TryGetComponent<StrandFreeflowFighter>(out var f)) f.ShowHit(p, kind);
        }

        public void Ghost(object enemy, object fighter, bool on)
        {
            var e = GameObjectOf(enemy);
            var f = GameObjectOf(fighter);
            if (e == null || f == null) return;
            var mine = f.GetComponentsInChildren<Collider>();
            foreach (var c in e.GetComponentsInChildren<Collider>())
            {
                if (c == null) continue;
                foreach (var m in mine)
                    if (m != null) Physics.IgnoreCollision(c, m, on);
            }
        }
    }
}
