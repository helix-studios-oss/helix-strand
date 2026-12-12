#nullable enable
using Strand.Modules.Character;
using Strand.Modules.Input;
using Strand.Unity;
using UnityEngine;

namespace Strand.Modules.Interaction
{
    /// <summary>
    /// Lets the Strand Character next to it use Strand Interactives: it picks what is in focus, and the interact
    /// button uses it (walk there, turn, reach, press, pull, pick up, sit, take cover, push). The hands reach with IK
    /// on a humanoid, and what it carries rides in its hands.
    /// </summary>
    [RequireComponent(typeof(StrandCharacter))]
    [DefaultExecutionOrder(150)]
    [DisallowMultipleComponent]
    [AddComponentMenu("Strand/Strand Interactor")]
    [Icon("Packages/com.helixstudios.strand.interaction/Editor/StrandIcons/strand-interaction.png")]
    public sealed class StrandInteractor : MonoBehaviour
    {
        [SerializeField] InteractorInput input = new InteractorInput();
        [SerializeField] InteractorHands hands = new InteractorHands();
        [SerializeField] InteractorFocus focus = new InteractorFocus();

        StrandCharacter? character;
        StrandLimbIK? ik;
        Animator? ikAnimator;
        bool interactHeld;
        StrandInteractive? carried;
        InteractionHand carriedHand;
        Transform? carriedHome;
        StrandInteractive? seat;
        GUIStyle? promptStyle;

        public InteractorInput Input => input;
        public InteractorHands Hands => hands;
        public InteractorFocus Focus => focus;

        public StrandCharacter Character => character != null ? character : character = GetComponent<StrandCharacter>();

        /// <summary>The module's state of this character while playing.</summary>
        public Interactor? State
        {
            get
            {
                var host = StrandRunner.Host;
                return host != null && InteractionService.Of(host).TryGet(gameObject, out var i) ? i : null;
            }
        }

        /// <summary>What it carries while playing, or null.</summary>
        public StrandInteractive? Carried => carried;

        void OnEnable()
        {
            if (Application.isPlaying) StrandRunner.EnsureHost();
        }

        void OnDisable() => SetSeat(null);

        void Update()
        {
            var host = StrandRunner.Host;
            if (host == null) return;
            if (Character.PlayerControlled && Pressed(input.interact, ref interactHeld))
                InteractionService.Of(host).Interact(gameObject);
        }

        static bool Pressed(string binding, ref bool held)
        {
            if (string.IsNullOrEmpty(binding)) return false;
            bool now = InputBinding.IsHeld(binding);
            bool pressed = now && !held;
            held = now;
            return pressed;
        }

        Animator? FindAnimator() => hands.animator != null ? hands.animator : Character.Animation.FindAnimator(Character);

