#if TOOLS
#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using Strand.Catalog;

namespace Strand.GodotEngine.Editing
{
    /// <summary>Colors, styles, icons and text helpers shared by the Strand editor controls.</summary>
    internal static class StrandEditorTheme
    {
        static readonly Dictionary<string, string> CoreCategoryColors = new Dictionary<string, string>
        {
            ["lifecycle"] = "#F5B040", ["event"] = "#F5B040", ["control"] = "#A78BFA", ["variables"] = "#60A5FA",
            ["debug"] = "#94A3B8", ["logic"] = "#4ADE80", ["compare"] = "#4ADE80", ["math"] = "#38BDF8",
            ["text"] = "#38BDF8", ["args"] = "#38BDF8", ["time"] = "#38BDF8",
        };

        /// <summary>Module colors of the Strand registry, plus Godot's own nodes.</summary>
        static readonly Dictionary<string, string> ModuleColors = new Dictionary<string, string>
        {
            ["godot"] = "#478CBF", ["tween"] = "#F472B6", ["audio"] = "#22D3EE", ["input"] = "#FB923C", ["save"] = "#4ADE80",
            ["dialogue"] = "#F59E0B", ["quest"] = "#EAB308", ["inventory"] = "#A3E635", ["stats"] = "#F87171",
            ["behavior"] = "#2DD4BF", ["character"] = "#38BDF8", ["traversal"] = "#FB923C", ["shooter"] = "#FB7185",
            ["melee"] = "#C084FC", ["camera"] = "#818CF8",
        };

        static readonly Dictionary<string, ImageTexture> IconCache = new Dictionary<string, ImageTexture>();
        static Dictionary<string, string>? svgs;

        public static bool Dark
        {
            get
            {
                var theme = EditorInterface.Singleton.GetEditorTheme();
                var font = theme != null ? theme.GetColor("font_color", "Editor") : Colors.White;
                return font.Luminance > 0.5f;
            }
        }

        public static float Scale => EditorInterface.Singleton.GetEditorScale();

        public static Color Card => Dark ? Hex("#2E2E34") : Hex("#E6E6EC");
        public static Color CardBody => Dark ? Hex("#28282D") : Hex("#EEEEF3");
        public static Color Nested => Dark ? Hex("#232327") : Hex("#F3F3F7");
        public static Color Muted => Dark ? Hex("#9A9AA6") : Hex("#62626E");
        public static Color Brand => Hex("#5B3FB0");
        public static Color Problem => Dark ? Hex("#FB923C") : Hex("#C2410C");
        public static Color Danger => Dark ? Hex("#F87171") : Hex("#B91C1C");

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

        public static string KindName(NodeKind kind) => kind switch
        {
            NodeKind.Trigger => "Trigger",
            NodeKind.Instruction => "Instruction",
            NodeKind.Condition => "Condition",
            _ => "Signal",
        };

        /// <summary>The icon color of a node: its category color in core, its module's color elsewhere.</summary>
        public static Color NodeColor(NodeDescriptor d)
        {
            string hex = d.Module == "core" && CoreCategoryColors.TryGetValue(d.Category, out var c) ? c
                : ModuleColors.TryGetValue(d.Module, out var m) ? m : HashColor(d.Module);
            return ForTheme(Hex(hex));
        }

        public static Color ForTheme(Color c) => Dark ? c : c.Lerp(Colors.Black, 0.32f);

        static string HashColor(string s)
        {
            string[] palette = { "#F472B6", "#22D3EE", "#FB923C", "#4ADE80", "#FACC15", "#818CF8", "#2DD4BF" };
            int h = 0;
            foreach (char ch in s) h = unchecked(h * 31 + ch);
            return palette[Math.Abs(h % palette.Length)];
        }

        /// <summary>
        /// True when the object has the Strand script with this class name. Strand's runtime scripts
        /// are not tool scripts, so in the editor they are placeholders: compare by script, not type.
        /// </summary>
        public static bool HasScript(GodotObject? obj, string className)
        {
            if (obj == null || !GodotObject.IsInstanceValid(obj)) return false;
            if (!(obj.GetScript().AsGodotObject() is Script script)) return false;
            return script.GetGlobalName().ToString() == className || script.ResourcePath.EndsWith("/" + className + ".cs", StringComparison.Ordinal);
        }

