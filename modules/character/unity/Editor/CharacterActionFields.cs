#nullable enable
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Character.Editing
{
    /// <summary>Inspector fields for parameters with the hint "character-action": a text field with a menu of the character's actions.</summary>
    [InitializeOnLoad]
    static class CharacterActionFields
    {
        static CharacterActionFields()
        {
            StrandFieldDrawers.Register(CharacterIds.ActionHint, Draw);
            StrandFieldDrawers.RegisterDescriber(CharacterIds.ActionHint, a => string.IsNullOrEmpty(a) ? "any action" : a);
        }

        static UnityEngine.UIElements.VisualElement Draw(StrandFieldContext c)
        {
            return StrandFieldDrawers.TextWithMenu(c, () =>
            {
                var menu = new GenericMenu();
                var go = c.Owner != null ? c.Owner.gameObject : null;
                var character = go != null ? go.GetComponentInParent<StrandCharacter>() : null;
                if (character == null && go != null) character = go.GetComponentInChildren<StrandCharacter>();
                var ids = ActionListGUI.IdsOf(character);
                foreach (var id in ids)
                {
                    string n = id;
                    menu.AddItem(new GUIContent(n), Equals(c.Value, n), () => c.SetAndRedraw(n));
                }
                if (ids.Count == 0) menu.AddDisabledItem(new GUIContent("No Strand Character actions here: type an action's id"));
                menu.AddSeparator("");
                menu.AddItem(new GUIContent("Empty (any)"), Equals(c.Value, ""), () => c.SetAndRedraw(""));
                return menu;
            }, "The id of one of the character's actions.");
        }
    }
}
