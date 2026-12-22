#nullable enable
using System.Collections.Generic;
using Strand.Modules.Character;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Interaction
{
    /// <summary>
    /// Something characters with a Strand Interactor can use: a button, a switch, a wheel, something to pick up or
    /// carry, a crate to push, a seat, cover. Pick its type in the Inspector; When used on its own Strand Events
    /// hears each use (Target = who used it).
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Strand/Strand Interactive")]
    [Icon("Packages/com.helixstudios.strand.interaction/Editor/StrandIcons/strand-interactive.png")]
    public sealed class StrandInteractive : MonoBehaviour
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandInteractive> active = new List<StrandInteractive>();

        [SerializeReference] InteractiveType? type = new InteractiveButton();
        [SerializeField] InteractiveUsage usage = new InteractiveUsage();
        [SerializeField] InteractiveTiming timing = new InteractiveTiming();
        [SerializeField] InteractiveHands hands = new InteractiveHands();

        Interactive? item;
        Interactive? defaults;
        Rigidbody? body;
        bool wasKinematic;
        readonly List<Collider> switchedOff = new List<Collider>();
        float handleT = -1f;

        /// <summary>The interactives enabled in the scene.</summary>
        public static IReadOnlyList<StrandInteractive> Active => active;

        public InteractiveType? Type => type;
        public InteractiveUsage Usage => usage;
        public InteractiveTiming Timing => timing;
        public InteractiveHands Hands => hands;

        /// <summary>The module's view of it, kept while playing (Enabled and On live here).</summary>
        public Interactive? Item => item;

        /// <summary>A switch is on.</summary>
        public bool IsOn => item?.On ?? (type is InteractiveSwitch s && s.on);

        /// <summary>The character carrying it while playing, or null.</summary>
        public GameObject? Carrier { get; internal set; }

        /// <summary>Sets its type to a new <typeparamref name="T"/> (menus and editor scripts).</summary>
        public T Use<T>() where T : InteractiveType, new()
        {
            var t = new T();
            type = t;
            item = null;
            return t;
        }

        /// <summary>Describes it for the module, refreshed every call (position, facing, settings; not Enabled or On).</summary>
        public Interactive? Describe()
        {
            if (type == null) return null;
            var t = transform;
            var point = Middle();
            var facing = type.UserFacing(t);
            if (item == null || item.Kind != type.Kind)
            {
                item = new Interactive(gameObject, type.Kind, StrandCharacter.P(point), StrandCharacter.P(facing))
                {
                    Enabled = usage.interactable,
                    On = type is InteractiveSwitch sw && sw.on,
                };
            }
            item.Position = StrandCharacter.P(point);
            var flat = new Vector3(facing.x, 0f, facing.z);
            item.AnyFacing = flat.sqrMagnitude < 1e-8f;
            if (!item.AnyFacing) item.Forward = StrandCharacter.P(flat.normalized);
            Fill(item);
            return item;
        }

        void Fill(Interactive i)
        {
            if (defaults == null || defaults.Kind != i.Kind) defaults = new Interactive(gameObject, i.Kind, Vec3.Zero, Vec3.Forward);
            i.Verb = usage.verb;
            i.Range = usage.range;
            i.Angle = usage.angle;
            i.Approach = usage.approach >= 0f ? usage.approach : defaults.Approach;
            i.Hand = usage.hand switch
            {
                InteractiveUsage.HandChoice.Nearer => InteractionHand.Either,
                InteractiveUsage.HandChoice.Left => InteractionHand.Left,
                InteractiveUsage.HandChoice.Right => InteractionHand.Right,
                InteractiveUsage.HandChoice.Both => InteractionHand.Both,
                InteractiveUsage.HandChoice.None => InteractionHand.None,
                _ => defaults.Hand,
            };
            if (defaults.Hand == InteractionHand.None) i.Hand = InteractionHand.None;
            i.Animation = usage.animation;
            i.Reach = timing.enabled ? timing.reach : defaults.Reach;
            i.Hold = timing.enabled ? timing.hold : defaults.Hold;
            i.Back = timing.enabled ? timing.back : defaults.Back;
            type!.Fill(i);
        }

        /// <summary>Where the hands go (one hand), or the seat or cover spot.</summary>
        public Vector3 Middle()
        {
            if (type == null) return transform.position;
            if (type.Kind != InteractionKind.Seat && type.Kind != InteractionKind.Cover)
            {
                if (hands.left != null && hands.right != null) return (hands.left.position + hands.right.position) * 0.5f;
                if (hands.left != null) return hands.left.position;
                if (hands.right != null) return hands.right.position;
            }
            return type.Point(transform);
        }

        /// <summary>Where a hand goes on it, seen by a user standing with <paramref name="userRight"/> to its right.</summary>
        public bool HandTarget(bool left, Vector3 userRight, bool twoHands, out Vector3 position, out Quaternion rotation, out bool hasRotation)
        {
            var target = left ? hands.left : hands.right;
            if (target != null)
            {
                position = target.position;
                rotation = target.rotation;
                hasRotation = true;
                return true;
            }
            position = Middle();
            if (twoHands) position += userRight * (left ? -hands.spread : hands.spread);
            rotation = Quaternion.identity;
            hasRotation = false;
            return true;
        }

        void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
            if (Application.isPlaying) StrandRunner.EnsureHost();
            if (type is InteractiveSwitch s && s.handle != null) s.handle.localEulerAngles = s.on ? s.onAngles : s.offAngles;
        }

        void OnDisable() => active.Remove(this);

        void Update()
        {
            if (type is InteractiveSwitch s && s.handle != null)
            {
                float goal = IsOn ? 1f : 0f;
                if (handleT < 0f) handleT = goal;
                handleT = Mathf.MoveTowards(handleT, goal, s.turnTime > 0f ? Time.deltaTime / s.turnTime : 1f);
                float e = handleT * handleT * (3f - 2f * handleT);
                s.handle.localRotation = Quaternion.Slerp(Quaternion.Euler(s.offAngles), Quaternion.Euler(s.onAngles), e);
            }
        }

        /// <summary>Spins a wheel while someone holds it (called by the Interactor that turns it).</summary>
        internal void Spin(float dt)
        {
            if (type is InteractiveWheel w && w.wheel != null) w.wheel.Rotate(0f, 0f, w.speed * dt, Space.Self);
        }

        /// <summary>Taken: physics off so it rides with the character. Put down: physics back on.</summary>
        internal void SetCarried(GameObject? carrier)
        {
            Carrier = carrier;
            if (carrier != null)
            {
                if (TryGetComponent<Rigidbody>(out var b))
                {
                    body = b;
                    wasKinematic = b.isKinematic;
                    b.isKinematic = true;
                }
                switchedOff.Clear();
                foreach (var c in GetComponentsInChildren<Collider>())
                    if (c.enabled && !c.isTrigger)
                    {
                        c.enabled = false;
                        switchedOff.Add(c);
                    }
            }
            else
            {
                foreach (var c in switchedOff)
                    if (c != null) c.enabled = true;
                switchedOff.Clear();
                if (body != null)
                {
                    body.isKinematic = wasKinematic;
                    body = null;
                }
            }
        }

        void OnDrawGizmosSelected()
        {
            if (type == null) return;
            var p = Middle();
            var f = type.UserFacing(transform);
            Gizmos.color = new Color(0.98f, 0.75f, 0.14f, 0.9f);
            Gizmos.DrawWireSphere(p, 0.06f);
            if (f.sqrMagnitude > 1e-6f)
            {
                var flat = new Vector3(f.x, 0f, f.z).normalized;
                float approach = usage.approach >= 0f ? usage.approach
                    : (float)new Interactive(gameObject, type.Kind, Vec3.Zero, Vec3.Forward).Approach;
                var stand = p - flat * approach;
                stand.y = transform.position.y;
                Gizmos.DrawLine(stand, stand + flat * 0.5f);
                Gizmos.DrawWireCube(stand + Vector3.up * 0.9f, new Vector3(0.4f, 1.8f, 0.4f));
            }
            Gizmos.color = new Color(0.98f, 0.75f, 0.14f, 0.25f);
            Gizmos.DrawWireSphere(new Vector3(p.x, transform.position.y, p.z), usage.range);
        }
    }
}
