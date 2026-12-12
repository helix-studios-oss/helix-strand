#nullable enable
using System.Collections.Generic;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Freeflow
{
    /// <summary>
    /// Holds a freeflow fight: the fighter, the enemies (its children, or a list), when the fight starts and how the
    /// enemies take turns to attack. With the Strand Camera module it shows a fight shot while the fight is on.
    /// When the fight starts and ends, When the fight starts / ends fire on this object's Events.
    /// </summary>
    [AddComponentMenu("Strand/Freeflow Director")]
    [Icon("Packages/com.helixstudios.strand.freeflow/Editor/StrandIcons/strand-freeflow-director.png")]
    [DisallowMultipleComponent]
    public sealed class StrandFreeflowDirector : MonoBehaviour
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandFreeflowDirector> active = new List<StrandFreeflowDirector>();

        public static IReadOnlyList<StrandFreeflowDirector> Active => active;

        [SerializeField] FreeflowFightSection fight = new FreeflowFightSection();
        [SerializeField] FreeflowTurnsSection turns = new FreeflowTurnsSection();
        [SerializeField] FreeflowCameraSection cameraShot = new FreeflowCameraSection();

        public FreeflowFightSection Fight => fight;
        public FreeflowTurnsSection Turns => turns;
        public FreeflowCameraSection Camera => cameraShot;

        readonly List<StrandFreeflowEnemy> found = new List<StrandFreeflowEnemy>();

        /// <summary>The module's view of this fight (phase, enemies left), or null before Strand starts.</summary>
        public FreeflowFight? State
        {
            get
            {
                var host = StrandRunner.Host;
                return host != null ? FreeflowService.Of(host).Fight(gameObject) : null;
            }
        }

        void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
            if (Application.isPlaying) StrandRunner.EnsureHost();
        }

        void OnDisable() => active.Remove(this);

        public FreeflowFightSettings BuildSettings() => new FreeflowFightSettings
        {
            StartRadius = fight.startRadius,
            FirstDelay = turns.firstDelay,
            MinDelay = turns.minDelay,
            MaxDelay = Mathf.Max(turns.minDelay, turns.maxDelay),
            DoubleChance = turns.doubleChance,
            MaxAttackers = Mathf.Max(1, turns.maxAttackers),
        };

        /// <summary>The enemies: the list, or every Strand Freeflow Enemy under this object.</summary>
        public IReadOnlyList<StrandFreeflowEnemy> Enemies
        {
            get
            {
                found.Clear();
                if (fight.enemies.Count > 0)
                {
                    foreach (var e in fight.enemies)
                        if (e != null && !found.Contains(e)) found.Add(e);
                }
                else GetComponentsInChildren(true, found);
                return found;
            }
        }

        /// <summary>The fighter: the one set, else the player's.</summary>
        public StrandFreeflowFighter? Fighter
        {
            get
            {
                if (fight.fighter != null) return fight.fighter;
                foreach (var f in StrandFreeflowFighter.Active)
                    if (f != null && f.isActiveAndEnabled && f.Character.PlayerControlled) return f;
                return null;
            }
        }

        void OnDrawGizmosSelected()
        {
            if (fight.startRadius <= 0f) return;
            Gizmos.color = new Color(0.98f, 0.45f, 0.25f, 0.6f);
            foreach (var e in Enemies)
                if (e != null) Gizmos.DrawWireSphere(e.transform.position, fight.startRadius);
        }
    }
}
