#nullable enable
using System.Collections.Generic;
using Strand.Modules.Behavior;
using Strand.Modules.Character;
using UnityEngine;

namespace Strand.Modules.Perception
{
    /// <summary>
    /// The Perception module's world in Unity. Positions and tags come from the Behavior module's world; sight
    /// lines and sounds are physics rays (trigger colliders and Ignore Raycast do not count) that Strand
    /// Obstruction lets partly through; light comes from every enabled Light (range, spot cone and walls, weighed
    /// by Strand Luminance); din from Strand Din; visibility and footsteps from Strand Character, Strand Stealth
    /// and Strand Camouflage.
    /// </summary>
    public sealed class UnityPerceptionWorld : IPerceptionWorld
    {
        const float WallSound = 0.35f;
        const float Refresh = 1f;

        readonly UnityBehaviorWorld places = new UnityBehaviorWorld();
        readonly RaycastHit[] hits = new RaycastHit[16];
        Light[] lights = System.Array.Empty<Light>();
        StrandDin[] dins = System.Array.Empty<StrandDin>();
        StrandCamouflage[] camouflages = System.Array.Empty<StrandCamouflage>();
        float refreshedAt = float.NegativeInfinity;
        readonly PerceiverSettings defaults = new PerceiverSettings();

        public bool Exists(object obj) => places.Exists(obj);
        public bool IsPresent(object obj) => places.IsPresent(obj);
        public bool TryGetPosition(object obj, out Point3 position) => places.TryGetPosition(obj, out position);
        public Point3 Forward(object obj) => places.Forward(obj);
        public Point3 AimPoint(object obj) => places.AimPoint(obj);
        public IEnumerable<object> Tagged(string tag) => places.Tagged(tag);

        public bool HasTag(object obj, string tag)
        {
            var go = UnityBehaviorWorld.GameObjectOf(obj);
            return go != null && !string.IsNullOrEmpty(tag) && go.tag == tag;
        }

        public PerceiverSettings SettingsOf(object perceiver)
        {
            var go = UnityBehaviorWorld.GameObjectOf(perceiver);
            return go != null && go.TryGetComponent<StrandPerception>(out var p) ? p.Settings : defaults;
        }

        public double SightThrough(object viewer, Point3 eyes, object target)
        {
            var from = UnityBehaviorWorld.V(eyes);
            var to = UnityBehaviorWorld.V(AimPoint(target));
            return Through(from, to, UnityBehaviorWorld.GameObjectOf(viewer), UnityBehaviorWorld.GameObjectOf(target), sight: true);
        }

        public double SoundThrough(object? source, Point3 from, object listener, Point3 to) =>
            Through(UnityBehaviorWorld.V(from), UnityBehaviorWorld.V(to), UnityBehaviorWorld.GameObjectOf(source), UnityBehaviorWorld.GameObjectOf(listener), sight: false);

        float Through(Vector3 from, Vector3 to, GameObject? a, GameObject? b, bool sight)
        {
            var direction = to - from;
            float distance = direction.magnitude;
            if (distance < 0.001f) return 1f;
            int count = Physics.RaycastNonAlloc(from, direction / distance, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float through = 1f;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i].collider.transform;
                if (a != null && hit.IsChildOf(a.transform)) continue;
                if (b != null && hit.IsChildOf(b.transform)) continue;
                var obstruction = hits[i].collider.GetComponentInParent<StrandObstruction>();
                through *= obstruction != null ? (sight ? obstruction.Sight : obstruction.Sound) : sight ? 0f : WallSound;
                if (through <= 0.001f) return 0f;
            }
            return through;
        }

