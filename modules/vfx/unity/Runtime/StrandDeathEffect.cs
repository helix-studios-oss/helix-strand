#nullable enable
using System;
using System.Collections.Generic;
using Strand.Modules.Stats;
using Strand.Runtime;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Vfx
{
    /// <summary>
    /// Plays an effect when a character or an NPC dies: by itself when its Strand Stats health runs out, or from Events
    /// with the Play death effect Instruction. The effect is made from the body as it is posed at that moment (standing,
    /// mid-animation or lying in its ragdoll), the body is hidden while it plays, and afterwards it can stay hidden,
    /// be deactivated or be destroyed. Restore body (or health above 0 again) brings it back for a respawn.
    /// </summary>
    [AddComponentMenu("Strand/Death Effect")]
    [Icon("Packages/com.helixstudios.strand.vfx/Editor/StrandIcons/strand-vfx.png")]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1000)]
    public sealed class StrandDeathEffect : MonoBehaviour
    {
        [SerializeReference] DeathEffectType? effect = new DeathEffectGlitchCubes();
        [SerializeField] DeathEffectWhen when = new DeathEffectWhen();
        [SerializeField] DeathEffectBody body = new DeathEffectBody();

        readonly List<Renderer> hidden = new List<Renderer>();
        readonly List<Collider> switchedOff = new List<Collider>();
        DeathEffectPlayer? player;
        StrandStats? stats;
        bool lookedForStats;
        bool wasDead;
        bool waiting;
        bool deactivated;
        float delayLeft;
        int plays;
        int version;

        /// <summary>The effect picked in the Inspector.</summary>
        public DeathEffectType? Effect { get => effect; set => effect = value; }
        public DeathEffectWhen When => when;
        public DeathEffectBody Body => body;

        /// <summary>True while the effect plays.</summary>
        public bool IsPlaying => player != null;

        /// <summary>A line about the effect that is playing (how many pieces, how far along), or empty.</summary>
        public string Status => player != null && player.Run != null ? player.Run.Status : "";

        /// <summary>True while this component keeps the body hidden (during the effect and after it, until Restore).</summary>
        public bool IsHidden => hidden.Count > 0 || deactivated;

        /// <summary>Makes the effect of type T the picked one (keeping it when it already is) and returns it, to set it up from code.</summary>
        public T Use<T>() where T : DeathEffectType, new()
        {
            if (effect is T same) return same;
            var made = new T();
            effect = made;
            return made;
        }

        /// <summary>The Strand Stats whose health it watches: the When section's, else this object's or a parent's.</summary>
        public StrandStats? FindStats()
        {
            if (when.stats != null) return when.stats;
            // Looked up once while playing; in the Editor every time, so the Inspector's hints stay true.
            if (!lookedForStats)
            {
                lookedForStats = Application.isPlaying;
                stats = GetComponentInParent<StrandStats>();
            }
            return stats;
        }

        void LateUpdate()
        {
            if (when.playOn != DeathEffectWhen.Start.HealthRunsOut) return;
            bool dead = IsDead();
            if (dead && !wasDead)
            {
                waiting = true;
                delayLeft = when.delay;
            }
            else if (!dead && wasDead)
            {
                waiting = false;
                if (when.restoreWhenAlive) Restore();
            }
            wasDead = dead;
            if (!waiting) return;
            delayLeft -= Time.deltaTime;
            if (delayLeft > 0f) return;
            waiting = false;
            Play();
        }

        bool IsDead()
        {
            var host = StrandRunner.Host;
            var source = FindStats();
            return host != null && source != null && StatsService.Of(host).IsDead(source.gameObject);
        }

        /// <summary>
        /// Starts the effect now, whatever the health and the delay. False when it is already playing, when no effect
        /// is picked or when there is nothing of the body to show (it is already hidden).
        /// </summary>
        public bool Play() => Run(false);

        /// <summary>Plays the effect in the Editor without entering Play mode: nothing but what is drawn changes, and the body comes back when it ends.</summary>
        public bool Preview() => Run(true);

        bool Run(bool preview)
        {
            if (player != null || effect == null) return false;
            var visible = new List<Renderer>();
            foreach (var r in Renderers())
                if (r != null && !r.forceRenderingOff && r.enabled && r.gameObject.activeInHierarchy) visible.Add(r);
            if (visible.Count == 0) return false;
            int seed = unchecked(name.GetHashCode() * 31 + ++plays * 7919 + (int)(Time.realtimeSinceStartup * 1000f));
            var run = effect.Begin(new DeathEffectSource(gameObject, visible, seed));
            if (run == null) return false;
            version++;
            waiting = false;
            if (body.hide)
                foreach (var r in Renderers())
                    if (r != null && !r.forceRenderingOff)
                    {
                        r.forceRenderingOff = true;
                        hidden.Add(r);
                    }
            if (!preview && body.collidersOff)
                foreach (var c in GetComponentsInChildren<Collider>())
                {
                    // A ragdoll's bones keep theirs, or the limp body would fall through the floor.
                    if (!c.enabled || (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic)) continue;
                    c.enabled = false;
                    switchedOff.Add(c);
                }
            player = DeathEffectPlayer.Spawn(this, run, preview);
            if (!preview) Fire(VfxModule.OnStart);
            return true;
        }

        /// <summary>The renderers the effect is made from and hides: the Body section's list, else every one under this object.</summary>
        Renderer[] Renderers() => body.renderers != null && body.renderers.Length > 0 ? body.renderers : GetComponentsInChildren<Renderer>(true);

        /// <summary>
        /// Brings the body back: stops the effect if it is playing, shows the renderers it hid, turns its colliders on
        /// again and reactivates the object if the effect deactivated it. For respawns and revives.
        /// </summary>
        public void Restore()
        {
            version++;
            waiting = false;
            if (player != null)
            {
                var playing = player;
                player = null;
                playing.Stop();
            }
            Show();
            foreach (var c in switchedOff)
                if (c != null) c.enabled = true;
            switchedOff.Clear();
            if (deactivated)
            {
                deactivated = false;
                gameObject.SetActive(true);
            }
        }

        void Show()
        {
            foreach (var r in hidden)
                if (r != null) r.forceRenderingOff = false;
            hidden.Clear();
        }

        /// <summary>The player calls it when the effect has played to its end.</summary>
        internal void Ended(DeathEffectPlayer ended, bool preview)
        {
            if (player != ended) return;
            player = null;
            if (preview)
            {
                Show();
                return;
            }
            int before = version;
            Fire(VfxModule.OnEnd);
            // An Event that restored it or played it again decides; otherwise the Body section does.
            if (version != before || this == null) return;
            switch (body.after)
            {
                case DeathEffectBody.After.Deactivate:
                    deactivated = true;
                    gameObject.SetActive(false);
                    break;
                case DeathEffectBody.After.Destroy:
                    Destroy(gameObject);
                    break;
            }
        }

        /// <summary>Fires a Trigger on this character's own Events (on this object or under it).</summary>
        void Fire(string trigger)
        {
            var root = transform;
            StrandRunner.FireAll(trigger, slot => slot.Component != null && slot.Component.transform.IsChildOf(root), _ => RunArgs.Empty);
        }

        void OnDestroy()
        {
            // A preview never outlives what it previews; a real effect plays on over a destroyed body.
            if (player != null && player.IsPreview) player.Stop();
            player = null;
            Show();
        }
    }

    /// <summary>When the effect starts.</summary>
    [Serializable]
    [StrandSection(Icon = "skull", Title = "When")]
    public sealed class DeathEffectWhen
    {
        public enum Start
        {
            /// <summary>By itself, when the Strand Stats health reaches 0.</summary>
            HealthRunsOut,
            /// <summary>Only when the Play death effect Instruction runs.</summary>
            OnlyFromEvents,
        }

        [Tooltip("Health Runs Out: it starts by itself when the Strand Stats health reaches 0. Only From Events: it starts when the Play death effect Instruction runs.")]
        public Start playOn = Start.HealthRunsOut;

        [Tooltip("The Strand Stats whose health it watches. Empty: this object's or a parent's.")]
        public StrandStats? stats;

        [Tooltip("Seconds between the death and the effect: time for a death animation or a ragdoll fall. The effect is made from the pose the body has when the wait is over.")]
        [Min(0f)] public float delay = 0f;

        [Tooltip("Brings the body back by itself when its health is above 0 again (a respawn, a revive).")]
        public bool restoreWhenAlive = true;
    }

    /// <summary>What happens to the body.</summary>
    [Serializable]
    [StrandSection(Icon = "eye-off", Title = "Body")]
    public sealed class DeathEffectBody
    {
        public enum After
        {
            /// <summary>The object stays as it is, hidden until Restore body.</summary>
            Nothing,
            /// <summary>The object is deactivated. Restore body activates it again.</summary>
            Deactivate,
            /// <summary>The object is destroyed.</summary>
            Destroy,
        }

        [Tooltip("The renderers the effect is made from and hides. Empty: every renderer under this object.")]
        public Renderer[] renderers = new Renderer[0];

        [Tooltip("Hides the body when the effect starts, so only the effect is seen. Off: the effect plays over the body.")]
        public bool hide = true;

        [Tooltip("Turns the body's colliders off when the effect starts, so nothing bumps into what is no longer there. The colliders of a ragdoll's loose bones stay on. Restore body turns them on again.")]
        public bool collidersOff = true;

        [Tooltip("What happens to the object when the effect ends. Nothing: it stays hidden, and its Events keep running (a respawn). Deactivate or Destroy: for enemies that are gone for good.")]
        public After after = After.Nothing;
    }
}
