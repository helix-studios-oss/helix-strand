#nullable enable
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Modules.Melee;
using Strand.Runtime;
using Strand.Unity;
using UnityEngine;
using StrikeVec = Strand.Modules.Melee.Vec3;

namespace Strand.Modules.Destruction
{
    /// <summary>
    /// With the Melee module installed: a blade takes off the limb it goes through (the module follows its path through
    /// the swing) and cuts the objects it breaks in two along the swing; fists wound the limbs nearest the strike. Static
    /// Strand Destructibles can be hit too.
    /// </summary>
    public sealed class DestructionFromMelee : IStrandNodeProvider, IStrandHostSetup
    {
        /// <summary>A blade's path through one swing: points along it every frame, and its axis and tip each frame.</summary>
        sealed class Swing
        {
            public int Number;
            public readonly List<Vector3> Points = new List<Vector3>();
            public readonly List<Vector3> Tips = new List<Vector3>();
            public readonly List<Vector3> Axes = new List<Vector3>();
        }

        // Points taken along the blade each frame.
        const int Samples = 6;
        // A strike's cut waits for the blade to go through (at most this long).
        const double Through = 0.3;

        readonly Dictionary<StrandMelee, Swing> swings = new Dictionary<StrandMelee, Swing>();
        readonly Dictionary<Transform, (Vector3 A, Vector3 B)> blades = new Dictionary<Transform, (Vector3, Vector3)>();
        readonly List<(MeleeStrike Strike, Swing Swing, double Until)> pending = new List<(MeleeStrike, Swing, double)>();

        public void AddNodes(NodeCatalog catalog) { }

        public void SetUp(Host host)
        {
            if (!UnityMeleeWorld.Targets.Contains(Destructible)) UnityMeleeWorld.Targets.Add(Destructible);
            var destruction = DestructionService.Of(host);
            var melee = MeleeService.Of(host);
            melee.Struck += strike =>
            {
                var swing = strike.Attacker is GameObject a && a.TryGetComponent<StrandMelee>(out var m) && swings.TryGetValue(m, out var s) && s.Tips.Count > 0 ? s : null;
                if (swing != null && destruction.Body(strike.Target) != null)
                {
                    pending.Add((strike, swing, host.Time + Through));
                    return;
                }
                destruction.Hit(strike.Target, V(strike.Point), V(strike.Direction), strike.Damage, strike.Force, true, strike.Attacker,
                    swing != null && Plane(swing) is Vector3 n ? UnityDestructionWorld.P(n) : (Vec3?)null);
            };
            host.Ticked += _ =>
            {
                Follow(melee);
                for (int i = pending.Count - 1; i >= 0; i--)
                {
                    var (strike, swing, until) = pending[i];
                    if (host.Time < until && Cutting(melee, strike.Attacker, swing)) continue;
                    pending.RemoveAt(i);
                    Cut(destruction, strike, swing);
                }
            };
        }

        /// <summary>Still in the part of the swing where the blade cuts (and a moment after).</summary>
        static bool Cutting(MeleeService melee, object attacker, Swing swing) =>
            melee.TryGetFighter(attacker, out var f) && f.Swings == swing.Number && Cutting(f);

        static bool Cutting(FighterState f) =>
            f.Phase == MeleePhase.Windup || f.Phase == MeleePhase.Active || (f.Phase == MeleePhase.Recovery && f.Clock - f.PhaseStart < 0.1);

