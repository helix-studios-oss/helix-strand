#nullable enable
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Modules.Camera;
using Strand.Runtime;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Freeflow
{
    /// <summary>
    /// Freeflow with the Strand Camera module: a Director's fight shot is shown while its fight is on (and a while
    /// after), and every blow shakes the camera as the fighter's Effects section says.
    /// </summary>
    public sealed class FreeflowCameraBridge : IStrandNodeProvider, IStrandHostSetup
    {
        public void AddNodes(NodeCatalog catalog) { }

        public void SetUp(Host host)
        {
            var freeflow = FreeflowService.Of(host);
            var camera = CameraService.Of(host);
            var leaving = new Dictionary<GameObject, (double At, float Blend)>();

            freeflow.FightStarted += fight =>
            {
                var d = Director(fight.Object);
                var shot = d != null ? d.Camera.fightShot : null;
                if (d == null || shot == null || !shot.activeInHierarchy) return;
                leaving.Remove(shot);
                if (camera.Current != null && ReferenceEquals(camera.Current.Object, shot)) return;
                try { camera.Change(shot, new Blend(d.Camera.blendIn, BlendCurve.EaseInOut)); }
                catch (StrandException e) { Debug.LogWarning($"Strand Freeflow: the fight shot of {d.name} is not a Strand Shot Camera ({e.Message})", d); }
            };

            freeflow.FightEnded += (fight, won) =>
            {
                var d = Director(fight.Object);
                var shot = d != null ? d.Camera.fightShot : null;
                if (d == null || shot == null) return;
                leaving[shot] = (host.Time + d.Camera.linger, d.Camera.blendOut);
            };

            var done = new List<GameObject>();
            host.Ticked += dt =>
            {
                if (leaving.Count == 0) return;
                done.Clear();
                foreach (var kv in leaving)
                    if (host.Time >= kv.Value.At) done.Add(kv.Key);
                foreach (var shot in done)
                {
                    var blend = leaving[shot].Blend;
                    leaving.Remove(shot);
                    if (shot != null && camera.Current != null && ReferenceEquals(camera.Current.Object, shot))
                        camera.Revert(new Blend(blend, BlendCurve.EaseInOut));
                }
            };

            freeflow.BlowLanded += (attacker, target, point, kind, combo) =>
            {
                var fighter = Fighter(attacker) ?? Fighter(target);
                if (fighter == null || !fighter.Effects.shakeCamera) return;
                bool heavy = kind != HitKind.Strike && kind != HitKind.Stun;
                if (heavy)
                {
                    camera.Shake(fighter.Effects.heavyShake, 0.22, 2.5, 16, 1.4);
                    if (fighter.Effects.heavyFovKick > 0) camera.Kick(0, 0, fighter.Effects.heavyFovKick, 0.3);
                }
                else camera.Shake(fighter.Effects.strikeShake, 0.1, 1.2, 14, 1.8);
            };
        }

        static StrandFreeflowDirector? Director(object obj) =>
            obj is GameObject go && go != null && go.TryGetComponent<StrandFreeflowDirector>(out var d) ? d : null;

        static StrandFreeflowFighter? Fighter(object obj) =>
            obj is GameObject go && go != null && go.TryGetComponent<StrandFreeflowFighter>(out var f) ? f : null;
    }
}
