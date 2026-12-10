#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Strand.Catalog;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Strand.Unity.Editing
{
    /// <summary>Colors, spacing and small builders shared by Strand's Editor UI. Works in the dark and light themes.</summary>
    public static class StrandEditorStyles
    {
        public static bool Dark => EditorGUIUtility.isProSkin;

        public static Color Card => Dark ? Hex("#2E2E34") : Hex("#E6E6EC");
        public static Color CardHover => Dark ? Hex("#36363E") : Hex("#DCDCE5");
        public static Color CardBody => Dark ? Hex("#28282D") : Hex("#EEEEF3");
        public static Color Nested => Dark ? Hex("#232327") : Hex("#F3F3F7");
        public static Color Bar => Dark ? Hex("#26262B") : Hex("#E9E9EF");
        public static Color BarHover => Dark ? Hex("#30303A") : Hex("#DEDEE8");
        public static Color Border => Dark ? Hex("#3A3A44") : Hex("#C9C9D3");
        public static Color Hover => Dark ? Hex("#3A3450") : Hex("#D8D0F2");
        public static Color Text => Dark ? Hex("#E4E4EA") : Hex("#1F1F24");
        public static Color Muted => Dark ? Hex("#9A9AA6") : Hex("#62626E");
        public static Color Brand => Hex("#5B3FB0");
        public static Color BrandLight => Hex("#A78BFA");
        public static Color Running => Dark ? Hex("#4ADE80") : Hex("#15803D");
        public static Color RunningCard => Dark ? Hex("#1F3A2A") : Hex("#CDEFD9");
        public static Color PausedCard => Dark ? Hex("#4A3418") : Hex("#FBE3C4");
        public static Color Problem => Dark ? Hex("#FB923C") : Hex("#C2410C");
        public static Color Danger => Dark ? Hex("#F87171") : Hex("#B91C1C");

        /// <summary>Rich-text colors of the values in sentence titles.</summary>
        public static string ValueHex => Dark ? "#C4B5FD" : "#5B3FB0";
        public static string SignalHex => Dark ? "#7DD3FC" : "#0369A1";
        public static string ObjectHex => Dark ? "#FCD34D" : "#A16207";
        public static string MissingHex => Dark ? "#F87171" : "#B91C1C";
        public static string MutedHex => Dark ? "#9A9AA6" : "#62626E";

        public static Color Accent(NodeKind kind) => kind switch
        {
            NodeKind.Trigger => Hex("#F5B040"),
            NodeKind.Instruction => Hex("#A78BFA"),
            NodeKind.Condition => Hex("#4ADE80"),
            _ => Hex("#60A5FA"),
        };

        public static string KindIcon(NodeKind kind) => kind switch
        {
            NodeKind.Trigger => "zap",
            NodeKind.Instruction => "list-ordered",
            NodeKind.Condition => "list-checks",
            _ => "square-function",
        };

        public static string KindName(NodeKind kind) => kind switch
        {
            NodeKind.Trigger => "Trigger",
            NodeKind.Instruction => "Instruction",
            NodeKind.Condition => "Condition",
            _ => "Signal",
        };

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<string, string> CoreCategoryColors = new Dictionary<string, string>
        {
            ["lifecycle"] = "#F5B040", ["event"] = "#F5B040", ["control"] = "#A78BFA", ["variables"] = "#60A5FA",
            ["debug"] = "#94A3B8", ["logic"] = "#4ADE80", ["compare"] = "#4ADE80", ["math"] = "#38BDF8",
            ["text"] = "#38BDF8", ["args"] = "#38BDF8", ["time"] = "#38BDF8",
        };

        /// <summary>The icon color of a node: its category color in core, its module's color elsewhere.</summary>
        public static Color NodeColor(NodeDescriptor d)
        {
            string hex = d.Module == "core" && CoreCategoryColors.TryGetValue(d.Category, out var c) ? c
                : StrandModules.Find(d.Module)?.Color ?? HashColor(d.Module);
            return ForTheme(Hex(hex));
        }

        /// <summary>Darkens a bright color for the light theme.</summary>
        public static Color ForTheme(Color c) => Dark ? c : Color.Lerp(c, Color.black, 0.32f);

        static string HashColor(string s)
        {
            string[] palette = { "#F472B6", "#22D3EE", "#FB923C", "#4ADE80", "#FACC15", "#818CF8", "#2DD4BF" };
            int h = 0;
            foreach (char ch in s) h = h * 31 + ch;
            return palette[Math.Abs(h) % palette.Length];
        }

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

        public static string ToHex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

        /// <summary>"core.control.if@1" → "Control".</summary>
        public static string Category(NodeDescriptor d) => Nicify(d.Category);

        /// <summary>"left-shift", "moveSpeed" or "seconds" → "Left shift", "Move speed", "Seconds".</summary>
        public static string Nicify(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (c == '-' || c == '_') { sb.Append(' '); continue; }
                if (i > 0 && char.IsUpper(c) && char.IsLower(name[i - 1])) { sb.Append(' '); sb.Append(char.ToLowerInvariant(c)); continue; }
                sb.Append(c);
            }
            string s = sb.ToString();
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        public static string Title(string s) => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s);

        /// <summary>Converts an element's bounds to screen coordinates, for dropdown windows.</summary>
        public static Rect ToScreen(VisualElement element)
        {
            var bounds = element.worldBound;
            var window = EditorWindow.mouseOverWindow ?? EditorWindow.focusedWindow;
            var origin = window != null ? window.position.position : Vector2.zero;
            return new Rect(origin + bounds.position, bounds.size);
        }

        public static void Border4(IStyle style, float width, Color color)
        {
            style.borderLeftWidth = style.borderRightWidth = style.borderTopWidth = style.borderBottomWidth = width;
            style.borderLeftColor = style.borderRightColor = style.borderTopColor = style.borderBottomColor = color;
        }

        public static void Radius(IStyle style, float r)
        {
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = r;
        }

        public static void Padding(IStyle style, float h, float v)
        {
            style.paddingLeft = style.paddingRight = h;
            style.paddingTop = style.paddingBottom = v;
        }

        public static void Margin(IStyle style, float h, float v)
        {
            style.marginLeft = style.marginRight = h;
            style.marginTop = style.marginBottom = v;
        }

        public static VisualElement Row()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            return row;
        }

        /// <summary>A small rounded label, for counts and states.</summary>
        public static Label Chip(string text, Color color, bool filled = false)
        {
            var chip = new Label(text);
            chip.style.fontSize = 10;
            chip.style.unityFontStyleAndWeight = FontStyle.Bold;
            Padding(chip.style, 5, 1);
            Radius(chip.style, 7);
            chip.style.marginLeft = 4;
            chip.style.unityTextAlign = TextAnchor.MiddleCenter;
            if (filled)
            {
                chip.style.backgroundColor = color;
                chip.style.color = Color.white;
            }
            else
            {
                chip.style.color = color;
                chip.style.backgroundColor = new Color(color.r, color.g, color.b, 0.16f);
            }
            return chip;
        }

        /// <summary>A flat icon button.</summary>
        public static Button IconButton(string icon, string tooltip, Action onClick, float size = 18)
        {
            var button = new Button(onClick) { tooltip = tooltip };
            button.style.width = size + 4;
            button.style.height = size + 2;
            Padding(button.style, 0, 0);
            Margin(button.style, 1, 0);
            button.style.backgroundColor = Color.clear;
            Border4(button.style, 0, Color.clear);
            Radius(button.style, 4);
            var image = StrandIcons.Image(icon, Muted, size - 4);
            image.style.alignSelf = Align.Center;
            button.Add(image);
            button.RegisterCallback<MouseEnterEvent>(_ => button.style.backgroundColor = BarHover);
            button.RegisterCallback<MouseLeaveEvent>(_ => button.style.backgroundColor = Color.clear);
            return button;
        }

        /// <summary>Makes an element change background on hover.</summary>
        public static void Hoverable(VisualElement element, Color normal, Color hover)
        {
            element.style.backgroundColor = normal;
            element.RegisterCallback<MouseEnterEvent>(_ => element.style.backgroundColor = hover);
            element.RegisterCallback<MouseLeaveEvent>(_ => element.style.backgroundColor = normal);
        }

        /// <summary>Escapes text for rich-text labels.</summary>
        public static string Escape(string text) => string.IsNullOrEmpty(text) ? "" : "<noparse>" + text.Replace("</noparse>", "") + "</noparse>";

        public static string Colored(string richText, string hex, bool bold = false) =>
            bold ? $"<b><color={hex}>{richText}</color></b>" : $"<color={hex}>{richText}</color>";
    }

    /// <summary>The package's icons (Lucide, ISC license): white glyphs tinted in the UI.</summary>
    public static class StrandIcons
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<string, Texture2D?> Cache = new Dictionary<string, Texture2D?>();

        /// <summary>The icon texture, or the fallback dot when the name is unknown.</summary>
        public static Texture2D? Get(string? name)
        {
            if (string.IsNullOrEmpty(name)) name = "circle-dot";
            if (Cache.TryGetValue(name!, out var tex) && tex != null) return tex;
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Strand.Unity.StrandIconPaths.Folder + name + ".png") ?? FindModuleIcon(name!);
            if (tex == null && name != "circle-dot") tex = Get("circle-dot");
            Cache[name!] = tex;
            return tex;
        }

        /// <summary>
        /// Icons that Strand does not ship come from modules: any <c>StrandIcons/&lt;name&gt;.png</c>
        /// folder in the project or its packages (tools/unity/make-icons.py --package renders them).
        /// </summary>
        static Texture2D? FindModuleIcon(string name)
        {
            string suffix = "/StrandIcons/" + name + ".png";
            foreach (var guid in AssetDatabase.FindAssets(name + " t:Texture2D"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(suffix, System.StringComparison.Ordinal)) return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            return null;
        }

        /// <summary>Forgets loaded icons, so new module icons are found.</summary>
        public static void ClearCache() => Cache.Clear();

        /// <summary>An Image element showing a tinted icon.</summary>
        public static Image Image(string? name, Color tint, float size = 16)
        {
            var image = new Image { image = Get(name), scaleMode = ScaleMode.ScaleToFit, tintColor = tint };
            image.style.width = size;
            image.style.height = size;
            image.style.flexShrink = 0;
            image.pickingMode = PickingMode.Ignore;
            return image;
        }

        /// <summary>A colored rounded square with a white icon, like an app badge.</summary>
        public static VisualElement Badge(string? icon, Color color, float size = 32)
        {
            var badge = new VisualElement();
            badge.style.width = size;
            badge.style.height = size;
            badge.style.flexShrink = 0;
            badge.style.backgroundColor = color;
            StrandEditorStyles.Radius(badge.style, size * 0.24f);
            badge.style.alignItems = Align.Center;
            badge.style.justifyContent = Justify.Center;
            badge.Add(Image(icon, Color.white, size * 0.58f));
            return badge;
        }
    }
}
