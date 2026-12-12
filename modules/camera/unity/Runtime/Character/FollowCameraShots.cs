#nullable enable
using System.Collections.Generic;
using Strand.Modules.Character;
using UnityEngine;
using Strand.Unity;

namespace Strand.Modules.Camera
{
    /// <summary>
    /// With the Character module installed: every Strand Follow Camera is also a Third Person shot, the main
    /// one unless a Strand Shot Camera is marked main, so scenes made before the Camera module keep working
    /// with a Strand Main Camera. The Follow Camera keeps reading its own orbit input; the camera copies its
    /// angles every frame. Shot targets set to Player find the character the player controls.
    /// </summary>
    sealed class FollowCameraShots : IStrandShotSource
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            UnityCameraWorld.AddSource(new FollowCameraShots());
            StrandPlayer.Resolver = Player;
        }

        static GameObject? Player()
        {
            foreach (var c in StrandCharacter.Active)
                if (c != null && c.PlayerControlled) return c.gameObject;
            return null;
        }

        StrandFollowCamera[] found = new StrandFollowCamera[0];
        float nextSearch;

        public void Collect(List<GameObject> shots)
        {
            if (Time.unscaledTime >= nextSearch || nextSearch - Time.unscaledTime > 1f)
            {
#if UNITY_6000_7_OR_NEWER
                found = Object.FindObjectsByType<StrandFollowCamera>();
#elif UNITY_2022_2_OR_NEWER
                found = Object.FindObjectsByType<StrandFollowCamera>(FindObjectsSortMode.None);
#else
                found = Object.FindObjectsOfType<StrandFollowCamera>();
#endif
                nextSearch = Time.unscaledTime + 0.5f;
            }
            foreach (var f in found)
                if (f != null && f.isActiveAndEnabled) shots.Add(f.gameObject);
        }

        public ShotSettings? Describe(GameObject obj)
        {
            if (!obj.TryGetComponent<StrandFollowCamera>(out var f)) return null;
            return new ShotSettings
            {
                Kind = ShotKind.ThirdPerson,
                IsMain = true,
                Follow = Target(f),
                Distance = f.Distance,
                Yaw = f.Yaw,
                Pitch = f.Pitch,
                MinPitch = -10,
                MaxPitch = 85,
                UseInput = false,
                UseZoomInput = false,
                MatchView = false,
                Damping = 0.08,
            };
        }

        public void Sync(GameObject obj, CameraService service)
        {
            if (!obj.TryGetComponent<StrandFollowCamera>(out var f) || !service.TryGetShot(obj, out var shot)) return;
            shot.Settings.Follow = Target(f);
            shot.Settings.Distance = f.Distance;
            service.Orbit(obj, f.Yaw, f.Pitch, false);
        }

        static object? Target(StrandFollowCamera f) => f.Target != null ? f.Target.gameObject : Player();
    }
}
