#nullable enable
using Strand.Catalog;
using Strand.Modules.Camera;
using Strand.Runtime;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Shooter
{
    /// <summary>
    /// With the Camera module installed: each shot of a player gun kicks the Strand Main Camera up (Recoil) and to a
    /// random side (Recoil Side), easing back in Recoil Recover seconds, except the gun's Climb, which stays (the view
    /// climbs while it keeps firing). A third person shot's Aim section closes in for a moment with each shot, as if the
    /// aim button were held. And a blast shakes it, more the nearer it goes off.
    /// </summary>
    public sealed class GunRecoil : IStrandNodeProvider, IStrandHostSetup
    {
        // Seconds a shot holds the third person camera in its aim (a fire mode, as long as the TPS kit's).
        const float AimAfterShot = 1.5f;

        public void AddNodes(NodeCatalog catalog) { }

        public void SetUp(Host host)
        {
            var shooter = ShooterService.Of(host);
            shooter.Fired += gun =>
            {
                var s = gun.Settings;
                if (!(gun.Object is GameObject go) || go == null || !go.TryGetComponent<StrandGun>(out var g) || !g.PlayerControlled) return;
                AimSystem.Hold(AimAfterShot);
                if (s.Recoil <= 0 && s.RecoilSide <= 0) return;
                var camera = CameraService.Of(host);
                double side = Random.Range(-1f, 1f) * s.RecoilSide, climb = g.Climb;
                camera.Kick(s.Recoil * (1 - climb), side * (1 - climb), 0, s.RecoilRecover);
                // The part that stays turns the shot itself (a negative pitch looks up).
                if (climb > 0 && camera.Current is ShotState shot && (shot.Settings.Kind == ShotKind.ThirdPerson || shot.Settings.Kind == ShotKind.FirstPerson))
                    camera.Orbit(shot.Object, side * climb, -s.Recoil * climb, true);
            };
            shooter.Landed += (gun, hit) =>
            {
                var view = UnityEngine.Camera.main;
                if (gun.Settings.BlastRadius <= 0 || view == null) return;
                // Felt up to six times its radius away.
                var at = new Vector3((float)hit.Point.X, (float)hit.Point.Y, (float)hit.Point.Z);
                double near = 1 - Vector3.Distance(view.transform.position, at) / (gun.Settings.BlastRadius * 6);
                if (near > 0) CameraService.Of(host).Shake(near, 0.3, 3, 14, 1.2);
            };
        }
    }
}