        public double LightAt(Point3 at, object? ignore)
        {
            Refill();
            var point = UnityBehaviorWorld.V(at);
            var skip = UnityBehaviorWorld.GameObjectOf(ignore);
            float total = 0f;
            foreach (var light in lights)
            {
                if (light == null || !light.isActiveAndEnabled || light.intensity <= 0f) continue;
                float weight = light.TryGetComponent<StrandLuminance>(out var l) ? l.Weight : 1f;
                if (weight <= 0f) continue;
                float strength = light.intensity * light.color.grayscale * weight;
                var t = light.transform;
                if (light.type == LightType.Directional)
                {
                    if (Through(point - t.forward * 200f, point, skip, light.gameObject, sight: true) <= 0f) continue;
                    total += strength;
                    continue;
                }
                if (light.type != LightType.Point && light.type != LightType.Spot) continue;
                var to = point - t.position;
                float d = to.magnitude;
                if (d >= light.range) continue;
                float falloff = 1f - d / light.range;
                falloff *= falloff;
                if (light.type == LightType.Spot)
                {
                    float angle = Vector3.Angle(t.forward, to);
                    float outer = light.spotAngle / 2f;
                    float inner = Mathf.Min(light.innerSpotAngle / 2f, outer - 0.5f);
                    if (angle >= outer) continue;
                    falloff *= Mathf.Clamp01((outer - angle) / Mathf.Max(0.5f, outer - inner));
                }
                if (Through(t.position, point, skip, light.gameObject, sight: true) <= 0f) continue;
                total += strength * falloff * 0.5f;
            }
            return Mathf.Clamp01(total);
        }

        public double DinAt(Point3 at)
        {
            Refill();
            var point = UnityBehaviorWorld.V(at);
            float din = 0f;
            foreach (var d in dins)
                if (d != null) din = Mathf.Max(din, d.At(point));
            return din;
        }

        public double VisibilityOf(object target)
        {
            var go = UnityBehaviorWorld.GameObjectOf(target);
            if (go == null) return 0;
            float visibility = 1f;
            if (go.TryGetComponent<StrandStealth>(out var stealth)) visibility *= stealth.Visibility;
            bool crouched = false;
            if (go.TryGetComponent<StrandCharacter>(out var character) && character.State is CharacterState state)
            {
                crouched = state.Crouching;
                if (crouched) visibility *= 0.5f;
                if (!state.IsMoving) visibility *= 0.7f;
                else if (state.Sprinting) visibility *= 1.25f;
            }
            Refill();
            var point = go.transform.position + Vector3.up * 0.5f;
            foreach (var c in camouflages)
                if (c != null && c.isActiveAndEnabled && (!c.CrouchedOnly || crouched) && c.Contains(point)) visibility *= c.Visibility;
            return visibility;
        }

        public double StepNoise(object target)
        {
            var go = UnityBehaviorWorld.GameObjectOf(target);
            if (go == null || !go.TryGetComponent<StrandCharacter>(out var character) || !(character.State is CharacterState state)) return 0;
            if (!state.Grounded || !state.IsMoving) return 0;
            float meters = state.Crouching ? 1.5f : state.Sprinting ? 12f : state.HorizontalSpeed > 3.5 ? 8f : 4f;
            if (go.TryGetComponent<StrandStealth>(out var stealth)) meters *= stealth.Loudness;
            return meters;
        }

        public ScentSettings? ScentOf(object target)
        {
            var go = UnityBehaviorWorld.GameObjectOf(target);
            return go != null && go.TryGetComponent<StrandStealth>(out var s) && s.Scent ? new ScentSettings(s.ScentEvery, s.ScentLasts) : (ScentSettings?)null;
        }

        /// <summary>Finds the scene's lights, din and camouflage again, once a second.</summary>
        void Refill()
        {
            float now = Time.realtimeSinceStartup;
            if (now - refreshedAt < Refresh) return;
            refreshedAt = now;
            lights = All<Light>();
            dins = All<StrandDin>();
            camouflages = All<StrandCamouflage>();
        }

        static T[] All<T>() where T : Object =>
#if UNITY_6000_7_OR_NEWER
            Object.FindObjectsByType<T>();
#else
            Object.FindObjectsByType<T>(FindObjectsSortMode.None);
#endif
    }
}
