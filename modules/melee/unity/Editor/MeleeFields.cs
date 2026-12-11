#nullable enable
using System.Collections.Generic;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Strand.Modules.Melee.Editing
{
    /// <summary>
    /// Inspector fields for parameters with the hint "melee-attack": a text field with a menu of the
    /// attacks of the Strand Melee on the object (or its parents or children).
    /// </summary>
    [InitializeOnLoad]
    static class MeleeFields
    {
        static MeleeFields()
        {
            StrandFieldDrawers.Register(MeleeIds.AttackHint, Draw);
            StrandFieldDrawers.RegisterDescriber(MeleeIds.AttackHint, a => string.IsNullOrEmpty(a) ? "any attack" : a);
        }

        static VisualElement Draw(StrandFieldContext c)
        {
            return StrandFieldDrawers.TextWithMenu(c, () =>
            {
                var menu = new GenericMenu();
                var names = NamesOf(c.Owner != null ? c.Owner.gameObject : null);
                foreach (var name in names)
                {
                    string n = name;
                    menu.AddItem(new GUIContent(n), Equals(c.Value, n), () => c.SetAndRedraw(n));
                }
                if (names.Count == 0) menu.AddDisabledItem(new GUIContent("No Strand Melee here: type an attack's name"));
                menu.AddSeparator("");
                menu.AddItem(new GUIContent("Empty (the next in the combo, or any)"), Equals(c.Value, ""), () => c.SetAndRedraw(""));
                return menu;
            }, "The name of one of the fighter's attacks.");
        }

        static List<string> NamesOf(GameObject? go)
        {
            var names = new List<string>();
            if (go == null) return names;
            var melee = go.GetComponentInParent<StrandMelee>();
            if (melee == null) melee = go.GetComponentInChildren<StrandMelee>();
            if (melee == null) return names;
            foreach (var a in melee.Settings.Attacks)
                if (!string.IsNullOrEmpty(a.Name) && !names.Contains(a.Name)) names.Add(a.Name);
            return names;
        }
    }
}
