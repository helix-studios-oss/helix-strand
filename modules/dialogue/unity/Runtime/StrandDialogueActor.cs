#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Dialogue
{
    /// <summary>
    /// A character of your story, shared by every scene it appears in: its name, color, portraits for
    /// each expression and the babble its lines make while they type. Give it to a Strand Speaker.
    /// </summary>
    [CreateAssetMenu(menuName = "Strand/Dialogue Actor", fileName = "Actor", order = 120)]
    public sealed class StrandDialogueActor : ScriptableObject
    {
        [Serializable]
        public sealed class Expression
        {
            [Tooltip("The name lines use: happy, angry, surprised…")]
            public string id = "";
            public Sprite? portrait;
        }

        [Tooltip("The name in the dialogue box. Empty uses the asset's name.")]
        [SerializeField] string displayName = "";
        [TextArea(2, 4)]
        [SerializeField] string description = "";
        [SerializeField] Color color = new Color(0.655f, 0.545f, 0.98f);
        [Tooltip("The usual portrait.")]
        [SerializeField] Sprite? portrait = null;
        [Tooltip("Portraits a line can ask for by name.")]
        [SerializeField] List<Expression> expressions = new List<Expression>();

        [Header("Babble")]
        [Tooltip("Plays a sound every few letters while a line types (when the line has no voice).")]
        [SerializeField] bool babble = false;
        [Tooltip("Sounds to pick from. Empty: a short generated blip.")]
        [SerializeField] AudioClip[] babbleClips = Array.Empty<AudioClip>();
        [Range(0.3f, 3f)] [SerializeField] float babblePitch = 1f;
        [Tooltip("How much the pitch changes from one sound to the next.")]
        [Range(0f, 0.5f)] [SerializeField] float babbleVariation = 0.08f;
        [Tooltip("Letters between two sounds.")]
        [Min(1)] [SerializeField] int babbleEvery = 3;

        public string DisplayName { get => string.IsNullOrEmpty(displayName) ? name : displayName; set => displayName = value; }
        public string Description { get => description; set => description = value; }
        public Color Color { get => color; set => color = value; }
        public Sprite? Portrait { get => portrait; set => portrait = value; }
        public List<Expression> Expressions => expressions;
        public bool Babble { get => babble; set => babble = value; }
        public AudioClip[] BabbleClips { get => babbleClips; set => babbleClips = value ?? Array.Empty<AudioClip>(); }
        public float BabblePitch { get => babblePitch; set => babblePitch = value; }
        public float BabbleVariation { get => babbleVariation; set => babbleVariation = value; }
        public int BabbleEvery { get => babbleEvery; set => babbleEvery = Mathf.Max(1, value); }

        /// <summary>The portrait of an expression, or null when the actor has none by that name.</summary>
        public Sprite? ExpressionPortrait(string expression)
        {
            if (string.IsNullOrEmpty(expression)) return null;
            foreach (var e in expressions)
                if (e != null && string.Equals(e.id, expression, StringComparison.OrdinalIgnoreCase)) return e.portrait != null ? e.portrait : null;
            return null;
        }
    }
}
