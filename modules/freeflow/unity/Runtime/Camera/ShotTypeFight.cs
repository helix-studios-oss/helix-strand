#nullable enable
using System;
using Strand.Modules.Camera;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Freeflow
{
    /// <summary>The framing of a fight: how far the camera pulls back as the enemies spread out.</summary>
    [Serializable]
    [StrandSection(Icon = "swords", Title = "Fight")]
    public sealed class FightFramingSystem
    {
        [Tooltip("The fighter it orbits around.")]
        public StrandTarget target = new StrandTarget(StrandTarget.Mode.Player);

        [Tooltip("Meters from the pivot with the enemies close together, and with them spread out.")]
        [Min(0.5f)] public float baseDistance = 5.2f;
        [Min(0.5f)] public float maxDistance = 8.5f;

        [Tooltip("Spread (meters from the fighter to the farthest enemy) where the camera starts pulling back, and where it is all the way back.")]
        [Min(0f)] public float spreadNear = 3f;
        [Min(0f)] public float spreadFar = 10f;

        [Tooltip("Enemies farther than this from the fighter are left out of the framing.")]
        [Min(0f)] public float groupRadius = 12f;

        [Tooltip("How quickly the distance follows the spread (higher: sooner).")]
        [Min(0.1f)] public float zoomSharpness = 3f;

        [Tooltip("The pivot is this high above the fighter's feet.")]
        public float pivotHeight = 1.45f;

        [Tooltip("Seconds to catch up with the fighter. 0 follows at once.")]
        [Min(0f)] public float damping = 0.1f;

        [Range(-89f, 89f)] public float pitch = 20f;
        [Range(-89f, 89f)] public float minPitch = -5f;
        [Range(-89f, 89f)] public float maxPitch = 60f;

        [Tooltip("When the camera changes to this shot, start facing where the camera faces.")]
        public bool matchView = true;

        [NonSerialized] float current = -1f;

        public void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            if (full) s.Follow = target.Resolve(self);
            else if (target.Kind == StrandTarget.Mode.Player && (s.Follow == null || (s.Follow is UnityEngine.Object o && o == null))) s.Follow = target.Resolve(self);
            float want = Mathf.Lerp(baseDistance, Mathf.Max(baseDistance, maxDistance), Mathf.InverseLerp(spreadNear, Mathf.Max(spreadNear + 0.01f, spreadFar), Spread(s.Follow as GameObject)));
            if (full || current < 0f) current = want;
            else current = Mathf.Lerp(current, want, 1f - Mathf.Exp(-zoomSharpness * Time.deltaTime));
            s.Distance = current;
            if (!full) return;
            s.LookHeight = pivotHeight;
            s.Damping = damping;
            s.Pitch = pitch;
            s.MinPitch = Mathf.Min(minPitch, maxPitch);
            s.MaxPitch = Mathf.Max(minPitch, maxPitch);
            s.MatchView = matchView;
        }

        /// <summary>Meters from the fighter to the farthest standing enemy of its fight (0 out of fights).</summary>
        float Spread(GameObject? fighter)
        {
            var host = StrandRunner.Host;
            if (fighter == null || host == null) return 0f;
            float spread = 0f;
            var at = fighter.transform.position;
            foreach (var fight in FreeflowService.Of(host).Fights)
            {
                if (fight.Phase != FightPhase.Fighting || !ReferenceEquals(fight.Fighter?.Object, fighter)) continue;
                foreach (var e in fight.Enemies)
                {
                    if (!e.IsAlive || !(e.Object is GameObject go) || go == null) continue;
                    var d = go.transform.position - at;
                    d.y = 0f;
                    float m = d.magnitude;
                    if (m <= groupRadius && m > spread) spread = m;
                }
            }
            return spread;
        }
    }

    [Serializable]
    [StrandType("Fight", Icon = "swords", Order = 20,
        Description = "Freeflow: orbits around the fighter like Third Person and pulls back as the enemies of its fight spread out.")]
    public sealed class ShotTypeFight : ShotType
    {
        public FightFramingSystem fight = new FightFramingSystem();
        public PlayerLook look = new PlayerLook { mouse = PlayerLook.MouseMode.Always };

        public override ShotKind Kind => ShotKind.ThirdPerson;

        public override bool AvoidsWalls => true;

        public override void WriteTo(ShotSettings s, GameObject self, bool full)
        {
            fight.WriteTo(s, self, full);
            look.WriteTo(s, self, full);
        }

        public override LookInput ReadLook()
        {
            var v = look.Read();
            return new LookInput(v.x, v.y, 0);
        }
    }
}