        public static Color Hex(string hex) => Color.FromString(hex, Colors.Magenta);

        public static string ToHex(Color c) => "#" + c.ToHtml(false).ToUpperInvariant();

        /// <summary>A Lucide icon (see node-icons.json) drawn in a color, or null if the icon is unknown.</summary>
        public static Texture2D? Icon(string? name, Color color, int size = 16)
        {
            if (string.IsNullOrEmpty(name)) return null;
            int pixels = Mathf.RoundToInt(size * Scale);
            string key = name + "|" + color.ToHtml() + "|" + pixels;
            if (IconCache.TryGetValue(key, out var cached) && GodotObject.IsInstanceValid(cached)) return cached;
            if (!Svgs().TryGetValue(name!, out var svg)) return null;
            var image = new Image();
            if (image.LoadSvgFromString(svg.Replace("currentColor", "#" + color.ToHtml(false)), pixels / 24f) != Error.Ok) return null;
            var texture = ImageTexture.CreateFromImage(image);
            IconCache[key] = texture;
            return texture;
        }

        static Dictionary<string, string> Svgs()
        {
            if (svgs != null) return svgs;
            svgs = new Dictionary<string, string>();
            const string path = "res://addons/strand/Editor/node-icons.json";
            using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
            if (file == null) return svgs;
            try
            {
                var parsed = Strand.Json.JsonValue.Parse(file.GetAsText());
                if (parsed.TryGet("icons", out var icons))
                    foreach (var pair in icons.Properties) svgs[pair.Key] = pair.Value.AsString;
            }
            catch (FormatException e) { GD.PushWarning("Strand: node-icons.json is not valid: " + e.Message); }
            return svgs;
        }

        public static StyleBoxFlat Box(Color background, Color? accent = null, int radius = 4, int padding = 6)
        {
            float s = Scale;
            var box = new StyleBoxFlat { BgColor = background };
            box.SetCornerRadiusAll(Mathf.RoundToInt(radius * s));
            box.ContentMarginLeft = box.ContentMarginRight = padding * s;
            box.ContentMarginTop = box.ContentMarginBottom = Mathf.Max(2, padding - 2) * s;
            if (accent is Color a)
            {
                box.BorderWidthLeft = Mathf.RoundToInt(3 * s);
                box.BorderColor = a;
                box.ContentMarginLeft += 2 * s;
            }
            return box;
        }

        public static Button IconButton(string icon, string tooltip, Action pressed, string fallback = "")
        {
            var button = new Button { Flat = true, TooltipText = tooltip, FocusMode = Control.FocusModeEnum.None };
            var texture = Icon(icon, Muted, 14);
            if (texture != null) button.Icon = texture;
            else button.Text = fallback.Length > 0 ? fallback : icon;
            button.Pressed += pressed;
            return button;
        }

        public static Label Caption(string text)
        {
            var label = new Label { Text = text };
            label.AddThemeColorOverride("font_color", Muted);
            return label;
        }

        /// <summary>"maxSpeed" → "Max speed", "on-enter" → "On enter".</summary>
        public static string Nicify(string name)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (c == '-' || c == '_') { sb.Append(' '); continue; }
                if (char.IsUpper(c) && i > 0 && !char.IsUpper(name[i - 1])) { sb.Append(' ').Append(char.ToLowerInvariant(c)); continue; }
                sb.Append(i == 0 ? char.ToUpperInvariant(c) : c);
            }
            return sb.ToString();
        }

        /// <summary>Escapes text for a RichTextLabel with BBCode.</summary>
        public static string Escape(string text) => text.Replace("[", "[lb]");

        public static string Colored(string bbcode, string hex, bool bold = false) =>
            bold ? $"[b][color={hex}]{bbcode}[/color][/b]" : $"[color={hex}]{bbcode}[/color]";
    }
}
#endif
