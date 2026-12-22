#nullable enable
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Strand.Catalog;
using UnityEngine;
using UnityEngine.UIElements;
#if UNITY_2023_2_OR_NEWER
using UnityEngine.UIElements.Experimental;
#endif
using S = Strand.Unity.Editing.StrandEditorStyles;

namespace Strand.Unity.Editing
{
    /// <summary>
    /// Renders the small text format of guide files. A block is one string:
    /// <c>## Heading</c>, <c>- bullet</c>, <c>&gt; tip</c> or a paragraph. Inline: <c>**bold**</c>,
    /// <c>*italic*</c>, <c>`code`</c> and links to other pages: <c>[[node:core.control.if@1]]</c> (or just
    /// <c>[[core.control.if@1]]</c>),
    /// <c>[[topic:reentry|label]]</c>, <c>[[term:signal]]</c>, <c>[[lesson:first-event]]</c>.
    /// </summary>
    internal static class GuideText
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Regex Token = new Regex(@"\[\[(?:([a-z]+):)?([^\]|]+)(?:\|([^\]]+))?\]\]|\*\*(.+?)\*\*|`([^`]+)`|(?<![*\w])\*([^*\s][^*]*?)\*(?![*\w])", RegexOptions.CultureInvariant);

        public static VisualElement Blocks(IEnumerable<string> blocks, Action<string> open)
        {
            var box = new VisualElement();
            foreach (var block in blocks) box.Add(Block(block, open));
            return box;
        }

        public static VisualElement Block(string text, Action<string> open)
        {
            if (text.StartsWith("## ", StringComparison.Ordinal))
            {
                var heading = Paragraph(text.Substring(3), open, 14);
                heading.style.unityFontStyleAndWeight = FontStyle.Bold;
                heading.style.marginTop = 8;
                heading.style.marginBottom = 4;
                return heading;
            }
            if (text.StartsWith("- ", StringComparison.Ordinal)) return Bullet("circle-dot", S.BrandLight, text.Substring(2), open);
            if (text.StartsWith("> ", StringComparison.Ordinal)) return Tip(text.Substring(2), open);
            return Paragraph(text, open);
        }

