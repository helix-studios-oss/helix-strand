#nullable enable
using System.Collections.Generic;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Quests.Editing
{
    /// <summary>
    /// The quest Inspector: the usual fields plus warnings (and fixes) for a quest outside a Resources
    /// folder, a quest id used twice and task ids used twice.
    /// </summary>
    [CustomEditor(typeof(StrandQuest))]
    sealed class StrandQuestEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            var quest = (StrandQuest)target;
            string path = AssetDatabase.GetAssetPath(quest);
            if (!string.IsNullOrEmpty(path) && !StrandResourceAssets.IsInResources(path))
            {
                EditorGUILayout.HelpBox("Strand loads quests from Resources folders while playing. Quests outside one work only when a scene references them.", MessageType.Warning);
                if (GUILayout.Button("Move to Assets/Resources/Quests"))
                    StrandResourceAssets.MoveToResources(quest, "Quests");
                EditorGUILayout.Space();
            }
            if (QuestFields.Quests().TryGetValue(quest.Id, out var other) && other != quest)
                EditorGUILayout.HelpBox($"The quest {other.name} already uses the id '{quest.Id}'. Give each quest its own id.", MessageType.Error);
            var seen = new HashSet<string>();
            foreach (var t in quest.Tasks)
            {
                if (!string.IsNullOrEmpty(t.id) && !seen.Add(t.id))
                    EditorGUILayout.HelpBox($"Two tasks use the id '{t.id}'. Only the first one counts.", MessageType.Error);
                // seen holds the tasks above this one: a parent has to be one of them.
                if (!string.IsNullOrEmpty(t.parent) && (t.parent == t.id || !seen.Contains(t.parent)))
                    EditorGUILayout.HelpBox($"The task '{t.id}' names '{t.parent}' as its parent, but no task above it has that id. It counts as a task of the quest.", MessageType.Warning);
            }
            DrawDefaultInspector();
        }
    }
}
