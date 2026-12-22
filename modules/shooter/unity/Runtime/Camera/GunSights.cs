#nullable enable
using System;
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Modules.Camera;
using Strand.Runtime;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Shooter
{
    /// <summary>
    /// With the Camera module installed: while the player aims, a third or first person shot's Aim section takes the Zoom
    /// (field of view) and Distance of the sight the gun aims with, easing between sights; through a Scope sight the gun
    /// hides once the view is in. The player's lean (the gun's lean buttons) moves the view out to that side and tilts it.
    /// A gun that aims at the cursor keeps the cursor on screen.
    /// </summary>
    public sealed class GunSights : IStrandNodeProvider, IStrandHostSetup
    {
        // Meters the view moves out and degrees it tilts at full lean: third person, first person.
        const double LeanSide = 0.5, LeanRoll = 4, LeanSideFirst = 0.35, LeanRollFirst = 10;

        readonly Dictionary<ShotSettings, (double? Fov, double? Distance)> kept = new Dictionary<ShotSettings, (double?, double?)>();
        readonly List<ShotSettings> done = new List<ShotSettings>();
        readonly List<Renderer> hidden = new List<Renderer>();
        double lean;

        public void AddNodes(NodeCatalog catalog) { }

        public void SetUp(Host host)
        {
            var shooter = ShooterService.Of(host);
            var camera = CameraService.Of(host);
            host.Ticked += dt =>
            {
                StrandGun? gun = null;
                foreach (var g in StrandGun.Active)
                    if (g != null && g.PlayerControlled && g.isActiveAndEnabled) { gun = g; break; }
                GunState? state = null;
                if (gun != null) shooter.TryGetGun(gun.gameObject, out state);
                // Aiming at the cursor (top-down, side views): it must show.
                StrandMainCamera.CursorNeeded = gun != null && (gun.Aim == GunAim.Mouse || gun.Aim == GunAim.Side);
                var shot = camera.Current as ShotState;
                bool turns = shot != null && (shot.Settings.Kind == ShotKind.ThirdPerson || shot.Settings.Kind == ShotKind.FirstPerson);
                bool third = turns && shot!.Settings.Kind == ShotKind.ThirdPerson;
                var sight = state?.Sight;
                double k = 1 - Math.Exp(-Math.Max(0, dt) / 0.1);

                // The sight's zoom and distance, eased in; others' eased back and given back.
                var now = turns && sight != null && (sight.Zoom > 0 || sight.Distance >= 0) ? shot!.Settings : null;
                if (now != null && !kept.ContainsKey(now)) kept[now] = (now.AimFov, now.AimDistance);
                done.Clear();
                foreach (var pair in kept)
                {
                    var s = pair.Key;
                    var (fov, distance) = pair.Value;
                    bool mine = s == now;
                    double? fovGoal = mine && sight!.Zoom > 0 ? sight.Zoom : fov;
                    double? distanceGoal = mine && third && sight!.Distance >= 0 ? sight.Distance : distance;
                    s.AimFov = Ease(s.AimFov, fovGoal, k);
                    s.AimDistance = Ease(s.AimDistance, distanceGoal, k);
                    if (!mine && Near(s.AimFov, fov) && Near(s.AimDistance, distance))
                    {
                        s.AimFov = fov;
                        s.AimDistance = distance;
                        done.Add(s);
                    }
                }
                foreach (var s in done) kept.Remove(s);

                // Through a scope, once the view is in, the gun is out of the way.
                bool hide = gun != null && sight != null && sight.Scope && state!.Aiming && !state.Reloading && shot != null && shot.AimNow > 0.8;
                if (hide && hidden.Count == 0)
                    foreach (var r in gun!.GetComponentsInChildren<Renderer>())
                        if (r.enabled && !(r is LineRenderer)) { r.enabled = false; hidden.Add(r); }
                if (!hide && hidden.Count > 0)
                {
                    foreach (var r in hidden) if (r != null) r.enabled = true;
                    hidden.Clear();
                }

                // Leaning out.
                double goal = turns && state != null ? Math.Max(-1, Math.Min(1, state.Lean)) : 0;
                lean += (goal - lean) * (1 - Math.Exp(-Math.Max(0, dt) / 0.12));
                if (Math.Abs(lean) < 1e-3 && goal == 0) lean = 0;
                camera.Lean = lean == 0 ? (0, 0) : third ? (lean * LeanSide, -lean * LeanRoll) : (lean * LeanSideFirst, -lean * LeanRollFirst);
            };
        }

        static double? Ease(double? now, double? goal, double k)
        {
            if (goal == null) return null;
            if (now == null) return goal;
            return now + (goal - now) * k;
        }

        static bool Near(double? a, double? b) => a == null || b == null ? a == b : Math.Abs(a.Value - b.Value) < 0.05;
    }
}
