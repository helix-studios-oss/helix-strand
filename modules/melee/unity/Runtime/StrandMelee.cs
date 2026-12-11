#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Melee
{
    /// <summary>
    /// Makes a GameObject a melee fighter: the Melee module runs its attacks when the player presses the
    /// buttons (player fighters) or when an Instruction says so, deals damage through Strand Stats and
    /// fires its Triggers on this object's Events. It can swing a weapon and raise a shield without any
    /// animation, for prototypes.
    /// </summary>
    [AddComponentMenu("Strand/Melee")]
    [DisallowMultipleComponent]
    public sealed class StrandMelee : MonoBehaviour
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly List<StrandMelee> active = new List<StrandMelee>();

        public static IReadOnlyList<StrandMelee> Active => active;

        [SerializeField] MeleeSettings settings = new MeleeSettings();

        [Tooltip("The player attacks and blocks with the buttons below. Turn off for enemies (they fight with the Attack and Block Instructions).")]
        [SerializeField] bool playerControlled = true;

        [SerializeField] string attackInput = "<Mouse>/leftButton|<Gamepad>/buttonWest";
        [SerializeField] string blockInput = "<Mouse>/rightButton|<Gamepad>/leftShoulder";

        [Tooltip("What attacks can hit. Only objects with a Strand Stats or a Rigidbody are hit.")]
        [SerializeField] LayerMask hitLayers = Physics.DefaultRaycastLayers;

        [Header("Simple visuals")]
        [Tooltip("A weapon pivot (the hand or the shoulder) to swing with each attack. Empty: no swing; use the Triggers to play animations.")]
        [SerializeField] Transform? weapon = null;

        [Tooltip("How far the weapon turns to each side when it swings, in degrees.")]
        [SerializeField] float swingAngle = 75f;

        [Tooltip("A shield to raise while blocking. Empty: the weapon is held across instead.")]
        [SerializeField] Transform? shield = null;

        [Tooltip("How far the shield moves (in its parent's space) when raised.")]
        [SerializeField] Vector3 shieldRaise = new Vector3(0f, 0.25f, 0.25f);

        public MeleeSettings Settings => settings;
        public bool PlayerControlled { get => playerControlled; set => playerControlled = value; }
        public string AttackInput { get => attackInput; set => attackInput = value; }
        public string BlockInput { get => blockInput; set => blockInput = value; }
        public LayerMask HitLayers { get => hitLayers; set => hitLayers = value; }
        public Transform? Weapon { get => weapon; set { weapon = value; CaptureRest(); } }
        public Transform? Shield { get => shield; set { shield = value; CaptureRest(); } }

        // What the module last showed: phase, attack, how long, blocking.
        MeleePhase phase;
        int attack;
        float phaseStart;
        float phaseSeconds;
        bool blocking;
        Quaternion weaponRest = Quaternion.identity;
        Quaternion from = Quaternion.identity;
        Vector3 shieldRest;
        bool rested;

        public MeleePhase Phase => phase;
        public bool Blocking => blocking;

        void OnEnable() { active.Add(this); CaptureRest(); }
        void OnDisable() => active.Remove(this);

        void CaptureRest()
        {
            if (weapon != null) weaponRest = weapon.localRotation;
            if (shield != null) shieldRest = shield.localPosition;
            rested = true;
        }

        /// <summary>Called by the module when the fighter changes what it does.</summary>
        public void Show(MeleePhase newPhase, int attackIndex, float seconds, bool isBlocking)
        {
            if (!rested) CaptureRest();
            if (weapon != null) from = Quaternion.Inverse(weaponRest) * weapon.localRotation;
            phase = newPhase;
            attack = attackIndex;
            phaseStart = Time.time;
            phaseSeconds = seconds;
            blocking = isBlocking;
        }

        void LateUpdate()
        {
            if (weapon == null && shield == null) return;
            float t = phaseSeconds > 0 ? Mathf.Clamp01((Time.time - phaseStart) / phaseSeconds) : 1f;
            if (weapon != null)
            {
                Quaternion pose;
                switch (phase)
                {
                    case MeleePhase.Windup: pose = Quaternion.Slerp(from, SwingStart(), Smooth(t)); break;
                    case MeleePhase.Active: pose = Quaternion.Slerp(SwingStart(), SwingEnd(), 1f - (1f - t) * (1f - t)); break;
                    case MeleePhase.Recovery: pose = Quaternion.Slerp(from, Quaternion.identity, Smooth(t)); break;
                    case MeleePhase.Stagger: pose = Quaternion.Slerp(Quaternion.Euler(-35f, 0f, 25f), Quaternion.identity, Smooth(t)); break;
                    default:
                        var target = blocking && shield == null ? Quaternion.Euler(0f, 0f, 80f) : Quaternion.identity;
                        pose = Quaternion.Slerp(Quaternion.Inverse(weaponRest) * weapon.localRotation, target, 1f - Mathf.Exp(-18f * Time.deltaTime));
                        break;
                }
                weapon.localRotation = weaponRest * pose;
            }
            if (shield != null)
            {
                var goal = blocking ? shieldRest + shieldRaise : shieldRest;
                shield.localPosition = Vector3.Lerp(shield.localPosition, goal, 1f - Mathf.Exp(-20f * Time.deltaTime));
            }
        }

        // Attacks swing right to left, then left to right; the third and later ones come down from above.
        Quaternion SwingStart() => attack >= 2 ? Quaternion.Euler(-80f, 0f, 0f) : Quaternion.Euler(0f, attack == 1 ? -swingAngle : swingAngle, 0f);
        Quaternion SwingEnd() => attack >= 2 ? Quaternion.Euler(50f, 0f, 0f) : Quaternion.Euler(0f, attack == 1 ? swingAngle : -swingAngle, 0f);

        static float Smooth(float t) => t * t * (3f - 2f * t);

        void OnValidate()
        {
            if (settings.Attacks.Count == 0) Debug.LogWarning($"{name}: a Strand Melee needs at least one attack.", this);
        }

        void OnDrawGizmosSelected()
        {
            if (settings.Attacks.Count == 0) return;
            var a = settings.Attacks[0];
            Gizmos.color = new Color(0.75f, 0.52f, 0.99f, 0.8f);
            var center = transform.position + Vector3.up * 1f;
            float half = Mathf.Min(180f, (float)a.Arc / 2f);
            const int steps = 16;
            var previous = center;
            for (int i = 0; i <= steps; i++)
            {
                float angle = Mathf.Lerp(-half, half, i / (float)steps);
                var point = center + Quaternion.AngleAxis(angle, Vector3.up) * transform.forward * (float)a.Reach;
                Gizmos.DrawLine(previous, point);
                previous = point;
            }
            Gizmos.DrawLine(previous, center);
        }
    }
}
