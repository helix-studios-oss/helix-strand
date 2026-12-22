#nullable enable
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Behavior
{
    /// <summary>
    /// Optional settings of a Behavior agent: the state it starts in and its senses. Without one, an
    /// object still works as an agent with the default senses (15 m, 120°, eyes at 1.6 m).
    /// </summary>
    [AddComponentMenu("Strand/Agent")]
    [DisallowMultipleComponent]
    public sealed class StrandAgent : MonoBehaviour
    {
        [SerializeField, Tooltip("The state the agent enters on the first frame. Empty: no state until an Event changes it.")]
        string startState = "";

        [SerializeField, Tooltip("How often its \"While in state\" Events run, in seconds. 0: every frame. -1: only when told to (Think now).")]
        float thinkEvery = 0f;

        [Header("Sight")]
        [SerializeField, Min(0f), Tooltip("How far the agent sees, in meters.")]
        float sightRange = 15f;

        [SerializeField, Range(1f, 360f), Tooltip("Field of view in degrees: 120 sees 60° to each side, 360 all around.")]
        float fieldOfView = 120f;

        [SerializeField, Tooltip("Height of the eyes above the object's position. Sight lines start there.")]
        float eyeHeight = 1.6f;

        [Header("Hearing")]
        [SerializeField, Min(0f), Tooltip("Multiplies the radius of the noises it hears: 0.5 hears half as far, 2 twice as far.")]
        float hearing = 1f;

        [Header("Debug")]
        [SerializeField, Tooltip("Shows the agent's state above it while playing.")]
        bool showState = false;

        readonly AgentSenses senses = new AgentSenses();
        GUIStyle? labelStyle;

        public string StartState { get => startState; set => startState = value ?? ""; }

        /// <summary>Seconds between thinks: 0 every frame, -1 only when told to.</summary>
        public float ThinkEvery
        {
            get => thinkEvery;
            set
            {
                thinkEvery = value;
                if (Agent is { } agent) agent.ThinkEvery = value;
            }
        }
        public float SightRange { get => sightRange; set => sightRange = Mathf.Max(0f, value); }
        public float FieldOfView { get => fieldOfView; set => fieldOfView = Mathf.Clamp(value, 1f, 360f); }
        public float EyeHeight { get => eyeHeight; set => eyeHeight = value; }
        public float Hearing { get => hearing; set => hearing = Mathf.Max(0f, value); }
        public bool ShowState { get => showState; set => showState = value; }

        /// <summary>The senses the module reads (kept in sync with the fields).</summary>
        public AgentSenses Senses
        {
            get
            {
                senses.SightRange = sightRange;
                senses.SightAngle = fieldOfView;
                senses.EyeHeight = eyeHeight;
                senses.Hearing = hearing;
                return senses;
            }
        }

        /// <summary>What the module knows about this agent while playing, or null.</summary>
        public AgentState? Agent
        {
            get
            {
                var host = StrandRunner.Host;
                return Application.isPlaying && host != null && BehaviorService.Of(host).TryGetAgent(gameObject, out var a) ? a : null;
            }
        }

        /// <summary>The current state while playing ("" if none).</summary>
        public string State => Agent?.State ?? "";

        void OnEnable()
        {
            if (!Application.isPlaying) return;
            var agent = BehaviorService.Of(StrandRunner.EnsureHost()).Agent(gameObject);
            agent.ThinkEvery = thinkEvery;
            if (agent.State.Length == 0 && !string.IsNullOrEmpty(startState)) agent.StartState = startState;
        }

        void OnValidate()
        {
            if (Application.isPlaying && Agent is { } agent) agent.ThinkEvery = thinkEvery;
        }

        void OnGUI()
        {
            if (!showState || !Application.isPlaying) return;
            string state = State;
            var cam = Camera.main;
            if (state.Length == 0 || cam == null) return;
            if (Agent is { } a && a.PlanStep >= 0 && a.PlanStep < a.Plan.Count) state += " | " + a.Plan[a.PlanStep];
            var screen = cam.WorldToScreenPoint(transform.position + Vector3.up * (eyeHeight + 0.8f));
            if (screen.z <= 0) return;
            labelStyle ??= new GUIStyle(GUI.skin.box) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
            var content = new GUIContent(state);
            var size = labelStyle.CalcSize(content);
            GUI.Box(new Rect(screen.x - size.x / 2, Screen.height - screen.y - size.y, size.x, size.y), content, labelStyle);
        }

        void OnDrawGizmosSelected()
        {
            var eyes = transform.position + Vector3.up * eyeHeight;
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
            const int segments = 24;
            float half = fieldOfView / 2f;
            Vector3 Edge(float angle) => Quaternion.Euler(0, angle, 0) * Flat(transform.forward) * sightRange;
            var previous = eyes + Edge(-half);
            if (fieldOfView < 360f) Gizmos.DrawLine(eyes, previous);
            for (int i = 1; i <= segments; i++)
            {
                var next = eyes + Edge(-half + fieldOfView * i / segments);
                Gizmos.DrawLine(previous, next);
                previous = next;
            }
            if (fieldOfView < 360f) Gizmos.DrawLine(eyes, previous);
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0;
            return v.sqrMagnitude < 0.0001f ? Vector3.forward : v.normalized;
        }
    }
}
