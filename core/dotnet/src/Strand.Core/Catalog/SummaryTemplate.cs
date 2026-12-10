using System;
using System.Collections.Generic;
using System.Text;

namespace Strand.Catalog
{
    /// <summary>One piece of a rendered summary: plain text or a parameter value.</summary>
    public readonly struct SummaryPart
    {
        public SummaryPart(string text, string? param)
        {
            Text = text;
            Param = param;
        }

        public string Text { get; }
        /// <summary>The parameter this part shows, or null for plain text.</summary>
        public string? Param { get; }
        public bool IsValue => Param != null;
        public override string ToString() => Text;
    }

    /// <summary>
    /// Renders node summaries (spec/catalog.md): <c>{param}</c> is replaced by the parameter's display
    /// text, and <c>[ ... ]</c> is kept only when a parameter inside it is not at its default. Brackets
    /// do not nest. <c>{{</c>, <c>}}</c>, <c>[[</c> and <c>]]</c> are literal characters.
    /// </summary>
    public static class SummaryTemplate
    {
        /// <param name="template">The summary template.</param>
        /// <param name="display">Returns the display text of a parameter's current value.</param>
        /// <param name="isDefault">Returns true when a parameter is at its catalog default.</param>
        public static List<SummaryPart> Render(string template, Func<string, string> display, Func<string, bool> isDefault)
        {
            if (template == null) throw new ArgumentNullException(nameof(template));
            var parts = new List<SummaryPart>();
            var text = new StringBuilder();
            List<SummaryPart>? optional = null;
            bool optionalShown = false;
            int optionalStart = 0;

            void Flush(List<SummaryPart> into)
            {
                if (text.Length == 0) return;
                into.Add(new SummaryPart(text.ToString(), null));
                text.Clear();
            }

            for (int i = 0; i < template.Length; i++)
            {
                char c = template[i];
                bool doubled = i + 1 < template.Length && template[i + 1] == c;
                if ((c == '{' || c == '}' || c == '[' || c == ']') && doubled)
                {
                    text.Append(c);
                    i++;
                    continue;
                }
                var target = optional ?? parts;
                if (c == '{')
                {
                    int end = template.IndexOf('}', i + 1);
                    if (end < 0) throw new FormatException($"Unclosed '{{' at {i} in \"{template}\"");
                    string name = template.Substring(i + 1, end - i - 1);
                    Flush(target);
                    target.Add(new SummaryPart(display(name), name));
                    if (optional != null && !isDefault(name)) optionalShown = true;
                    i = end;
                }
                else if (c == '[')
                {
                    if (optional != null) throw new FormatException($"Nested '[' at {i} in \"{template}\"");
                    Flush(parts);
                    optional = new List<SummaryPart>();
                    optionalShown = false;
                    optionalStart = i;
                }
                else if (c == ']')
                {
                    if (optional == null) throw new FormatException($"Unopened ']' at {i} in \"{template}\"");
                    Flush(optional);
                    if (optionalShown) parts.AddRange(optional);
                    optional = null;
                }
                else text.Append(c);
            }
            if (optional != null) throw new FormatException($"Unclosed '[' at {optionalStart} in \"{template}\"");
            Flush(parts);
            return parts;
        }

        /// <summary>The names of the parameters a template mentions, in order.</summary>
        public static List<string> Params(string template)
        {
            var names = new List<string>();
            Render(template, name => { names.Add(name); return name; }, _ => true);
            return names;
        }

        /// <summary>Renders to plain text.</summary>
        public static string ToText(string template, Func<string, string> display, Func<string, bool> isDefault)
        {
            var sb = new StringBuilder();
            foreach (var part in Render(template, display, isDefault)) sb.Append(part.Text);
            return sb.ToString();
        }
    }
}
