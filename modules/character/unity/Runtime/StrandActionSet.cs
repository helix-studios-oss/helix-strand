#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Character
{
    /// <summary>
    /// A reusable set of character actions (Movement: dodge, roll, slide, prone, stroll; Gestures: wave, open,
    /// idle gestures…). Add it to the Actions section of any Strand Character; the player and NPCs can share it.
    /// </summary>
    [CreateAssetMenu(menuName = "Strand/Character Action Set", fileName = "Action Set", order = 120)]
    [Icon("Packages/com.helixstudios.strand.character/Editor/StrandIcons/strand-action-set.png")]
    public sealed class StrandActionSet : ScriptableObject
    {
        [TextArea(1, 3)] public string description = "";

        [SerializeReference] public List<CharacterActionType> actions = new List<CharacterActionType>();

        public CharacterIdles idle = new CharacterIdles();
    }
}
