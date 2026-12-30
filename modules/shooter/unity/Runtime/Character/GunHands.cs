#nullable enable
using System.Collections.Generic;
using Strand.Catalog;
using Strand.Modules.Character;
using Strand.Modules.Input;
using Strand.Runtime;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Shooter
{
    /// <summary>
    /// With the Character module installed: a Strand Character holds its active gun with its Aim IK (when that section
    /// is on and holds nothing else), raises it before and for a moment after each shot, the gun kicks in its hands, and its left
    /// hand changes the magazine while the gun reloads. Its Animator, when the controller has them, gets the gun's Pose
    /// in a float "Gun" and how raised it is in a float "Aim", plays the gun's Fire Animation with each shot and its
    /// Draw Animation when it takes it, and gets a bool "Reloading" and how far the reload is in a float "Reload" (for a
    /// reload state's time). While a layer named "Gun Actions" (a reload) or "Gun Draw" (a draw, a put away) plays
    /// anything but its "Empty" state, the hands follow it (the Aim's Busy) instead of holding the gun on their own.
    /// A Strand Loadout puts a gun with a Put Away Animation away with it: the gun stays in the hands until it ends.
    /// A gun raised when its reload starts (it was shooting) is still raised when the reload ends.
    /// With the TPS Game Kit's layers (see DemoRangeAnimations): "Gun Legs" and "Gun Fire Arms" fade in at 5 a second while
    /// it aims standing or crouched (the kit's fire mode: its legs strafe and step round on the spot, from a float "Turn",
    /// how fast it turns), "Gun Right Arm" to 0.8 for a handgun (Pose 1) and "Gun Both Arms" to 1 for a long gun (Pose 2),
    /// neither while it reloads, and all of them out without a gun.
    /// A gun with a Holster Animation is put away after its Holster After seconds standing still lowered (once it has
    /// aimed), and taken out again with the aim button or its trigger.
    /// </summary>
    public sealed class GunHands : IStrandNodeProvider, IStrandHostSetup
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly int GunParameter = Animator.StringToHash("Gun"), AimParameter = Animator.StringToHash("Aim"),
            ReloadingParameter = Animator.StringToHash("Reloading"), ReloadParameter = Animator.StringToHash("Reload"),
            TurnParameter = Animator.StringToHash("Turn"), EmptyState = Animator.StringToHash("Empty"), ReloadState = Animator.StringToHash("Reload");

        // The base layer's states where it walks, runs or crouches (the kit's fire mode), and where it also jumps or falls (it carries a gun).
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly HashSet<int> Walking = new HashSet<int> { Animator.StringToHash("Move"), Animator.StringToHash("Crouch") },
            Carrying = new HashSet<int> { Animator.StringToHash("Move"), Animator.StringToHash("Crouch"), Animator.StringToHash("Jump"),
                Animator.StringToHash("Fall"), Animator.StringToHash("Land"), Animator.StringToHash("Air Jump"), Animator.StringToHash("Fall High"), Animator.StringToHash("Land Hard") };

        // Each character with the kit's gun layers, its Animator, and which of them hold a gun this frame; where each faced last frame.
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<StrandCharacter, Animator> layered = new Dictionary<StrandCharacter, Animator>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly HashSet<StrandCharacter> armed = new HashSet<StrandCharacter>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<StrandCharacter, float> lastYaw = new Dictionary<StrandCharacter, float>();

        // The gun each character had in its hands, to see when it takes another.
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<StrandCharacter, StrandGun> inHands = new Dictionary<StrandCharacter, StrandGun>();

        // Holster: since when each character (once it has aimed) stands still with its gun lowered, since when it puts
        // its gun away, and the gun it put away.
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<StrandCharacter, float> lowered = new Dictionary<StrandCharacter, float>(), holstering = new Dictionary<StrandCharacter, float>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<StrandCharacter, StrandGun> holstered = new Dictionary<StrandCharacter, StrandGun>();

        // Guns whose trigger stopped a reload shell by shell: they shoot once the hands are back on them, even after a tap.
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly HashSet<StrandGun> waiting = new HashSet<StrandGun>();

        // Characters putting a gun away (StrandLoadout.Stow): the layer that plays it and until when.
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<StrandCharacter, (int Layer, float Until)> stowing = new Dictionary<StrandCharacter, (int, float)>();

        // A reload shell by shell: the seconds all of it takes, from when it started; and each controller's reload clip length.
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<StrandGun, double> sequences = new Dictionary<StrandGun, double>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<RuntimeAnimatorController, float> reloadClips = new Dictionary<RuntimeAnimatorController, float>();

        // The parameters of each controller, read once.
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<RuntimeAnimatorController, HashSet<int>> parameters = new Dictionary<RuntimeAnimatorController, HashSet<int>>();

        public void AddNodes(NodeCatalog catalog) { }

        /// <summary>
        /// How far the reload animation is in a reload shell by shell: one pass over all the shells it will load (not one
        /// per shell, which squeezed a whole reload into each), never faster than the clip itself: with few shells, its end.
        /// </summary>
        static float ShellReload(StrandGun g, GunState gun, double now, Animator? a)
        {
            var s = gun.Settings;
            int need = System.Math.Min(s.Magazine - gun.Ammo, s.InfiniteReserve ? int.MaxValue : gun.Reserve);
            int after = (System.Math.Max(0, need - s.ReloadAmount) + s.ReloadAmount - 1) / s.ReloadAmount;
            double left = System.Math.Max(0, gun.ReloadEnd - now) + after * s.ReloadSeconds;
            if (!sequences.TryGetValue(g, out var total)) sequences[g] = total = left;
            double clip = a != null ? ReloadClip(a) : 0;
            return Mathf.Clamp01((float)(1 - left / System.Math.Max(System.Math.Max(total, clip), 1e-3)));
        }

        /// <summary>The seconds of the clip the Gun Actions layer's Reload state plays, once it has played; 0 before.</summary>
        static float ReloadClip(Animator a)
        {
            var controller = a.runtimeAnimatorController;
            if (controller == null) return 0f;
            if (reloadClips.TryGetValue(controller, out var known)) return known;
            int layer = a.GetLayerIndex("Gun Actions");
            if (layer < 0) return 0f;
            AnimatorClipInfo[] clips;
            if (a.GetCurrentAnimatorStateInfo(layer).shortNameHash == ReloadState) clips = a.GetCurrentAnimatorClipInfo(layer);
            else if (a.IsInTransition(layer) && a.GetNextAnimatorStateInfo(layer).shortNameHash == ReloadState) clips = a.GetNextAnimatorClipInfo(layer);
            else return 0f;
            if (clips.Length == 0 || clips[0].clip == null) return 0f;
            return reloadClips[controller] = clips[0].clip.length;
        }

        /// <summary>The gun's Move Spread as its holder runs (part of it walking) and its Air Spread off the ground.</summary>
        static double SpreadScale(StrandCharacter c, GunSettings s)
        {
            if (!(c.State is { } state)) return 1;
            if (!state.Grounded) return System.Math.Max(1, s.AirSpread);
            double run = System.Math.Clamp(state.HorizontalSpeed / System.Math.Max(0.1, state.Settings.RunSpeed), 0, 1);
            return 1 + (s.MoveSpread - 1) * run;
        }

        public void SetUp(Host host)
        {
            var shooter = ShooterService.Of(host);
            // Guns that aim at the cursor (top-down, side views): the character faces it and points the gun there.
            CharacterAim.Target = c => inHands.TryGetValue(c, out var held) && held != null && held.isActiveAndEnabled
                && (held.Aim == GunAim.Mouse || held.Aim == GunAim.Side) && UnityShooterWorld.TryTarget(held, out var at) ? at : (Vector3?)null;
            // The trigger brings a gun held low up first, and it shoots once it is nearly up and out of its draw.
            UnityShooterWorld.Ready = g =>
            {
                if (!(CharacterOf(g) is StrandCharacter c) || !c.Aim.enabled) return true;
                // Going away: it doesn't shoot.
                if (stowing.ContainsKey(c)) return false;
                // The trigger stops a reload shell by shell with a shell in; the shot waits for the hands to leave it.
                if (shooter.TryGetGun(g.gameObject, out var state) && state.Reloading && !state.Clearing && state.Settings.ReloadAmount > 0 && state.Ammo > 0)
                {
                    shooter.StopReload(g.gameObject);
                    waiting.Add(g);
                }
                if (c.Aim.Busy > 0.5f) { c.Aim.Raise(c.Aim.stay); return false; }
                var a = c.Animation.FindAnimator(c);
                bool drawing = a != null && a.isActiveAndEnabled && a.runtimeAnimatorController != null && Playing(a, g.DrawAnimation);
                if (c.Aim.Raised >= 0.6f && !drawing) return true;
                c.Aim.Raise(c.Aim.stay);
                return false;
            };
            host.Ticked += _ =>
            {
                armed.Clear();
                if (stowing.Count > 0) Stowed();
                // Backwards: a gun put away (PutAway) leaves the list.
                for (int i = StrandGun.Active.Count - 1; i >= 0; i--)
                {
                    var g = StrandGun.Active[i];
                    if (g == null || !g.isActiveAndEnabled || !(CharacterOf(g) is StrandCharacter c)) continue;
                    c.Aim.Holding = g.transform;
                    bool reloading = shooter.TryGetGun(g.gameObject, out var gun) && gun.Reloading && gun.Settings.ReloadSeconds > 0;
                    float reload = !reloading ? -1f
                        : gun!.Settings.ReloadAmount > 0 && !gun.Clearing ? ShellReload(g, gun, host.Time, c.Animation.FindAnimator(c))
                        : Mathf.Clamp01((float)((host.Time - gun.ReloadStart) / System.Math.Max(1e-3, gun.ReloadEnd - gun.ReloadStart)));
                    if (!reloading && sequences.Count > 0) sequences.Remove(g);
                    c.Aim.Reload = reload;
                    // Shooting when it started to reload: still up when it ends, not left low until the next shot.
                    if (reload >= 0f && c.Aim.Raised > 0f) c.Aim.Raise(c.Aim.stay);
                    bool taken = !inHands.TryGetValue(c, out var had) || had != g;
                    if (taken)
                    {
                        if (inHands.Count > 64) Forget();
                        inHands[c] = g;
                        // The wait to holster starts again with each gun taken (not from when it last aimed another one).
                        lowered.Remove(c);
                        if (g.GetComponentInParent<StrandLoadout>() is { Stow: null } loadout) loadout.Stow = Stow;
                    }
                    armed.Add(c);
                    if (gun != null) gun.SpreadScale = SpreadScale(c, gun.Settings);
                    // Leaning out round cover, and down the sights.
                    c.Aim.Lean = gun != null ? (float)gun.Lean : 0f;
                    c.Aim.DownSight = gun != null && gun.Sight is { DownSight: true } ? 1f : 0f;
                    var a = c.Animation.FindAnimator(c);
                    if (a == null || !a.isActiveAndEnabled || a.runtimeAnimatorController == null) { c.Aim.Busy = 0f; continue; }
                    // Damped, so switching guns blends their walks.
                    if (Has(a, GunParameter)) a.SetFloat(GunParameter, g.Pose, 0.1f, Time.deltaTime);
                    if (Has(a, AimParameter)) a.SetFloat(AimParameter, c.Aim.Raised);
                    if (Has(a, ReloadingParameter)) a.SetBool(ReloadingParameter, reload >= 0f);
                    // At its end when not reloading, so a reload's last pose is what fades out.
                    if (Has(a, ReloadParameter)) a.SetFloat(ReloadParameter, reload >= 0f ? reload : 1f);
                    // A draw takes the hands at once, before the Animator shows it.
                    bool drawn = taken && Play(a, g.DrawAnimation, 0f);
                    c.Aim.Busy = drawn ? 1f : Mathf.Max(Busy(a, "Gun Actions"), Busy(a, "Gun Draw"));
                    if (waiting.Count > 0 && waiting.Contains(g) && c.Aim.Busy <= 0.5f && gun != null)
                    {
                        waiting.Remove(g);
                        if (!gun.Reloading) shooter.Fire(g.gameObject);
                    }
                    Layers(c, a, g.Pose, reload >= 0f || Resting(a, g));
                    PutAway(c, g, a);
                }
                if (holstered.Count > 0) TakeOut();
                // Empty hands (a Loadout put its gun away): the next gun it takes is drawn.
                if (inHands.Count > armed.Count)
                    foreach (var c in new List<StrandCharacter>(inHands.Keys))
                        if (!armed.Contains(c)) inHands.Remove(c);
                // Without a gun (put away, dropped), the gun layers fade out.
                if (layered.Count > 0)
                    foreach (var c in new List<StrandCharacter>(layered.Keys))
                    {
                        if (c == null || layered[c] == null) { layered.Remove(c!); lastYaw.Remove(c!); continue; }
                        if (armed.Contains(c)) continue;
                        var a = layered[c];
                        Layers(c, a, 0, false);
                        // Put away in the middle of a reload: its arms leave it.
                        if (Has(a, ReloadingParameter)) a.SetBool(ReloadingParameter, false);
                        if (Has(a, AimParameter)) a.SetFloat(AimParameter, 0f);
                    }
            };
            shooter.Fired += gun =>
            {
                if (!(gun.Object is GameObject go) || go == null || !go.TryGetComponent<StrandGun>(out var g)) return;
                var c = CharacterOf(g);
                if (c == null || !c.Aim.enabled) return;
                c.Aim.Raise(c.Aim.stay);
                float recoil = (float)gun.Settings.Recoil;
                // A shot's animation does most of the kick itself.
                float kick = (PlayFire(c, g) ? 0.35f : 1f) * g.Kick;
                c.Aim.Kick((0.02f + recoil * 0.012f) * kick, (3f + recoil * 2.5f) * kick);
            };
        }

        /// <summary>
        /// A Strand Loadout puts a gun away: its holder plays its Put Away Animation (a draw backwards), and
        /// the gun stays in its hands for its Put Away Seconds. 0 (at once) without the state or a Strand Character.
        /// </summary>
        static float Stow(StrandGun g)
        {
            if (g.PutAwaySeconds <= 0f || string.IsNullOrEmpty(g.PutAwayAnimation) || !(CharacterOf(g) is StrandCharacter c)) return 0f;
            var a = c.Animation.FindAnimator(c);
            if (a == null || !a.isActiveAndEnabled || a.runtimeAnimatorController == null) return 0f;
            int hash = Animator.StringToHash(g.PutAwayAnimation);
            int layer = LayerOf(a, hash);
            if (layer < 0) return 0f;
            // A state with a negative speed plays its clip from the end as its time goes from 0.
            a.CrossFadeInFixedTime(hash, 0.1f, layer, 0f);
            stowing[c] = (layer, Time.time + g.PutAwaySeconds);
            return g.PutAwaySeconds;
        }

        /// <summary>
        /// While the "Gun Draw" layer puts the gun away, or draws it and hasn't brought it to the front yet: the hand not
        /// in it rests meanwhile, and takes its hold back as the gun comes.
        /// </summary>
        static bool Resting(Animator a, StrandGun g)
        {
            int layer = a.GetLayerIndex("Gun Draw");
            if (layer < 0) return false;
            var s = a.IsInTransition(layer) ? a.GetNextAnimatorStateInfo(layer) : a.GetCurrentAnimatorStateInfo(layer);
            if (s.shortNameHash == EmptyState) return false;
            return s.normalizedTime < 0.6f || (!string.IsNullOrEmpty(g.PutAwayAnimation) && s.shortNameHash == Animator.StringToHash(g.PutAwayAnimation));
        }

        /// <summary>Each put away that is over: its layer back to Empty.</summary>
        static void Stowed()
        {
            foreach (var c in new List<StrandCharacter>(stowing.Keys))
            {
                var (layer, until) = stowing[c];
                if (c != null && Time.time < until) continue;
                stowing.Remove(c!);
                var a = c != null ? c.Animation.FindAnimator(c) : null;
                if (a != null && a.isActiveAndEnabled) a.CrossFadeInFixedTime(EmptyState, 0.15f, layer, 0f);
            }
        }

        /// <summary>Plays the gun's Fire Animation on the first layer of the holder's controller that has that state.</summary>
        static bool PlayFire(StrandCharacter c, StrandGun g)
        {
            var a = c.Animation.FindAnimator(c);
            if (a == null || !a.isActiveAndEnabled || !Play(a, g.FireAnimation, 0.04f)) return false;
            c.Aim.Recoil(0.45f);
            return true;
        }

        /// <summary>Plays a state from its start (even while it still plays) on the first layer that has it; false when none has.</summary>
        static bool Play(Animator a, string state, float fade)
        {
            if (string.IsNullOrEmpty(state)) return false;
            int hash = Animator.StringToHash(state);
            int layer = LayerOf(a, hash);
            if (layer < 0) return false;
            a.CrossFadeInFixedTime(hash, fade, layer, 0f);
            return true;
        }

        /// <summary>True while the layer that has the state plays it, until it starts to leave it.</summary>
        static bool Playing(Animator a, string state)
        {
            if (string.IsNullOrEmpty(state)) return false;
            int hash = Animator.StringToHash(state);
            int layer = LayerOf(a, hash);
            if (layer < 0) return false;
            return (a.IsInTransition(layer) ? a.GetNextAnimatorStateInfo(layer) : a.GetCurrentAnimatorStateInfo(layer)).shortNameHash == hash;
        }

        static int LayerOf(Animator a, int hash)
        {
            for (int layer = 0; layer < a.layerCount; layer++)
                if (a.HasState(layer, hash)) return layer;
            return -1;
        }

        /// <summary>
        /// The TPS Game Kit's gun layers, when the controller has them: in fire mode (aiming, on its feet in the base layer's
        /// Move or Crouch) its legs strafe and its arms take the aim's pose, fading in and out at 5 a second; the pose of the
        /// gun it carries (<paramref name="pose"/>: 1 a handgun in the right arm at 0.8, as the kit, 2 a long gun in both
        /// arms) unless its hands are busy (a reload, a draw, a put away: the other hand rests meanwhile); and how fast it
        /// turns, for its steps on the spot (the kit's IdleTurn).
        /// </summary>
        static void Layers(StrandCharacter c, Animator a, int pose, bool busy)
        {
            int legs = a.GetLayerIndex("Gun Legs");
            if (legs < 0) return;
            layered[c] = a;
            float dt = Time.deltaTime;
            int state = a.GetCurrentAnimatorStateInfo(0).shortNameHash;
            bool fire = pose > 0 && c.Aim.Aiming && Walking.Contains(state) && c.State is { Grounded: true };
            float f = Mathf.Lerp(a.GetLayerWeight(legs), fire ? 1f : 0f, 1f - Mathf.Exp(-5f * dt));
            a.SetLayerWeight(legs, f);
            Weigh(a, "Gun Fire Arms", f);
            bool carry = Carrying.Contains(state) && !busy;
            Weigh(a, "Gun Right Arm", Mathf.MoveTowards(Weight(a, "Gun Right Arm"), pose == 1 && carry ? 0.8f : 0f, 2f * dt));
            Weigh(a, "Gun Both Arms", Mathf.MoveTowards(Weight(a, "Gun Both Arms"), pose >= 2 && carry ? 1f : 0f, 4f * dt));
            // Twice its turn in a frame at 60 frames a second, as the kit's.
            float yaw = c.transform.eulerAngles.y;
            float turn = lastYaw.TryGetValue(c, out var was) && dt > 0f ? Mathf.DeltaAngle(was, yaw) / dt / 30f : 0f;
            lastYaw[c] = yaw;
            if (Has(a, TurnParameter)) a.SetFloat(TurnParameter, turn, 0.2f, dt);
        }

        static float Weight(Animator a, string layer)
        {
            int i = a.GetLayerIndex(layer);
            return i < 0 ? 0f : a.GetLayerWeight(i);
        }

        static void Weigh(Animator a, string layer, float weight)
        {
            int i = a.GetLayerIndex(layer);
            if (i >= 0) a.SetLayerWeight(i, weight);
        }

        /// <summary>
        /// The gun's Holster Animation once it has stood still lowered for its Holster After seconds (after aiming); near
        /// the state's end the gun is put away (inactive). Aiming or the trigger meanwhile stops it.
        /// </summary>
        static void PutAway(StrandCharacter c, StrandGun g, Animator a)
        {
            if (g.HolsterAfter <= 0f || string.IsNullOrEmpty(g.HolsterAnimation)) return;
            int hash = Animator.StringToHash(g.HolsterAnimation);
            int layer = LayerOf(a, hash);
            if (layer < 0) return;
            if (holstering.TryGetValue(c, out var since))
            {
                var now = a.GetCurrentAnimatorStateInfo(layer);
                float t = now.shortNameHash == hash ? now.normalizedTime
                    : a.IsInTransition(layer) && a.GetNextAnimatorStateInfo(layer).shortNameHash == hash ? a.GetNextAnimatorStateInfo(layer).normalizedTime : -1f;
                if (c.Aim.Aiming)
                {
                    holstering.Remove(c);
                    a.CrossFadeInFixedTime(EmptyState, 0.2f, layer, 0f);
                }
                else if (t >= 0.9f || (t < 0f && Time.time - since > 0.25f))
                {
                    holstering.Remove(c);
                    holstered[c] = g;
                    // Taken out again, it is drawn (see "taken").
                    inHands.Remove(c);
                    g.gameObject.SetActive(false);
                }
                return;
            }
            bool still = c.State is { } s && s.Grounded && !s.IsMoving;
            if (c.Aim.Aiming || c.Aim.Raised > 0f) lowered[c] = Time.time;
            else if (!lowered.TryGetValue(c, out var at)) return;
            else if (!still || c.Aim.Reload >= 0f || c.Aim.Busy > 0f) lowered[c] = Time.time;
            else if (Time.time - at >= g.HolsterAfter && Play(a, g.HolsterAnimation, 0.25f))
            {
                lowered.Remove(c);
                holstering[c] = Time.time;
            }
        }

        /// <summary>Each gun put away: its holder's Animator without a gun, until the aim button or its trigger takes it out (or it takes a gun).</summary>
        static void TakeOut()
        {
            foreach (var c in new List<StrandCharacter>(holstered.Keys))
            {
                var g = holstered[c];
                // Gone, or a gun in its hands again.
                if (c == null || g == null || inHands.ContainsKey(c) || g.gameObject.activeSelf) { holstered.Remove(c!); continue; }
                bool Held(string binding) => !string.IsNullOrEmpty(binding) && InputBinding.IsHeld(binding);
                if (c.PlayerControlled && (Held(c.Aim.input) || Held(g.FireInput)))
                {
                    holstered.Remove(c);
                    g.gameObject.SetActive(true);
                    continue;
                }
                var a = c.Animation.FindAnimator(c);
                if (a == null || !a.isActiveAndEnabled || a.runtimeAnimatorController == null) continue;
                if (Has(a, GunParameter)) a.SetFloat(GunParameter, 0f, 0.1f, Time.deltaTime);
                if (Has(a, AimParameter)) a.SetFloat(AimParameter, 0f);
                if (Has(a, ReloadingParameter)) a.SetBool(ReloadingParameter, false);
            }
        }

        /// <summary>How much a layer plays something (0 in its Empty state, 1 in any other), across a transition; 0 without the layer.</summary>
        static float Busy(Animator a, string name)
        {
            int layer = a.GetLayerIndex(name);
            if (layer < 0) return 0f;
            float On(AnimatorStateInfo s) => s.shortNameHash == EmptyState ? 0f : 1f;
            float now = On(a.GetCurrentAnimatorStateInfo(layer));
            if (!a.IsInTransition(layer)) return now;
            return Mathf.Lerp(now, On(a.GetNextAnimatorStateInfo(layer)), a.GetAnimatorTransitionInfo(layer).normalizedTime);
        }

        /// <summary>Drops the characters that are gone.</summary>
        static void Forget()
        {
            var gone = new List<StrandCharacter>();
            foreach (var c in inHands.Keys) if (c == null) gone.Add(c!);
            foreach (var c in lowered.Keys) if (c == null) gone.Add(c!);
            foreach (var c in gone) { inHands.Remove(c); lowered.Remove(c); holstering.Remove(c); layered.Remove(c); lastYaw.Remove(c); stowing.Remove(c); }
        }

        static bool Has(Animator a, int hash)
        {
            var controller = a.runtimeAnimatorController;
            if (!parameters.TryGetValue(controller, out var set))
            {
                set = new HashSet<int>();
                foreach (var p in a.parameters) set.Add(p.nameHash);
                parameters[controller] = set;
            }
            return set.Contains(hash);
        }

        static StrandCharacter? CharacterOf(StrandGun g)
        {
            var holder = g.Holder;
            return holder != null ? holder.GetComponentInParent<StrandCharacter>() : null;
        }
    }
}
