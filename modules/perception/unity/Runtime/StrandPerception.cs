#nullable enable
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Perception
{
    /// <summary>
    /// The senses of a guard: what it watches, how it sees (two view cones, light it needs), hears, smells and
    /// feels, and how fast it forgets. Its Events react with When awareness changes, When it hears and When it
    /// notices evidence.
    /// </summary>
    [AddComponentMenu("Strand/Perception")]
    [DisallowMultipleComponent]
    public sealed class StrandPerception : MonoBehaviour
    {
        [SerializeField, Tooltip("Objects with this tag are the targets it watches.")]
        string watch = "Player";

        [Header("Sight")]
        [SerializeField] bool sight = true;

        [SerializeField, Min(0f), Tooltip("How far it sees, in meters.")]
        float sightRange = 15f;

        [SerializeField, Range(1f, 360f), Tooltip("Degrees of the sharp middle of its view: targets there are noticed at full speed.")]
        float primaryAngle = 70f;

        [SerializeField, Range(1f, 360f), Tooltip("Degrees of its whole view: outside the middle it notices at a third of the speed.")]
        float peripheralAngle = 160f;

        [SerializeField, Tooltip("Height of the eyes above the object's position. Sight lines start there.")]
        float eyeHeight = 1.6f;

        [SerializeField, Min(0f), Tooltip("Awareness per second for a target in plain view, close and well lit. Less visible targets take much longer: half as visible, four times longer; barely visible ones are not seen at all.")]
        float sightSpeed = 1.5f;

        [SerializeField, Range(0f, 1f), Tooltip("Light it needs to see at full speed: darker targets are noticed slower, and not at all in pitch dark. 0 sees in the dark.")]
        float lightNeeded = 0.4f;

        [Header("Hearing")]
        [SerializeField] bool hearing = true;

        [SerializeField, Min(0f), Tooltip("Multiplies how far it hears each noise: 2 hears twice as far.")]
        float hearingFactor = 1f;

        [Header("Smell")]
        [SerializeField, Tooltip("Smells the scent trails targets with a Strand Stealth leave.")]
        bool smell = false;

        [SerializeField, Min(0f), Tooltip("How far it smells a trail, in meters.")]
        float smellRange = 5f;

        [Header("Feel")]
        [SerializeField, Tooltip("Feels a target that comes very close, even from behind or in the dark.")]
        bool feel = true;

        [SerializeField, Min(0f)]
        float feelRadius = 1f;

        [Header("Memory")]
        [SerializeField, Min(0f), Tooltip("Seconds it keeps its awareness after it loses track of a target.")]
        float forgetDelay = 5f;

        [SerializeField, Min(0f), Tooltip("Awareness lost per second after that delay (0 to 1).")]
        float forgetSpeed = 0.12f;

        readonly PerceiverSettings settings = new PerceiverSettings();

        public string Watch { get => watch; set => watch = value ?? ""; }
        public float SightRange { get => sightRange; set => sightRange = Mathf.Max(0f, value); }
        public float PrimaryAngle { get => primaryAngle; set => primaryAngle = Mathf.Clamp(value, 1f, 360f); }
        public float PeripheralAngle { get => peripheralAngle; set => peripheralAngle = Mathf.Clamp(value, 1f, 360f); }
        public float EyeHeight { get => eyeHeight; set => eyeHeight = value; }
        public float SightSpeed { get => sightSpeed; set => sightSpeed = Mathf.Max(0f, value); }
        public float LightNeeded { get => lightNeeded; set => lightNeeded = Mathf.Clamp01(value); }
        public float HearingFactor { get => hearingFactor; set => hearingFactor = Mathf.Max(0f, value); }
        public bool Smell { get => smell; set => smell = value; }
        public float SmellRange { get => smellRange; set => smellRange = Mathf.Max(0f, value); }
        public float FeelRadius { get => feelRadius; set => feelRadius = Mathf.Max(0f, value); }
        public float ForgetDelay { get => forgetDelay; set => forgetDelay = Mathf.Max(0f, value); }
        public float ForgetSpeed { get => forgetSpeed; set => forgetSpeed = Mathf.Max(0f, value); }

        /// <summary>The settings the module reads (kept in sync with the fields).</summary>
        public PerceiverSettings Settings
        {
            get
            {
                settings.Watch = watch;
                settings.Sight = sight;
                settings.SightRange = sightRange;
                settings.PrimaryAngle = primaryAngle;
                settings.PeripheralAngle = peripheralAngle;
                settings.EyeHeight = eyeHeight;
                settings.SightSpeed = sightSpeed;
                settings.LightNeeded = lightNeeded;
                settings.Hearing = hearing;
                settings.HearingFactor = hearingFactor;
                settings.Smell = smell;
                settings.SmellRange = smellRange;
                settings.Feel = feel;
                settings.FeelRadius = feelRadius;
                settings.ForgetDelay = forgetDelay;
                settings.ForgetSpeed = forgetSpeed;
                return settings;
            }
        }

        /// <summary>What the module knows about this guard while playing, or null.</summary>
        public Perceiver? Perceiver
        {
            get
            {
                var host = StrandRunner.Host;
                return Application.isPlaying && host != null && PerceptionService.Of(host).TryGetPerceiver(gameObject, out var p) ? p : null;
            }
        }

        void OnEnable()
        {
            if (Application.isPlaying) PerceptionService.Of(StrandRunner.EnsureHost()).Perceiver(gameObject);
        }

        void OnDrawGizmosSelected()
        {
            var eyes = transform.position + Vector3.up * eyeHeight;
            if (sight)
            {
                Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.9f);
                Arc(eyes, primaryAngle, sightRange, true);
                Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.5f);
                Arc(eyes, Mathf.Max(primaryAngle, peripheralAngle), sightRange, true);
            }
            if (feel)
            {
                Gizmos.color = new Color(0.9f, 0.3f, 0.3f, 0.6f);
                Arc(transform.position + Vector3.up * 0.05f, 360f, feelRadius, false);
            }
            if (smell)
            {
                Gizmos.color = new Color(0.5f, 0.8f, 0.3f, 0.5f);
                Arc(transform.position + Vector3.up * 0.05f, 360f, smellRange, false);
            }
        }

        void Arc(Vector3 center, float angle, float radius, bool edges)
        {
            const int segments = 32;
            float half = angle / 2f;
            var forward = transform.forward;
            forward.y = 0;
            forward = forward.sqrMagnitude < 0.0001f ? Vector3.forward : forward.normalized;
            Vector3 Edge(float a) => Quaternion.Euler(0, a, 0) * forward * radius;
            var previous = center + Edge(-half);
            bool open = edges && angle < 360f;
            if (open) Gizmos.DrawLine(center, previous);
            for (int i = 1; i <= segments; i++)
            {
                var next = center + Edge(-half + angle * i / segments);
                Gizmos.DrawLine(previous, next);
                previous = next;
            }
            if (open) Gizmos.DrawLine(center, previous);
        }
    }
}
