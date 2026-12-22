#nullable enable
using System.Collections.Generic;
using System.Text;

namespace Strand.Modules.Dialogue
{
    /// <summary>
    /// Text of dialogue lines on screen: **bold** and *italic* become rich-text tags, and typing shows
    /// a number of letters without cutting a tag in half.
    /// </summary>
    public static class DialogueMarkup
    {
        /// <summary>**bold** → &lt;b&gt;, *italic* → &lt;i&gt;. A star with no partner stays a star; \* writes one.</summary>
        public static string ToRich(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('*') < 0) return text ?? "";
            var sb = new StringBuilder(text.Length + 16);
            bool bold = false, italic = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\\' && i + 1 < text.Length && text[i + 1] == '*') { sb.Append('*'); i++; continue; }
                if (c != '*') { sb.Append(c); continue; }
                if (i + 1 < text.Length && text[i + 1] == '*')
                {
                    if (bold || text.IndexOf("**", i + 2, System.StringComparison.Ordinal) >= 0) { sb.Append(bold ? "</b>" : "<b>"); bold = !bold; }
                    else sb.Append("**");
                    i++;
                }
                else if (italic || NextSingleStar(text, i + 1) >= 0) { sb.Append(italic ? "</i>" : "<i>"); italic = !italic; }
                else sb.Append('*');
            }
            return sb.ToString();
        }

        static int NextSingleStar(string text, int from)
        {
            for (int i = from; i < text.Length; i++)
            {
                if (text[i] != '*') continue;
                if (i + 1 < text.Length && text[i + 1] == '*') { i++; continue; }
                return i;
            }
            return -1;
        }

        /// <summary>The letters of a rich text, without its tags.</summary>
        public static int VisibleLength(string rich) => Walk(rich, int.MaxValue, null);

        /// <summary>The first <paramref name="letters"/> letters of a rich text, with every tag open at the cut closed.</summary>
        public static string Visible(string rich, int letters)
        {
            var sb = new StringBuilder(rich.Length + 16);
            Walk(rich, letters, sb);
            return sb.ToString();
        }

        /// <summary>The text without tags (history, logs).</summary>
        public static string Plain(string rich)
        {
            var sb = new StringBuilder(rich.Length);
            for (int i = 0; i < rich.Length; i++)
            {
                int end = TagEnd(rich, i, out _, out _);
                if (end > i) { i = end; continue; }
                sb.Append(rich[i]);
            }
            return sb.ToString();
        }

        static int Walk(string rich, int letters, StringBuilder? sb)
        {
            var open = new List<string>();
            int count = 0;
            for (int i = 0; i < rich.Length; i++)
            {
                int end = TagEnd(rich, i, out string name, out bool closing);
                if (end > i)
                {
                    if (count >= letters) break;
                    if (closing) { int at = open.LastIndexOf(name); if (at >= 0) open.RemoveAt(at); }
                    else open.Add(name);
                    sb?.Append(rich, i, end - i + 1);
                    i = end;
                    continue;
                }
                if (count >= letters) break;
                sb?.Append(rich[i]);
                count++;
            }
            if (sb != null) for (int k = open.Count - 1; k >= 0; k--) sb.Append("</").Append(open[k]).Append('>');
            return count;
        }

        /// <summary>The index of the '&gt;' of a rich-text tag that starts at <paramref name="i"/>, or -1.</summary>
        static int TagEnd(string s, int i, out string name, out bool closing)
        {
            name = "";
            closing = false;
            if (s[i] != '<') return -1;
            int end = s.IndexOf('>', i + 1);
            if (end < 0) return -1;
            string body = s.Substring(i + 1, end - i - 1);
            closing = body.StartsWith("/");
            if (closing) body = body.Substring(1);
            int eq = body.IndexOf('=');
            name = eq >= 0 ? body.Substring(0, eq) : body;
            if (closing && eq >= 0) return -1;
            return name == "b" || name == "i" || name == "color" || name == "size" ? end : -1;
        }
    }
}
