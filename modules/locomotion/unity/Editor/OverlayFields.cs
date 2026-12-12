#nullable enable
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;

namespace Strand.Modules.Locomotion.Editing
{
    /// <summary>Inspector fields for parameters with the hint "locomotion-overlay": a text field with a menu of the character's overlays.</summary>
    [InitializeOnLoad]
    static class OverlayFields
    {
        static OverlayFields()
        {
            StrandFieldDrawers.Register(LocomotionIds.OverlayHint, Draw);
            StrandFieldDrawers.RegisterDescriber(LocomotionIds.OverlayHint, a => string.IsNullOrEmpty(a) ? "no overlay" : a);
        }

        static UnityEngine.UIElements.VisualElement Draw(StrandFieldContext c)
        {
            return StrandFieldDrawers.TextWithMenu(c, () =>
            {
                var menu = new GenericMenu();
                var go = c.Owner != null ? c.Owner.gameObject : null;
                var loco = go != null ? go.GetComponentInParent<StrandLocomotion>() : null;
                if (loco == null && go != null) loco = go.GetComponentInChildren<StrandLocomotion>();
                int count = 0;
                if (loco != null)
                    foreach (var o in loco.Overlays.list)
                    {
                        if (o == null) continue;
                        string n = o.DisplayName;
                        menu.AddItem(new GUIContent(n), Equals(c.Value, n), () => c.SetAndRedraw(n));
                        count++;
                    }
                if (count == 0) menu.AddDisabledItem(new GUIContent("No Strand Locomotion overlays here: type an overlay's name"));
                menu.AddSeparator("");
                menu.AddItem(new GUIContent("Empty (none)"), Equals(c.Value, ""), () => c.SetAndRedraw(""));
                return menu;
            }, "The name of one of the character's overlays.");
        }
    }
}