        /// <summary>A row with a small icon and a paragraph, for lists.</summary>
        public static VisualElement Bullet(string icon, Color color, string text, Action<string> open, float iconSize = 10)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.FlexStart;
            row.style.marginBottom = 3;
            var image = StrandIcons.Image(icon, color, iconSize);
            image.style.marginTop = iconSize < 12 ? 4 : 2;
            image.style.marginRight = 7;
            image.style.marginLeft = 2;
            row.Add(image);
            var p = Paragraph(text, open);
            p.style.flexShrink = 1;
            p.style.flexGrow = 1;
            p.style.marginBottom = 0;
            row.Add(p);
            return row;
        }

        public static VisualElement Tip(string text, Action<string> open)
        {
            if (text.StartsWith("> ", StringComparison.Ordinal)) text = text.Substring(2);
            var box = new VisualElement();
            box.style.flexDirection = FlexDirection.Row;
            box.style.alignItems = Align.FlexStart;
            var brand = S.BrandLight;
            box.style.backgroundColor = new Color(brand.r, brand.g, brand.b, S.Dark ? 0.12f : 0.18f);
            box.style.borderLeftWidth = 3;
            box.style.borderLeftColor = brand;
            S.Radius(box.style, 4);
            S.Padding(box.style, 8, 6);
            box.style.marginTop = 2;
            box.style.marginBottom = 8;
            var icon = StrandIcons.Image("lightbulb", S.Dark ? brand : S.Brand, 14);
            icon.style.marginRight = 7;
            icon.style.marginTop = 1;
            box.Add(icon);
            var p = Paragraph(text, open);
            p.style.flexShrink = 1;
            p.style.flexGrow = 1;
            p.style.marginBottom = 0;
            box.Add(p);
            return box;
        }

        /// <summary>A wrapping rich-text paragraph whose links open guide pages.</summary>
        public static VisualElement Paragraph(string text, Action<string> open, float size = 12)
        {
            var links = new List<string>();
            var label = new Label(Inline(text, links)) { enableRichText = true };
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.fontSize = size;
            label.style.color = S.Text;
            label.style.marginBottom = 6;
            if (links.Count == 0) return label;
#if UNITY_2023_2_OR_NEWER
            label.RegisterCallback<PointerUpLinkTagEvent>(e =>
            {
                if (int.TryParse(e.linkID, out int i) && i >= 0 && i < links.Count) open(links[i]);
            });
            return label;
#else
            // Older editors cannot click inside text: list the links below the paragraph.
            var box = new VisualElement();
            box.style.marginBottom = 6;
            label.style.marginBottom = 2;
            box.Add(label);
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            foreach (var link in links) row.Add(LinkChip(link, open));
            box.Add(row);
            return box;
#endif
        }

        /// <summary>Converts the inline syntax to rich text, collecting the link targets.</summary>
        public static string Inline(string text, List<string>? links = null)
        {
            var sb = new StringBuilder();
            int at = 0;
            foreach (Match m in Token.Matches(text))
            {
                sb.Append(Plain(text.Substring(at, m.Index - at)));
                at = m.Index + m.Length;
                if (m.Groups[2].Success)
                {
                    string page = PageOf(m.Groups[1].Value, m.Groups[2].Value.Trim());
                    string label = m.Groups[3].Success ? m.Groups[3].Value : Title(page);
                    string shown = $"<color={LinkHex}><u>{Plain(label)}</u></color>";
                    if (links == null) sb.Append(shown);
                    else
                    {
#if UNITY_2023_2_OR_NEWER
                        sb.Append("<link=\"").Append(links.Count).Append("\">").Append(shown).Append("</link>");
#else
                        sb.Append(shown);
#endif
                        links.Add(page);
                    }
                }
                else if (m.Groups[4].Success) sb.Append("<b>").Append(Plain(m.Groups[4].Value)).Append("</b>");
                else if (m.Groups[6].Success) sb.Append("<i>").Append(Plain(m.Groups[6].Value)).Append("</i>");
                else sb.Append($"<color={S.ValueHex}>").Append(S.Escape(m.Groups[5].Value)).Append("</color>");
            }
            sb.Append(Plain(text.Substring(at)));
            return sb.ToString();
        }

        /// <summary>Removes the inline syntax, for search and tooltips.</summary>
        public static string Strip(string text) => Token.Replace(text, m =>
            m.Groups[2].Success ? (m.Groups[3].Success ? m.Groups[3].Value : Title(PageOf(m.Groups[1].Value, m.Groups[2].Value.Trim())))
            : m.Groups[4].Success ? m.Groups[4].Value : m.Groups[6].Success ? m.Groups[6].Value : m.Groups[5].Value);

        /// <summary>
        /// [[page:glossary]] names a page directly; the other kinds prefix the id. Without a kind, a node id
        /// ([[core.control.if@1]]) links to the node and anything else names a page.
        /// </summary>
        static string PageOf(string kind, string id) =>
            kind == "page" ? id : kind.Length > 0 ? kind + ":" + id : id.IndexOf('@') >= 0 ? "node:" + id : id;

        static string LinkHex => S.Dark ? "#A78BFA" : "#5B3FB0";

        static string Plain(string text) => text.IndexOf('<') < 0 ? text : S.Escape(text);

        /// <summary>The title of a page: a node's title, a topic's title, a glossary term…</summary>
        public static string Title(string page)
        {
            int colon = page.IndexOf(':');
            string kind = colon >= 0 ? page.Substring(0, colon) : page.IndexOf('@') >= 0 ? "node" : page;
            string id = colon < 0 ? page : page.Substring(colon + 1);
            var book = GuideLibrary.Current;
            switch (kind)
            {
                case "node": return StrandCatalog.Current.TryGet(id, out var d) ? d.Title : id;
                case "topic": return book.Topic(id)?.Title ?? id;
                case "term": return book.Term(id)?.Term ?? id;
                case "lesson": return book.Lesson(id)?.Title ?? id;
                case "module": return StrandModules.Find(id)?.Name ?? id;
                case "demo": return StrandDemos.Find(id)?.Title ?? id;
                case "glossary": return GuideLibrary.Language == "es" ? "Glosario" : "Glossary";
                case "nodes": return S.Nicify(id) + "s";
                case "demos": return "Demos";
                case "home": return GuideLibrary.Language == "es" ? "Inicio" : "Home";
                default: return id;
            }
        }

        /// <summary>The icon and color of a page, for chips and lists.</summary>
        public static (string Icon, Color Color) Look(string page)
        {
            int colon = page.IndexOf(':');
            string kind = colon >= 0 ? page.Substring(0, colon) : page.IndexOf('@') >= 0 ? "node" : page;
            string id = colon < 0 ? page : page.Substring(colon + 1);
            switch (kind)
            {
                case "node":
                    return StrandCatalog.Current.TryGet(id, out var d) ? (d.Icon ?? S.KindIcon(d.Kind), S.NodeColor(d)) : ("circle-dot", S.Muted);
                case "topic": return (GuideLibrary.Current.Topic(id)?.Icon ?? "book-open", S.BrandLight);
                case "term": return ("book-marked", S.BrandLight);
                case "lesson": return (GuideLibrary.Current.Lesson(id)?.Icon ?? "graduation-cap", S.Running);
                case "module":
                    var m = StrandModules.Find(id);
                    return (m?.Icon ?? "package", m != null ? S.ForTheme(S.Hex(m.Color)) : S.Muted);
                case "demo":
                case "demos": return ("gamepad-2", S.BrandLight);
                case "glossary": return ("book-marked", S.BrandLight);
                case "nodes":
                    var nodeKind = id == "trigger" ? NodeKind.Trigger : id == "instruction" ? NodeKind.Instruction : id == "condition" ? NodeKind.Condition : NodeKind.Signal;
                    return (S.KindIcon(nodeKind), S.Accent(nodeKind));
                case "home": return ("graduation-cap", S.BrandLight);
                default: return ("circle-dot", S.Muted);
            }
        }

        /// <summary>A small clickable chip that opens a page.</summary>
        public static VisualElement LinkChip(string page, Action<string> open)
        {
            if (page.IndexOf(':') < 0 && page.IndexOf('@') >= 0) page = "node:" + page;
            var (icon, color) = Look(page);
            var chip = new VisualElement();
            chip.style.flexDirection = FlexDirection.Row;
            chip.style.alignItems = Align.Center;
            S.Padding(chip.style, 7, 3);
            S.Radius(chip.style, 10);
            chip.style.marginRight = 5;
            chip.style.marginBottom = 5;
            S.Border4(chip.style, 1, S.Border);
            S.Hoverable(chip, S.Card, S.CardHover);
            chip.Add(StrandIcons.Image(icon, color, 12));
            var label = new Label(Title(page)) { pickingMode = PickingMode.Ignore };
            label.style.marginLeft = 5;
            label.style.fontSize = 11;
            label.style.color = S.Text;
            chip.Add(label);
            chip.tooltip = page;
            chip.RegisterCallback<MouseDownEvent>(e => { if (e.button == 0) { open(page); e.StopPropagation(); } });
            return chip;
        }

        public static VisualElement Chips(IEnumerable<string> pages, Action<string> open)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            foreach (var page in pages)
                // A demo another package adds shows only when that package is installed.
                if (!page.StartsWith("demo:", StringComparison.Ordinal) || StrandDemos.Find(page.Substring(5)) != null) row.Add(LinkChip(page, open));
            return row;
        }
    }
}
