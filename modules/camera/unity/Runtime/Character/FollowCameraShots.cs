#nullable enable
using System.Collections.Generic;
using Strand.Modules.Character;
using UnityEngine;

namespace Strand.Modules.Camera
{
    /// <summary>
    /// With the Character module installed, every Strand Follow Camera is also an Orbit shot of priority 0
    /// that is live from the start: scenes made before the Camera module keep working with a Strand Camera
    /// Brain, and any shot with a higher priority takes over. The Follow Camera keeps reading its own orbit
    /// input; the brain copies its angles every frame.
    /// </summary>
    sealed class FollowCameraShots : IStrandShotSource
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register() => UnityCameraWorld.AddSource(new FollowCameraShots());

        StrandFollowCamera[] found = new StrandFollowCamera[0];
        float nextSearch;

        public void Collect(List<GameObject> shots)
        {
            if (Time.unscaledTime >= nextSearch || nextSearch - Time.unscaledTime > 1f)
            {
#if UNITY_2022_2_OR_NEWER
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
                Kind = ShotKind.Orbit,
                Priority = 0,
                StartLive = true,
                Follow = Target(f),
                Distance = f.Distance,
                Yaw = f.Yaw,
                Pitch = f.Pitch,
                MinPitch = -10,
                MaxPitch = 85,
                UseInput = false,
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

        static object? Target(StrandFollowCamera f)
        {
            if (f.Target != null) return f.Target.gameObject;
            foreach (var c in StrandCharacter.Active)
                if (c != null && c.PlayerControlled) return c.gameObject;
            return null;
        }
    }
}
