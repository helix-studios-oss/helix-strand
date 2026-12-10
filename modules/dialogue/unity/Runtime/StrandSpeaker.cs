#nullable enable
using UnityEngine;

namespace Strand.Modules.Dialogue
{
    /// <summary>
    /// How a character shows in the dialogue box: its name, the color of its name tag and a portrait.
    /// Objects without one speak with their GameObject name.
    /// </summary>
    [AddComponentMenu("Strand/Speaker")]
    [DisallowMultipleComponent]
    public sealed class StrandSpeaker : MonoBehaviour
    {
        [Tooltip("The name in the dialogue box. Empty uses the GameObject's name.")]
        [SerializeField] string displayName = "";
        [SerializeField] Color color = new Color(0.655f, 0.545f, 0.98f);
        [SerializeField] Sprite? portrait = null;

        public string DisplayName
        {
            get => string.IsNullOrEmpty(displayName) ? name : displayName;
            set => displayName = value;
        }

        public Color Color
        {
            get => color;
            set => color = value;
        }

        public Sprite? Portrait
        {
            get => portrait;
            set => portrait = value;
        }
    }
}
