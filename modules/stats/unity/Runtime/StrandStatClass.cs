#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace Strand.Modules.Stats
{
    /// <summary>
    /// A class: the stats and attributes a kind of character starts with (warrior, mage, goblin). Several
    /// Strand Stats share one; each can replace any entry (a trait) or add its own.
    /// </summary>
    [CreateAssetMenu(menuName = "Strand/Stats/Class", fileName = "Class")]
    public sealed class StrandStatClass : ScriptableObject
    {
        [Tooltip("The name shown in UI, such as Warrior.")]
        [SerializeField] string displayName = "";

        [TextArea, SerializeField] string description = "";

        [SerializeField] List<StrandStats.StatEntry> stats = new List<StrandStats.StatEntry>
        {
            new StrandStats.StatEntry("max-health", 100f),
        };

        [SerializeField] List<StrandStats.AttributeEntry> attributes = new List<StrandStats.AttributeEntry>
        {
            new StrandStats.AttributeEntry("health", "max-health"),
        };

        [Tooltip("Optional: levels from experience.")]
        [SerializeField] StrandProgression? progression = null;

        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public string Description => description;
        public List<StrandStats.StatEntry> Stats => stats;
        public List<StrandStats.AttributeEntry> Attributes => attributes;
        public StrandProgression? Progression { get => progression; set => progression = value; }
    }
}
