#nullable enable
using System.Collections.Generic;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Strand.Modules.Quests.Editing
{
    /// <summary>
    /// Inspector fields for the hints "quest" (a menu of quest assets) and "quest-task" (a menu of the
    /// tasks of the quest picked in the same node). Sentences show titles instead of ids.
    /// </summary>
    [InitializeOnLoad]
    static class QuestFields
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static Dictionary<string, StrandQuest>? cache;

        static QuestFields()
        {
            StrandFieldDrawers.Register(QuestIds.QuestHint, DrawQuest);
            StrandFieldDrawers.RegisterDescriber(QuestIds.QuestHint, DescribeQuest);
            StrandFieldDrawers.Register(QuestIds.TaskHint, DrawTask);
            StrandFieldDrawers.RegisterDescriber(QuestIds.TaskHint, DescribeTask);
            EditorApplication.projectChanged += () => cache = null;
        }

        /// <summary>Every quest asset in the project by id (the first one wins when two share an id).</summary>
        internal static Dictionary<string, StrandQuest> Quests()
        {
            if (cache != null) return cache;
            cache = new Dictionary<string, StrandQuest>();
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(StrandQuest)))
            {
                var asset = AssetDatabase.LoadAssetAtPath<StrandQuest>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null && !string.IsNullOrEmpty(asset.Id) && !cache.ContainsKey(asset.Id)) cache[asset.Id] = asset;
            }
            return cache;
        }

        static string DescribeQuest(string id)
        {
            if (string.IsNullOrEmpty(id)) return "any quest";
            return Quests().TryGetValue(id, out var quest) ? quest.Title : id;
        }

        static string DescribeTask(string id)
        {
            if (string.IsNullOrEmpty(id)) return "any task";
            // A describer sees only the text, so look the id up in every quest.
            foreach (var quest in Quests().Values)
                foreach (var t in quest.Tasks)
                    if (t.id == id) return string.IsNullOrEmpty(t.title) ? id : t.title;
            return id;
        }

        static VisualElement DrawQuest(StrandFieldContext c)
        {
            return StrandFieldDrawers.TextWithMenu(c, () =>
            {
                var menu = new GenericMenu();
                var quests = new List<StrandQuest>(Quests().Values);
                quests.Sort((a, b) => string.Compare(a.Title, b.Title, System.StringComparison.OrdinalIgnoreCase));
                foreach (var quest in quests)
                {
                    string id = quest.Id;
                    menu.AddItem(new GUIContent($"{quest.Title}   ({id})"), Equals(c.Value, id), () => c.SetAndRedraw(id));
                }
                if (quests.Count == 0)
                    menu.AddDisabledItem(new GUIContent("No quests yet: Assets > Create > Strand > Quest"));
                menu.AddSeparator("");
                menu.AddItem(new GUIContent("New quest…"), false, () =>
                {
                    var quest = StrandResourceAssets.Create<StrandQuest>("Quests", "New Quest", "Save the quest in a Resources folder so Strand finds it while playing.");
                    if (quest == null) return;
                    var so = new SerializedObject(quest);
                    so.FindProperty("id").stringValue = StrandQuest.IdFrom(quest.name);
                    so.ApplyModifiedPropertiesWithoutUndo();
                    AssetDatabase.SaveAssets();
                    cache = null;
                    c.SetAndRedraw(quest.Id);
                    Selection.activeObject = quest;
                });
                return menu;
            }, "The quest's id. Pick one from the menu or type it.");
        }

        static VisualElement DrawTask(StrandFieldContext c)
        {
            return StrandFieldDrawers.TextWithMenu(c, () =>
            {
                var menu = new GenericMenu();
                string questId = c.Sibling("quest") as string ?? "";
                if (Quests().TryGetValue(questId, out var quest))
                {
                    foreach (var t in quest.Tasks)
                    {
                        if (string.IsNullOrEmpty(t.id)) continue;
                        string id = t.id;
                        string title = string.IsNullOrEmpty(t.title) ? id : t.title;
                        string count = t.required > 1 ? $" ×{t.required}" : "";
                        menu.AddItem(new GUIContent($"{title}{count}   ({id})"), Equals(c.Value, id), () => c.SetAndRedraw(id));
                    }
                    if (quest.Tasks.Count == 0) menu.AddDisabledItem(new GUIContent($"{quest.Title} has no tasks yet"));
                    menu.AddSeparator("");
                    menu.AddItem(new GUIContent("Edit " + quest.Title + "…"), false, () => Selection.activeObject = quest);
                }
                else
                {
                    menu.AddDisabledItem(new GUIContent(string.IsNullOrEmpty(questId) ? "Pick a quest first" : $"No quest asset has the id '{questId}'"));
                }
                return menu;
            }, "The task's id within the quest. Pick the quest first, then the task.");
        }
    }
}
