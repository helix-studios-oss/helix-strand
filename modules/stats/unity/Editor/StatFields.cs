#nullable enable
using System.Collections.Generic;
using Strand.Json;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Strand.Modules.Stats.Editing
{
    /// <summary>
    /// Inspector fields for parameters with the hints "stats-stat" and "stats-attribute": a text field
    /// with a menu of the stats or attributes of the Strand Stats on the object (or its parents).
    /// </summary>
    [InitializeOnLoad]
    static class StatFields
    {
        static StatFields()
        {
            StrandFieldDrawers.Register(StatsIds.StatHint, c => Draw(c, attributes: false));
            StrandFieldDrawers.Register(StatsIds.AttributeHint, c => Draw(c, attributes: true));
            StrandFieldDrawers.RegisterDescriber(StatsIds.AttributeHint, a => string.IsNullOrEmpty(a) ? "any attribute" : a);
        }

        static VisualElement Draw(StrandFieldContext c, bool attributes)
        {
            return StrandFieldDrawers.TextWithMenu(c, () =>
            {
                var menu = new GenericMenu();
                var names = NamesOf(c.Owner != null ? c.Owner.gameObject : null, attributes);
                foreach (var name in names)
                {
                    string n = name;
                    menu.AddItem(new GUIContent(n), Equals(c.Value, n), () => c.SetAndRedraw(n));
                }
                if (names.Count == 0)
                    menu.AddDisabledItem(new GUIContent(attributes ? "No Strand Stats here: type a name, such as health" : "No Strand Stats here: type a name, such as attack"));
                if (c.Param.Default is { } d && d.Kind == JsonKind.String && d.AsString.Length == 0)
                {
                    menu.AddSeparator("");
                    menu.AddItem(new GUIContent(attributes ? "Any attribute" : "None"), Equals(c.Value, ""), () => c.SetAndRedraw(""));
                }
                return menu;
            }, attributes ? "An attribute, such as health or stamina." : "A stat, such as max-health, attack or defense.");
        }

        static List<string> NamesOf(GameObject? go, bool attributes)
        {
            var names = new SortedSet<string>(System.StringComparer.Ordinal);
            var stats = go != null ? go.GetComponentInParent<StrandStats>() : null;
            if (stats != null)
            {
                if (attributes) foreach (var a in stats.AllAttributes()) { if (!string.IsNullOrEmpty(a.id)) names.Add(a.id); }
                else
                {
                    foreach (var s in stats.AllStats()) { if (!string.IsNullOrEmpty(s.id)) names.Add(s.id); }
                    var table = stats.Progression != null ? stats.Progression : stats.Class != null ? stats.Class.Progression : null;
                    if (table != null) { names.Add(table.LevelStat); names.Add(table.XpStat); }
                }
            }
            return new List<string>(names);
        }
    }
}