        /// <summary>Every frame: where the blade of each swinging fighter is.</summary>
        void Follow(MeleeService melee)
        {
            foreach (var m in StrandMelee.Active)
            {
                if (m == null || !melee.TryGetFighter(m.gameObject, out var f) || !Cutting(f) || !f.InHand) continue;
                // A new swing: a new path (a strike still waiting keeps the old one).
                if (!swings.TryGetValue(m, out var swing) || swing.Number != f.Swings) swings[m] = swing = new Swing { Number = f.Swings };
                var model = f.Weapon >= 0 && f.Weapon < m.Weapons.weapons.Count ? m.Weapons.weapons[f.Weapon]?.model : null;
                if (model == null || !model.gameObject.activeInHierarchy) continue;
                var (a, b) = Blade(model);
                var wa = model.TransformPoint(a);
                var wb = model.TransformPoint(b);
                // The tip is the end away from the hand.
                var hand = model.parent != null ? model.parent.position : m.transform.position;
                if ((wa - hand).sqrMagnitude > (wb - hand).sqrMagnitude) (wa, wb) = (wb, wa);
                for (int k = 0; k < Samples; k++) swing.Points.Add(Vector3.Lerp(wa, wb, k / (Samples - 1f)));
                swing.Tips.Add(wb);
                swing.Axes.Add((wb - wa).normalized);
            }
        }

        /// <summary>The blade of a weapon model, in its own space: its longest side, end to end.</summary>
        (Vector3 A, Vector3 B) Blade(Transform model)
        {
            if (blades.TryGetValue(model, out var known)) return known;
            var bounds = new Bounds();
            bool any = false;
            foreach (var f in model.GetComponentsInChildren<MeshFilter>())
            {
                if (f.sharedMesh == null) continue;
                var b = f.sharedMesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                    var p = model.InverseTransformPoint(f.transform.TransformPoint(corner));
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                    else bounds.Encapsulate(p);
                }
            }
            var size = bounds.size;
            var axis = size.x >= size.y && size.x >= size.z ? new Vector3(size.x / 2f, 0, 0) : size.y >= size.z ? new Vector3(0, size.y / 2f, 0) : new Vector3(0, 0, size.z / 2f);
            var blade = (bounds.center - axis, bounds.center + axis);
            blades[model] = blade;
            return blade;
        }

        /// <summary>The plane the blade swept as it struck: along the blade and its motion (null: not moving).</summary>
        static Vector3? Plane(Swing swing)
        {
            int n = swing.Tips.Count;
            if (n < 2) return null;
            var normal = Vector3.Cross(swing.Axes[n - 1], swing.Tips[n - 1] - swing.Tips[n - 2]);
            return normal.sqrMagnitude > 1e-10f ? normal.normalized : (Vector3?)null;
        }

        /// <summary>The limb the blade went through takes the strike, and flies off along the swing if it comes off.</summary>
        static void Cut(DestructionService destruction, MeleeStrike strike, Swing swing)
        {
            var body = (strike.Target as GameObject)?.GetComponentInParent<StrandDismember>();
            var state = destruction.Body(strike.Target);
            Limb? limb = null;
            int at = -1;
            if (body != null && state != null && body.Cutter is LimbCutter cutter)
                limb = cutter.Nearest(swing.Points, body.Rules().Allowed & ~state.Severed, out at);
            if (limb is not Limb l || at < 0)
            {
                destruction.Hit(strike.Target, V(strike.Point), V(strike.Direction), strike.Damage, strike.Force, true, strike.Attacker);
                return;
            }
            int frame = at / Samples;
            var motion = frame > 0 ? swing.Tips[frame] - swing.Tips[frame - 1] : frame + 1 < swing.Tips.Count ? swing.Tips[frame + 1] - swing.Tips[frame] : Vector3.zero;
            var direction = motion.sqrMagnitude > 1e-8f ? motion.normalized : new Vector3((float)strike.Direction.X, (float)strike.Direction.Y, (float)strike.Direction.Z);
            destruction.Wound(strike.Target, l, UnityDestructionWorld.P(direction), strike.Damage, strike.Force, strike.Attacker);
        }

        static GameObject? Destructible(Collider c)
        {
            var d = c.GetComponentInParent<StrandDestructible>();
            return d != null && d.isActiveAndEnabled ? d.gameObject : null;
        }

        static Vec3 V(StrikeVec v) => new Vec3(v.X, v.Y, v.Z);
    }
}