        Transform? HandBone(InteractionHand hand)
        {
            var animator = FindAnimator();
            if (animator == null || !animator.isHuman) return null;
            return animator.GetBoneTransform(hand == InteractionHand.Left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        }

        // ---- carrying (called by the module's world)

        internal void Take(StrandInteractive item, InteractionHand hand)
        {
            if (carried != null && carried != item) PutDown(carried, carried.transform.position, transform.forward);
            carried = item;
            carriedHand = hand;
            carriedHome = item.transform.parent;
            item.SetCarried(gameObject);
            var t = item.transform;
            if (item.Type is InteractivePick pick && HandBone(hand == InteractionHand.Left ? InteractionHand.Left : InteractionHand.Right) is Transform bone)
            {
                t.SetParent(bone, false);
                t.localPosition = pick.gripOffset;
                t.localRotation = Quaternion.Euler(pick.gripRotation);
                return;
            }
            var holdAt = item.Type is InteractiveCarry c ? c.holdAt : new Vector3(0f, 1f, 0.4f);
            var turn = Quaternion.Inverse(transform.rotation) * t.rotation;
            t.SetParent(transform, false);
            // Its middle (where the hands are) goes to the hold point; it keeps its turn against the character.
            t.localRotation = turn;
            t.localPosition = holdAt - transform.InverseTransformVector(item.Middle() - t.position);
        }

        internal void PutDown(StrandInteractive item, Vector3 at, Vector3 forward)
        {
            var t = item.transform;
            var yaw = Quaternion.Inverse(Quaternion.LookRotation(Flat(transform.forward))) * t.rotation;
            t.SetParent(carriedHome, true);
            var flat = Flat(forward);
            t.rotation = Quaternion.LookRotation(flat) * yaw;
            t.position = at;
            // Settle it on what is below (its lowest point on the ground).
            var bounds = Bounds(item);
            float lift = t.position.y - bounds.min.y;
            var from = new Vector3(at.x, at.y + 1.5f, at.z);
            if (Physics.Raycast(from, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore))
                t.position = new Vector3(at.x, hit.point.y + lift + 0.005f, at.z);
            item.SetCarried(null);
            if (carried == item)
            {
                carried = null;
                carriedHome = null;
            }
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-8f ? v.normalized : Vector3.forward;
        }

        static Bounds Bounds(StrandInteractive item)
        {
            var renderers = item.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(item.transform.position, Vector3.zero);
            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        // ---- the hands, after the Animator and before the IK solve

        void LateUpdate()
        {
            var who = State;
            if (who == null) return;
            var run = who.Current;
            var item = run != null ? Interactive(run.Item) : null;

            // Seats: the Animator bool while sitting.
            SetSeat(run != null && run.Phase == InteractionPhase.Holding && item != null && item.Type is InteractiveSeat ? item : null);
            if (run != null && run.Phase == InteractionPhase.Holding && item != null && item.Type is InteractiveWheel) item.Spin(Time.deltaTime);

            if (carried != null && (who.Carrying == null || !ReferenceEquals(who.Carrying.Object, carried.gameObject)))
                PutDown(carried, carried.transform.position, transform.forward); // the module let go of it some other way

            if (!hands.enabled) return;
            var limbs = Limbs();
            if (limbs == null) return;

            if (run != null && item != null && run.Hand != InteractionHand.None && run.Phase >= InteractionPhase.Reaching)
            {
                float w = (float)run.Reach;
                Reach(limbs, item, run.Hand, w);
                limbs.SetLook(item.Middle(), 0.6f * w);
            }
            else if (carried != null && carried.Type is InteractiveCarry)
            {
                Reach(limbs, carried, InteractionHand.Both, 1f);
            }
        }

        void Reach(StrandLimbIK limbs, StrandInteractive item, InteractionHand hand, float weight)
        {
            if (weight <= 0f) return;
            var right = transform.right;
            bool two = hand == InteractionHand.Both;
            if (hand == InteractionHand.Left || two) Goal(limbs, item, true, right, two, weight);
            if (hand == InteractionHand.Right || two) Goal(limbs, item, false, right, two, weight);
        }

        void Goal(StrandLimbIK limbs, StrandInteractive item, bool left, Vector3 right, bool two, float weight)
        {
            var effector = left ? Effector.LeftHand : Effector.RightHand;
            item.HandTarget(left, right, two, out var position, out var rotation, out bool hasRotation);
            limbs.SetGoal(effector, position, rotation, weight, hasRotation ? weight * hands.rotation : 0f);
            var hint = hands.elbowHint;
            if (left) hint.x = -hint.x;
            limbs.SetHint(effector, transform.TransformPoint(hint + Vector3.up * 1.3f));
        }

        StrandLimbIK? Limbs()
        {
            var animator = FindAnimator();
            if (animator == null || !animator.isHuman) return null;
            if (ik == null || ikAnimator != animator)
            {
                ikAnimator = animator;
                if (!animator.TryGetComponent(out ik)) ik = animator.gameObject.AddComponent<StrandLimbIK>();
            }
            return ik != null && ik.Ready ? ik : null;
        }

        static StrandInteractive? Interactive(Interactive item)
        {
            var go = UnityCharacterWorld.GameObjectOf(item.Object);
            return go != null && go.TryGetComponent<StrandInteractive>(out var i) ? i : null;
        }

        void SetSeat(StrandInteractive? now)
        {
            if (now == seat) return;
            var animator = FindAnimator();
            if (seat != null && seat.Type is InteractiveSeat was && animator != null) SetBool(animator, was.sitParameter, false);
            seat = now;
            if (seat != null && seat.Type is InteractiveSeat s && animator != null) SetBool(animator, s.sitParameter, true);
        }

        static void SetBool(Animator animator, string name, bool value)
        {
            if (string.IsNullOrEmpty(name)) return;
            foreach (var p in animator.parameters)
                if (p.name == name && p.type == AnimatorControllerParameterType.Bool)
                {
                    animator.SetBool(p.nameHash, value);
                    return;
                }
        }

        // ---- a quick prompt for prototypes

        void OnGUI()
        {
            if (!focus.showPrompt || !Character.PlayerControlled) return;
            var who = State;
            if (who == null) return;
            string text;
            if (who.Current is InteractionRun run)
            {
                if (!run.Item.Holds || run.Phase != InteractionPhase.Holding) return;
                text = run.Item.Kind == InteractionKind.Seat ? "Stand up" : "Let go";
            }
            else if (who.Focus != null) text = who.Focus.VerbOrDefault;
            else if (who.Carrying != null) text = "Put down";
            else return;
            promptStyle ??= new GUIStyle(GUI.skin.box) { fontSize = 18, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(14, 14, 8, 8) };
            var content = new GUIContent(string.IsNullOrEmpty(focus.promptKey) ? text : $"[{focus.promptKey}]  {text}");
            var size = promptStyle.CalcSize(content);
            GUI.Box(new Rect((Screen.width - size.x) / 2f, Screen.height * 0.78f, size.x, size.y), content, promptStyle);
        }

        void OnDrawGizmosSelected()
        {
            var who = Application.isPlaying ? State : null;
            if (who?.Focus == null) return;
            Gizmos.color = new Color(0.98f, 0.75f, 0.14f, 0.9f);
            Gizmos.DrawLine(transform.position + Vector3.up, StrandCharacter.V(who.Focus.Position));
        }
    }
}
