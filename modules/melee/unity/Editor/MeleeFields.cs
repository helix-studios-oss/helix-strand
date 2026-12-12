#nullable enable
using System.Collections.Generic;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Strand.Modules.Melee.Editing
{
    /// <summary>
    /// Inspector fields for parameters with the hints "melee-attack" and "melee-weapon": a text field
    /// with a menu of the attacks (or weapons) of the Strand Melee on the object (or its parents or
    /// children).
    /// </summary>
    [InitializeOnLoad]
    static class MeleeFields
    {
        static MeleeFields()
        {
            StrandFieldDrawers.Register(MeleeIds.AttackHint, Draw);
            StrandFieldDrawers.RegisterDescriber(MeleeIds.AttackHint, a => string.IsNullOrEmpty(a) ? "any attack" : a);
            StrandFieldDrawers.Register(MeleeIds.WeaponHint, DrawWeapon);
            StrandFieldDrawers.RegisterDescriber(MeleeIds.WeaponHint, a => string.IsNullOrEmpty(a) ? "any weapon" : a);
        }

        static VisualElement DrawWeapon(StrandFieldContext c)
        {
            return StrandFieldDrawers.TextWithMenu(c, () =>
            {
                var menu = new GenericMenu();
                var names = WeaponsOf(c.Owner != null ? c.Owner.gameObject : null);
                foreach (var name in names)
                {
                    string n = name;
                    menu.AddItem(new GUIContent(n), Equals(c.Value, n), () => c.SetAndRedraw(n));
                }
                if (names.Count == 0) menu.AddDisabledItem(new GUIContent("No weapons here: type a weapon's name"));
                menu.AddSeparator("");
                menu.AddItem(new GUIContent("Empty (the current one, the next, or any)"), Equals(c.Value, ""), () => c.SetAndRedraw(""));
                return menu;
            }, "The name of one of the fighter's weapons.");
        }

        static StrandMelee? MeleeOf(GameObject? go)
        {
            if (go == null) return null;
            var melee = go.GetComponentInParent<StrandMelee>();
            if (melee == null) melee = go.GetComponentInChildren<StrandMelee>();
            return melee;
        }

        static List<string> WeaponsOf(GameObject? go)
        {
            var names = new List<string>();
            var melee = MeleeOf(go);
            if (melee == null) return names;
            foreach (var w in melee.Weapons.weapons)
                if (w != null && !string.IsNullOrEmpty(w.name) && !names.Contains(w.name)) names.Add(w.name);
            return names;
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
            var melee = MeleeOf(go);
            if (melee == null) return names;
            foreach (var a in melee.Settings.Attacks)
                if (!string.IsNullOrEmpty(a.Name) && !names.Contains(a.Name)) names.Add(a.Name);
            foreach (var w in melee.Weapons.weapons)
                if (w != null)
                    foreach (var a in w.attacks)
                        if (a != null && !string.IsNullOrEmpty(a.Name) && !names.Contains(a.Name)) names.Add(a.Name);
            return names;
        }
    }
}
