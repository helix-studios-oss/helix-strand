using Strand.Modules.Camera;
using Strand.Modules.Character;
using Strand.Unity;
using UnityEngine;

/// <summary>
/// Demo helper: while the camera shows <see cref="shot"/> (a first person shot), the character faces where the camera
/// looks, so the body turns with the view and WASD walks relative to it; <see cref="head"/> shrinks away so the camera
/// at the eyes never sees its inside, and the hands come up in front of the camera, swinging with the walk and the run.
/// With any other shot it uses its
/// own Rotation, its head and its animated arms again.
/// </summary>
[RequireComponent(typeof(StrandCharacter))]
public sealed class StrandDemoFirstPersonBody : MonoBehaviour
{
    public StrandShotCamera shot;

    [Tooltip("Shrunk away while the first person view is shown.")]
    public Transform head;

    [Tooltip("Raise the hands in front of the camera (with IK) while the first person view is shown.")]
    public bool showHands = true;

    [Tooltip("Where the right hand goes, from the camera: right, up, forward. The left hand mirrors it.")]
    public Vector3 handOffset = new Vector3(0.2f, -0.24f, 0.42f);

    [Tooltip("Degrees the hands turn from palms down, fingers along the view (y and z mirror for the left hand).")]
    public Vector3 handTurn = new Vector3(-10, -15, -45);

    [Tooltip("How much of the animation's arm swing (walking, running) the raised hands keep. 0: they stay still.")]
    [Range(0f, 1.5f)] public float swing = 0.7f;

    StrandCharacter character;
    CharacterRotation own;
    Vector3 headScale = Vector3.one;
    bool atEyes;
    float hands;
    // Where each animated hand is on average (left, right), in the character's space: the swing is the rest.
    readonly Vector3[] rest = new Vector3[2];
    bool restKnown;

    void Awake()
    {
        character = GetComponent<StrandCharacter>();
        if (head != null) headScale = head.localScale;
        var animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.gameObject.AddComponent<Hands>().body = this;
    }

    void Update()
    {
        var host = StrandRunner.Host;
        var service = host != null ? CameraService.Of(host) : null;
        var current = service?.Current;
        bool firstPerson = shot != null && current != null && current.Object is GameObject go && go == shot.gameObject;
        // Gone once the camera arrives at the eyes, back as soon as it leaves them.
        atEyes = firstPerson && !service.IsBlending;
        if (head != null) head.localScale = atEyes ? headScale * 0.001f : headScale;
        if (firstPerson == (own != null)) return;
        if (firstPerson)
        {
            own = character.Rotation;
            character.Rotation = new RotationCamera();
        }
        else
        {
            character.Rotation = own;
            own = null;
        }
    }

    void PlaceHands(Animator animator)
    {
        hands = Mathf.MoveTowards(hands, showHands && atEyes ? 1 : 0, Time.deltaTime * 4);
        var view = Camera.main != null ? Camera.main.transform : null;
        if (hands <= 0 || view == null)
        {
            restKnown = false;
            return;
        }
        for (int side = -1; side <= 1; side += 2)
        {
            var goal = side > 0 ? AvatarIKGoal.RightHand : AvatarIKGoal.LeftHand;
            // Before any Set: where the animation puts the hand this frame.
            var animated = transform.InverseTransformPoint(animator.GetIKPosition(goal));
            int i = side > 0 ? 1 : 0;
            rest[i] = restKnown ? Vector3.Lerp(rest[i], animated, Time.deltaTime * 1.5f) : animated;
            var sway = transform.TransformVector(animated - rest[i]) * swing;
            animator.SetIKPositionWeight(goal, hands);
            animator.SetIKRotationWeight(goal, hands);
            animator.SetIKPosition(goal, view.TransformPoint(new Vector3(handOffset.x * side, handOffset.y, handOffset.z)) + sway);
            // A hand's IK rotation is the T-pose's: fingers out to its side. Turn them forward, then by handTurn.
            animator.SetIKRotation(goal, view.rotation * Quaternion.Euler(handTurn.x, handTurn.y * side, handTurn.z * side) * Quaternion.Euler(0, -90 * side, 0));
        }
        restKnown = true;
    }

    /// <summary>Unity sends the IK callback to the Animator's own GameObject.</summary>
    sealed class Hands : MonoBehaviour
    {
        public StrandDemoFirstPersonBody body;
        void OnAnimatorIK(int layer)
        {
            if (body != null && layer == 0) body.PlaceHands(GetComponent<Animator>());
        }
    }
}
