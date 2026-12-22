#nullable enable
using UnityEngine;

namespace Strand.Modules.Character
{
    /// <summary>Marks a prop or a piece of clothing put on a character by Attach prop or Wear, so it can come off.</summary>
    [AddComponentMenu("")]
    public sealed class StrandCharacterProp : MonoBehaviour
    {
        public GameObject? prefab;
        public bool clothes;
    }
}
