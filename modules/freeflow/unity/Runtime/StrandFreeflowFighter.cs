#nullable enable
using System.Collections.Generic;
using Strand.Modules.Character;
using Strand.Modules.Input;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Freeflow
{
    /// <summary>
    /// Makes a Strand Character a freeflow fighter: each strike glides to the enemy the player points at and lands
    /// on its clip's impact frame; counters answer attacks with their warning on, evades hop away or vault over an
    /// enemy (a perfect one slows the enemies down), stuns daze a group, and a full combo readies a takedown.
    /// Set up in sections: Reach &amp; Glide, Combo, Counter &amp; Stun, Evade, Perfect Dodge, Damage, Moves, Animation,
    /// Player and Effects. A Strand Freeflow Director in the scene holds the fight.
    /// </summary>
    [AddComponentMenu("Strand/Freeflow Fighter")]
    [Icon("Packages/com.helixstudios.strand.freeflow/Editor/StrandIcons/strand-freeflow.png")]
    [RequireComponent(typeof(StrandCharacter))]
    [DisallowMultipleComponent]
    public sealed class StrandFreeflowFighter : MonoBehaviour
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandFreeflowFighter> active = new List<StrandFreeflowFighter>();

        public static IReadOnlyList<StrandFreeflowFighter> Active => active;

        [SerializeField] FreeflowReachSection reach = new FreeflowReachSection();
        [SerializeField] FreeflowComboSection combo = new FreeflowComboSection();
        [SerializeField] FreeflowCounterSection counter = new FreeflowCounterSection();
        [SerializeField] FreeflowEvadeSection evade = new FreeflowEvadeSection();
        [SerializeField] FreeflowPerfectDodgeSection perfectDodge = new FreeflowPerfectDodgeSection();
        [SerializeField] FreeflowDamageSection damage = new FreeflowDamageSection();
        [SerializeField] FreeflowMovesSection moves = new FreeflowMovesSection();
        [SerializeField] FreeflowFighterAnimation animations = new FreeflowFighterAnimation();
        [SerializeField] FreeflowPlayerSection player = new FreeflowPlayerSection();
        [SerializeField] FreeflowEffectsSection effects = new FreeflowEffectsSection();

        [Tooltip("What stops a glide or an evade (walls). Enemies and the fighter itself never do.")]
        [SerializeField] LayerMask glideBlockers = Physics.DefaultRaycastLayers;

        public FreeflowReachSection Reach => reach;
        public FreeflowComboSection Combo => combo;
        public FreeflowCounterSection Counter => counter;
        public FreeflowEvadeSection Evade => evade;
        public FreeflowPerfectDodgeSection PerfectDodge => perfectDodge;
        public FreeflowDamageSection Damage => damage;
        public FreeflowMovesSection Moves => moves;
        public FreeflowFighterAnimation Animation => animations;
        public FreeflowPlayerSection Player => player;
        public FreeflowEffectsSection Effects => effects;
        public LayerMask GlideBlockers { get => glideBlockers; set => glideBlockers = value; }

        readonly FreeflowAnimator animator = new FreeflowAnimator();
        StrandCharacter? character;
        bool strikeHeld, counterHeld, evadeHeld, stunHeld, takedownHeld;

        public StrandCharacter Character => character != null ? character : character = GetComponent<StrandCharacter>();

        /// <summary>The module's view of this fighter (phase, combo, target), or null before Strand starts.</summary>
        public FreeflowFighter? State
        {
            get
            {
                var host = StrandRunner.Host;
                return host != null && FreeflowService.Of(host).TryGetFighter(gameObject, out var f) ? f : null;
            }
        }

        void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
            if (Application.isPlaying) StrandRunner.EnsureHost();
        }

        void OnDisable() => active.Remove(this);

        public Animator? FindAnimator()
        {
            if (animations.animator != null) return animations.animator;
            var a = Character.Animation.FindAnimator(Character);
            return a != null ? a : GetComponentInChildren<Animator>();
        }

        /// <summary>The settings the Freeflow module runs, from the Inspector.</summary>
        public FreeflowSettings BuildSettings()
        {
            var s = new FreeflowSettings
            {
                MaxStrikeRange = reach.maxStrikeRange,
                CloseRange = reach.closeRange,
                StopDistance = reach.stopDistance,
                MinTravel = reach.minTravel,
                MaxTravel = Mathf.Max(reach.minTravel, reach.maxTravel),
                MinLead = reach.minLead,
                ChainDelay = reach.chainDelay,
                BufferTime = reach.bufferTime,
                HeavyEvery = combo.heavyEvery,
                ComboWindow = combo.comboWindow,
                TakedownCombo = combo.takedownCombo,
                FreeflowCombo = combo.freeflowCombo,
                FreeflowBoost = combo.freeflowBoost,
                CounterRange = counter.counterRange,
                StunRange = counter.stunRange,
                StunRadius = counter.stunRadius,
                BeatdownSpeed = counter.beatdownSpeed,
                GroundRange = counter.groundRange,
                GroundStopDistance = counter.groundStopDistance,
                EvadeDistance = evade.distance,
                EvadeDuration = evade.duration,
                VaultLanding = evade.vaultLanding,
                VaultHeight = evade.vaultHeight,
                PerfectDodge = perfectDodge.enabled,
                PerfectDodgeBefore = perfectDodge.before,
                PerfectDodgeAfter = perfectDodge.after,
                PerfectDodgeDistance = perfectDodge.distance,
                PerfectDodgeCooldown = perfectDodge.cooldown,
                SlowScale = perfectDodge.slowScale,
                SlowSeconds = perfectDodge.slowSeconds,
                DodgeCounterWindow = perfectDodge.counterWindow,
                BlowDamage = damage.blowDamage,
                Kind = damage.kind,
                DodgeCounterBlows = damage.dodgeCounterBlows,
                DodgeCounterDaze = damage.dodgeCounterDaze,
                DodgeCounterForce = damage.dodgeCounterForce,
                Close = StrandFreeflowMove.Build(moves.close),
                Far = StrandFreeflowMove.Build(moves.far),
                Finishers = StrandFreeflowMove.Build(moves.finishers),
                GroundHits = StrandFreeflowMove.Build(moves.groundHits),
                Duck = moves.duck.Build(),
                Counter = moves.counter.Build(),
                Stun = moves.stun.Build(),
                Takedown = moves.takedown.Build(),
                GroundTakedown = moves.groundTakedown.Build(),
                DodgeCounter = moves.dodgeCounter.Build(),
                DashState = animations.dashState,
                EvadeForward = animations.evadeForward,
                EvadeBack = animations.evadeBack,
                EvadeLeft = animations.evadeLeft,
                EvadeRight = animations.evadeRight,
                HitState = animations.hitState,
                FreeState = "",
            };
            Weigh(s, HitKind.Strike, damage.strike);
            Weigh(s, HitKind.Heavy, damage.heavy);
            Weigh(s, HitKind.Counter, damage.counter);
            Weigh(s, HitKind.Stun, damage.stun);
            Weigh(s, HitKind.Takedown, damage.takedown);
            // Lists left empty keep at least one blow, so a strike always has something to play.
            if (s.Close.Count == 0) s.Close.Add(new FreeflowMove("Jab", 0, 0.25, 0.5));
            if (s.Far.Count == 0) s.Far.AddRange(s.Close);
            if (s.Finishers.Count == 0) s.Finishers.AddRange(s.Close);
            if (s.GroundHits.Count == 0) s.GroundHits.AddRange(s.Close);
            return s;
        }

        static void Weigh(FreeflowSettings s, HitKind kind, StrandFreeflowWeight? w)
        {
            if (w != null) s.Weights[kind] = new HitWeight(w.daze, w.force);
        }

        /// <summary>The buttons pressed since the last read (a held button counts once).</summary>
        internal bool TryReadInput(out FreeflowInput input)
        {
            input = default;
            if (!player.enabled || !isActiveAndEnabled) return false;
            if (!Character.PlayerControlled) return false;
            if (player.onlyInFights)
            {
                var f = State;
                if (f == null || f.Fight == null || f.Fight.Phase != FightPhase.Fighting) { Reset(); return false; }
            }
            bool strike = Edge(player.strike, ref strikeHeld);
            bool counterPressed = Edge(player.counter, ref counterHeld);
            bool evadePressed = Edge(player.evade, ref evadeHeld);
            bool stun = Edge(player.stun, ref stunHeld);
            bool takedown = Edge(player.takedown, ref takedownHeld);
            input = new FreeflowInput(strike, counterPressed, evadePressed, stun, takedown);
            return true;
        }

        void Reset()
        {
            // Buttons held when the fight starts count only once released and pressed again.
            strikeHeld = Held(player.strike);
            counterHeld = Held(player.counter);
            evadeHeld = Held(player.evade);
            stunHeld = Held(player.stun);
            takedownHeld = Held(player.takedown);
        }

        static bool Held(string binding) => !string.IsNullOrEmpty(binding) && InputBinding.IsHeld(binding);

        static bool Edge(string binding, ref bool was)
        {
            bool now = Held(binding);
            bool pressed = now && !was;
            was = now;
            return pressed;
        }

        internal void Play(string state, float from, float speed, float fade) =>
            animator.Play(FindAnimator(), state, from, speed, fade, animations.speedParameter, animations.endState);

        internal void ShowHit(Vector3 point, HitKind kind)
        {
            if (effects.hitEffect == null) return;
            var fx = Instantiate(effects.hitEffect, point, Quaternion.LookRotation(-transform.forward, Vector3.up));
            Destroy(fx, effects.effectSeconds);
        }

        void OnDrawGizmosSelected()
        {
            var p = transform.position + Vector3.up * 0.05f;
            Gizmos.color = new Color(0.98f, 0.45f, 0.25f, 0.8f);
            Circle(p, reach.maxStrikeRange);
            Gizmos.color = new Color(0.98f, 0.75f, 0.25f, 0.8f);
            Circle(p, reach.closeRange);
            Gizmos.color = new Color(0.3f, 0.75f, 1f, 0.8f);
            Circle(p, counter.counterRange);
        }

        static void Circle(Vector3 center, float radius)
        {
            var last = center + Vector3.forward * radius;
            for (int i = 1; i <= 48; i++)
            {
                float a = i * Mathf.PI * 2f / 48f;
                var next = center + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius;
                Gizmos.DrawLine(last, next);
                last = next;
            }
        }
    }
}
