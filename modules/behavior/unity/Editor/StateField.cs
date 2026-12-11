#nullable enable
using System.Collections.Generic;
using Strand.Json;
using Strand.Unity;
using Strand.Unity.Editing;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Strand.Modules.Behavior.Editing
{
    /// <summary>
    /// Inspector field for parameters with the hint "behavior-state": a text field with a menu of the
    /// states this object already uses (its Strand Agent's start state and the state nodes of its Events).
    /// Sentences show an empty state as "any state".
    /// </summary>
    [InitializeOnLoad]
    static class StateField
    {
        static StateField()
        {
            StrandFieldDrawers.Register(BehaviorIds.StateHint, Draw);
            StrandFieldDrawers.RegisterDescriber(BehaviorIds.StateHint, state => string.IsNullOrEmpty(state) ? "any state" : state);
        }

        static VisualElement Draw(StrandFieldContext c)
        {
            return StrandFieldDrawers.TextWithMenu(c, () =>
            {
                var menu = new GenericMenu();
                var states = StatesOf(c.Owner != null ? c.Owner.gameObject : null);
                foreach (var state in states)
                {
                    string s = state;
                    menu.AddItem(new GUIContent(s), Equals(c.Value, s), () => c.SetAndRedraw(s));
                }
                if (states.Count == 0) menu.AddDisabledItem(new GUIContent("No states yet: type a name, such as patrol"));
                if (c.Param.Default is { } d && d.Kind == JsonKind.String && d.AsString.Length == 0)
                {
                    menu.AddSeparator("");
                    menu.AddItem(new GUIContent("Any state"), Equals(c.Value, ""), () => c.SetAndRedraw(""));
                }
                return menu;
            }, "A state name, such as patrol, chase or search. Pick one this object already uses or type a new one.");
        }

        /// <summary>The states an object's agent and Events mention, sorted.</summary>
        internal static List<string> StatesOf(GameObject? go)
        {
            var states = new SortedSet<string>(System.StringComparer.Ordinal);
            if (go != null)
            {
                if (go.TryGetComponent<StrandAgent>(out var agent) && agent.StartState.Length > 0) states.Add(agent.StartState);
                foreach (var e in go.GetComponents<StrandEvent>())
                {
                    try { Collect(JsonValue.Parse(e.Document), states); }
                    catch (JsonParseException) { }
                }
            }
            return new List<string>(states);
        }

        static void Collect(JsonValue json, SortedSet<string> states)
        {
            if (json.Kind == JsonKind.Array)
            {
                foreach (var item in json.Items) Collect(item, states);
                return;
            }
            if (json.Kind != JsonKind.Object) return;
            string? type = json.GetString("type");
            if (type != null && type.StartsWith("behavior.state.") && json["params"] is { Kind: JsonKind.Object } p &&
                p.GetString("state") is { Length: > 0 } state)
                states.Add(state);
            foreach (var property in json.Properties) Collect(property.Value, states);
        }
    }
}
