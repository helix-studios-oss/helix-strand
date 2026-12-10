#nullable enable
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Inventory.Editing
{
    /// <summary>
    /// The item Inspector: the usual fields plus a warning (and a fix) when the item is not in a
    /// Resources folder or shares its id with another item.
    /// </summary>
    [CustomEditor(typeof(StrandItem))]
    sealed class StrandItemEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            var item = (StrandItem)target;
            string path = AssetDatabase.GetAssetPath(item);
            if (!string.IsNullOrEmpty(path) && !StrandResourceAssets.IsInResources(path))
            {
                EditorGUILayout.HelpBox("Strand loads items from Resources folders while playing. Items outside one work only when a scene references them.", MessageType.Warning);
                if (GUILayout.Button("Move to Assets/Resources/Items"))
                    StrandResourceAssets.MoveToResources(item, "Items");
                EditorGUILayout.Space();
            }
            if (ItemField.Items().TryGetValue(item.Id, out var other) && other != item)
                EditorGUILayout.HelpBox($"The item {other.name} already uses the id '{item.Id}'. Give each item its own id.", MessageType.Error);
            DrawDefaultInspector();
        }
    }
}
