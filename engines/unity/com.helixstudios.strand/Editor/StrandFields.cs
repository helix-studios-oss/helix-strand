#nullable enable
using System;
using System.Collections.Generic;
using Strand.Catalog;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Strand.Unity.Editing
{
    /// <summary>What a custom field drawer gets: the parameter, its literal value and how to change it.</summary>
    public sealed class StrandFieldContext
    {
        readonly Action<object?, bool> set;
        readonly Func<string, object?> sibling;

        internal StrandFieldContext(ParamDescriptor param, object? value, StrandEvent owner, Func<string, object?> sibling, Action<object?, bool> set)
        {
            Param = param;
            Value = value;
            Owner = owner;
            this.sibling = sibling;
            this.set = set;
        }

        public ParamDescriptor Param { get; }
        /// <summary>The literal value: a string, double, bool, list or null.</summary>
        public object? Value { get; }
        /// <summary>The Strand Event being edited.</summary>
        public StrandEvent Owner { get; }

        /// <summary>The value of another parameter of the same node.</summary>
        public object? Sibling(string name) => sibling(name);

        /// <summary>Stores a new value (undoable).</summary>
        public void Set(object? value) => set(value, false);

        /// <summary>Stores a new value and redraws the Inspector, for changes that affect other fields.</summary>
        public void SetAndRedraw(object? value) => set(value, true);
    }

    /// <summary>
    /// Custom fields for parameter hints (catalog-v0 "hint"). Modules register drawers from an
    /// <c>[InitializeOnLoad]</c> class in their Editor assembly, for example the ease picker of Tween.
    /// </summary>
    public static class StrandFieldDrawers
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<string, Func<StrandFieldContext, VisualElement>> Drawers = new Dictionary<string, Func<StrandFieldContext, VisualElement>>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<string, Func<string, string>> Describers = new Dictionary<string, Func<string, string>>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<string, Type> AssetTypes = new Dictionary<string, Type>();

        static StrandFieldDrawers()
        {
            RegisterAssetType("audio", typeof(AudioClip));
            RegisterAssetType("prefab", typeof(GameObject));
            RegisterAssetType("audio-snapshot", typeof(UnityEngine.Audio.AudioMixerSnapshot));
            Register("variable-name", VariableNameField);
            Register("tag", TagField);
            Register("scene", SceneField);
            Register("multiline", c =>
            {
                var f = new TextField { multiline = true, value = c.Value as string ?? "", isDelayed = true };
                f.style.minHeight = 40;
                f.style.whiteSpace = WhiteSpace.Normal;
                f.RegisterValueChangedCallback(e => c.Set(e.newValue));
                return f;
            });
        }

        /// <summary>Draws parameters with this hint. The drawer replaces the default field (the ƒ Signal button stays).</summary>
        public static void Register(string hint, Func<StrandFieldContext, VisualElement> drawer) => Drawers[hint] = drawer;

        /// <summary>Shows text values with this hint in sentence titles, for example "&lt;Keyboard&gt;/space" as "Space".</summary>
        public static void RegisterDescriber(string hint, Func<string, string> describe) => Describers[hint] = describe;

        /// <summary>Restricts asset fields with this hint to a type, for example "audio" to AudioClip.</summary>
        public static void RegisterAssetType(string hint, Type type) => AssetTypes[hint] = type;

        internal static Func<StrandFieldContext, VisualElement>? DrawerFor(string? hint) =>
            hint != null && Drawers.TryGetValue(hint, out var d) ? d : null;

        internal static string Describe(string? hint, string text) =>
            hint != null && Describers.TryGetValue(hint, out var d) ? d(text) : text;

        internal static Type? AssetTypeFor(string? hint) => hint != null && AssetTypes.TryGetValue(hint, out var t) ? t : null;

        /// <summary>A text field with a ▾ button that offers values from a menu.</summary>
        public static VisualElement TextWithMenu(StrandFieldContext c, Func<GenericMenu> buildMenu, string? tooltip = null)
        {
            var row = StrandEditorStyles.Row();
            var text = new TextField { value = c.Value as string ?? "", isDelayed = true, tooltip = tooltip ?? "" };
            text.style.flexGrow = 1;
            text.RegisterValueChangedCallback(e => c.Set(e.newValue));
            row.Add(text);
            Button? button = null;
            button = StrandEditorStyles.IconButton("chevron-down", "Choose", () => buildMenu().DropDown(button!.worldBound));
            row.Add(button);
            return row;
        }

        static VisualElement VariableNameField(StrandFieldContext c)
        {
            return TextWithMenu(c, () =>
            {
                var menu = new GenericMenu();
                string scope = c.Sibling("scope") as string ?? "global";
                var names = new SortedDictionary<string, string>();
                if (scope == "local")
                {
                    foreach (var locals in c.Owner.GetComponents<StrandLocalVariables>())
                        foreach (var v in locals.Variables) if (!string.IsNullOrEmpty(v.name)) names[v.name] = v.type.ToString();
                }
                else
                {
                    foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(StrandGlobalVariables)))
                    {
                        var asset = AssetDatabase.LoadAssetAtPath<StrandGlobalVariables>(AssetDatabase.GUIDToAssetPath(guid));
                        if (asset == null) continue;
                        foreach (var v in asset.Variables) if (!string.IsNullOrEmpty(v.name)) names[v.name] = v.type.ToString();
                    }
                }
                foreach (var pair in names)
                {
                    string name = pair.Key;
                    menu.AddItem(new GUIContent($"{name}   ({pair.Value})"), Equals(c.Value, name), () => c.SetAndRedraw(name));
                }
                if (names.Count == 0)
                    menu.AddDisabledItem(new GUIContent(scope == "local"
                        ? "No Local Variables on this object yet"
                        : "No Global Variables asset yet (Assets > Create > Strand > Global Variables)"));
                return menu;
            }, "The variable's name. ▾ lists the variables declared in Local Variables or Global Variables.");
        }

        static VisualElement TagField(StrandFieldContext c)
        {
            var choices = new List<string> { "Any tag" };
            choices.AddRange(UnityEditorInternal.InternalEditorUtility.tags);
            string current = c.Value as string ?? "";
            var field = new DropdownField(choices, Math.Max(0, current.Length == 0 ? 0 : choices.IndexOf(current)));
            field.RegisterValueChangedCallback(e => c.SetAndRedraw(e.newValue == "Any tag" ? "" : e.newValue));
            return field;
        }

        static VisualElement SceneField(StrandFieldContext c)
        {
            return TextWithMenu(c, () =>
            {
                var menu = new GenericMenu();
                foreach (var scene in EditorBuildSettings.scenes)
                {
                    string name = System.IO.Path.GetFileNameWithoutExtension(scene.path);
                    menu.AddItem(new GUIContent(name), Equals(c.Value, name), () => c.SetAndRedraw(name));
                }
                if (EditorBuildSettings.scenes.Length == 0) menu.AddDisabledItem(new GUIContent("No scenes in the build list"));
                return menu;
            }, "The scene's name, as listed in the build's scene list.");
        }
    }
}
