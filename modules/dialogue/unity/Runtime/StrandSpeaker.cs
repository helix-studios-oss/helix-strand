#nullable enable
using UnityEngine;

namespace Strand.Modules.Dialogue
{
    /// <summary>
    /// How a character shows in the dialogue box: its actor (name, color, portraits, babble) or its own
    /// name, color and portrait, the camera shot of its lines, the Animator layer of its gestures and
    /// where its bubbles float. Objects without one speak with their GameObject name.
    /// </summary>
    [AddComponentMenu("Strand/Speaker")]
    [DisallowMultipleComponent]
    public sealed class StrandSpeaker : MonoBehaviour
    {
        [Tooltip("A Dialogue Actor asset: its name, color, portraits and babble. The fields below are used without one (a name set here wins over the actor's).")]
        [SerializeField] StrandDialogueActor? actor = null;
        [Tooltip("The name in the dialogue box. Empty uses the actor's name, else the GameObject's name.")]
        [SerializeField] string displayName = "";
        [SerializeField] Color color = new Color(0.655f, 0.545f, 0.98f);
        [SerializeField] Sprite? portrait = null;
        [Tooltip("A camera shot (a Strand Shot Camera) shown while this character speaks.")]
        [SerializeField] GameObject? shot = null;
        [Tooltip("The Animator layer gestures play on (its Avatar Mask decides which bones move). Empty: the first layer that has the state.")]
        [SerializeField] string gestureLayer = "";
        [Tooltip("Height of speech bubbles above the object's pivot. 0: just above its renderers.")]
        [Min(0)] [SerializeField] float bubbleHeight = 0f;

        public StrandDialogueActor? Actor { get => actor; set => actor = value; }

        public string DisplayName
        {
            get => !string.IsNullOrEmpty(displayName) ? displayName : actor != null ? actor.DisplayName : name;
            set => displayName = value;
        }

        /// <summary>The color of its name: the actor's, else its own.</summary>
        public Color Color
        {
            get => actor != null ? actor.Color : color;
            set => color = value;
        }

        /// <summary>The usual portrait: its own, else the actor's.</summary>
        public Sprite? Portrait
        {
            get => portrait != null ? portrait : actor != null ? actor.Portrait : null;
            set => portrait = value;
        }

        public GameObject? Shot { get => shot != null ? shot : null; set => shot = value; } // an empty field is a fake null that ?? would keep
        public string GestureLayer { get => gestureLayer; set => gestureLayer = value ?? ""; }
        public float BubbleHeight { get => bubbleHeight; set => bubbleHeight = Mathf.Max(0, value); }

        /// <summary>The portrait for an expression of its actor, else the usual one.</summary>
        public Sprite? PortraitFor(string expression) =>
            (actor != null ? actor.ExpressionPortrait(expression) : null) ?? Portrait;

        /// <summary>The Speaker of a speaker object (a GameObject or a component), or null.</summary>
        public static StrandSpeaker? Of(object? speaker)
        {
            var go = GameObjectOf(speaker);
            return go != null ? go.GetComponent<StrandSpeaker>() : null;
        }

        internal static GameObject? GameObjectOf(object? obj) => obj as GameObject ?? (obj as Component)?.gameObject;
    }
}
