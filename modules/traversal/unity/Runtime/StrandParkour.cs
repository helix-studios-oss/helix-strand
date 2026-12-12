#nullable enable
using Strand.Modules.Character;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Traversal
{
    /// <summary>
    /// Parkour for the Strand Character next to it, set up in the Inspector: the jump button vaults, climbs onto
    /// blocks and jumps up to Strand Ledges; crouch slides under bars, lowers the character to hang from the
    /// ledge under its feet, or jumps down from an edge; sprinting vaults and slides by itself. Probes in front of
    /// the character decide the move from the obstacle's size.
    /// </summary>
    [RequireComponent(typeof(StrandCharacter))]
    [DisallowMultipleComponent]
    [AddComponentMenu("Strand/Strand Parkour")]
    [Icon("Packages/com.helixstudios.strand.traversal/Editor/StrandIcons/strand-parkour.png")]
    public sealed class StrandParkour : MonoBehaviour
    {
        [SerializeField] ParkourMoves moves = new ParkourMoves();
        [SerializeField] ParkourSizes sizes = new ParkourSizes();
        [SerializeField] ParkourTiming timing = new ParkourTiming();
        [SerializeField] ParkourAnimation animationStates = new ParkourAnimation();
        [SerializeField] ParkourProbes probes = new ParkourProbes();

        ParkourSettings? settings;
        StrandCharacter? character;
        ParkourRun? shown;

        public ParkourMoves Moves => moves;
        public ParkourSizes Sizes => sizes;
        public ParkourTiming Timing => timing;
        public ParkourAnimation AnimationStates => animationStates;
        public ParkourProbes Probes => probes;

        public StrandCharacter Character => character != null ? character : character = GetComponent<StrandCharacter>();

        /// <summary>The module's settings of this character (built from the Inspector once, then kept).</summary>
        public ParkourSettings Settings
        {
            get
            {
                if (settings == null)
                {
                    settings = new ParkourSettings();
                    Fill(settings);
                }
                return settings;
            }
        }

        /// <summary>Writes the Inspector's values into the settings the module uses (after editing them while playing).</summary>
        public void Refresh() => Fill(Settings);

        void Fill(ParkourSettings s)
        {
            s.Moves.Clear();
            void Move(bool on, ParkourMove m)
            {
                if (on) s.Moves.Add(m);
            }
            Move(moves.vault, ParkourMove.Vault);
            Move(moves.vaultOver, ParkourMove.VaultOver);
            Move(moves.slide, ParkourMove.Slide);
            Move(moves.stepUp, ParkourMove.StepUp);
            Move(moves.climbUp, ParkourMove.ClimbUp);
            Move(moves.ledgeGrab, ParkourMove.LedgeGrab);
            Move(moves.dropToLedge, ParkourMove.DropToLedge);
            Move(moves.jumpDown, ParkourMove.JumpDown);
            s.AutoWhenSprinting = moves.autoWhenSprinting;

            var r = s.Rules;
            r.VaultMinHeight = sizes.vault.x;
            r.VaultMaxHeight = sizes.vault.y;
            r.VaultMaxDepth = sizes.vaultDepth;
            r.VaultOverMaxHeight = sizes.vaultOver.x;
            r.VaultOverMaxDepth = sizes.vaultOver.y;
            r.StepUpMaxHeight = sizes.stepUp;
            r.ClimbUpMaxHeight = sizes.climbUp;
            r.LedgeMinHeight = sizes.ledge.x;
            r.LedgeMaxHeight = sizes.ledge.y;
            r.SlideMinClearance = sizes.slideClearance.x;
            r.SlideMaxClearance = sizes.slideClearance.y;
            r.JumpDownMinHeight = sizes.jumpDown.x;
            r.JumpDownMaxHeight = sizes.jumpDown.y;
            r.MaxDistance = sizes.reach;
            r.RunningExtraReach = sizes.runningReach;
            r.AutoDistance = sizes.autoDistance;

            s.VaultSeconds = timing.vault;
            s.VaultOverSeconds = timing.vaultOver;
            s.VaultDelay = Mathf.Min(timing.takeOff, timing.vault * 0.5f);
            s.StepUpSeconds = timing.stepUp;
            s.ClimbUpSeconds = timing.climbUp;
            s.GrabSeconds = timing.ledgeGrab;
            s.DropSeconds = timing.dropToLedge;
            s.SlideSpeed = timing.slideSpeed;
            s.SlideLength = timing.slideLength;
            s.ExitSpeed = timing.exitSpeed;
            s.LiftBody = timing.liftBody;
        }

        /// <summary>The move it is doing while playing, or null.</summary>
        public ParkourRun? Current
        {
            get
            {
                var host = StrandRunner.Host;
                return host != null ? TraversalService.Of(host).ParkourOf(gameObject) : null;
            }
        }

        /// <summary>What the probes see in front of it now, while playing (the Inspector and the Scene view show it).</summary>
        public ObstacleScan Look()
        {
            var host = StrandRunner.Host;
            return host != null ? TraversalService.Of(host).Scan(gameObject, StrandCharacter.P(transform.forward)) : ObstacleScan.Empty;
        }

        void OnEnable()
        {
            if (Application.isPlaying) StrandRunner.EnsureHost();
        }

        void Update()
        {
            var run = Current;
            if (run == shown) return;
            shown = run;
            if (run != null && animationStates.enabled) Play(run);
        }

        void Play(ParkourRun run)
        {
            var animator = Character.Animation.FindAnimator(Character);
            if (animator == null || animator.runtimeAnimatorController == null) return;
            string state = run.Move switch
            {
                ParkourMove.Vault => animationStates.vault,
                ParkourMove.VaultOver => animationStates.vaultOver,
                ParkourMove.Slide => animationStates.slide,
                ParkourMove.StepUp => animationStates.stepUp,
                ParkourMove.ClimbUp => animationStates.climbUp,
                ParkourMove.LedgeGrab => animationStates.ledgeGrab,
                ParkourMove.DropToLedge => animationStates.dropToLedge,
                ParkourMove.JumpDown => animationStates.jumpDown,
                _ => "",
            };
            if (string.IsNullOrEmpty(state)) return;
            int hash = Animator.StringToHash(state);
            for (int layer = 0; layer < animator.layerCount; layer++)
            {
                if (!animator.HasState(layer, hash)) continue;
                animator.CrossFadeInFixedTime(hash, animationStates.fade, layer);
                break;
            }
            if (!string.IsNullOrEmpty(animationStates.speedParameter))
                foreach (var p in animator.parameters)
                    if (p.name == animationStates.speedParameter && p.type == AnimatorControllerParameterType.Float)
                        animator.SetFloat(p.nameHash, (float)run.Playback);
        }

        void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying || !probes.drawScan) return;
            var s = Look();
            var feet = transform.position;
            if (s.Found)
            {
                Gizmos.color = s.HighOnly ? Color.cyan : Color.yellow;
                Gizmos.DrawWireSphere(StrandCharacter.V(s.Front), 0.08f);
                if (s.TopHeight >= 0) Gizmos.DrawWireSphere(StrandCharacter.V(s.Top), 0.08f);
                Gizmos.color = Color.green;
                if (s.LandingFound) Gizmos.DrawWireSphere(StrandCharacter.V(s.Landing), 0.1f);
                if (s.ExitFound) Gizmos.DrawWireSphere(StrandCharacter.V(s.SlideExit), 0.1f);
            }
            if (s.EdgeAhead)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(feet + transform.forward * 0.5f, feet + transform.forward * 0.5f + Vector3.down * Mathf.Min(5f, (float)s.DropHeight));
            }
            var run = Current;
            if (run != null)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawWireSphere(StrandCharacter.V(run.Target), 0.12f);
            }
        }
    }
}
