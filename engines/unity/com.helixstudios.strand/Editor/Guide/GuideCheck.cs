#nullable enable
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Strand.Catalog;
using Strand.Documents;
using UnityEditor;
using UnityEngine;

namespace Strand.Unity.Editing
{
    /// <summary>
    /// Checks the Guide and the demos: every installed node has a page that says when to use it, in every
    /// language, and every example Event and demo Event is valid. For module authors: Tools > Strand > Help.
    /// </summary>
    internal static class GuideCheck
    {
        [MenuItem("Tools/Strand/Help/Check Guide Pages and Demos", false, 60)]
        static void Run()
        {
            GuideLibrary.Refresh();
            var problems = Problems();
            if (problems.Count == 0)
            {
                Debug.Log($"[Strand] Guide check: every node ({StrandCatalog.Current.All.Count}) has a page in {string.Join(" and ", GuideLibrary.Languages)}, and every example and demo Event is valid.");
                return;
            }
            Debug.LogWarning($"[Strand] Guide check found {problems.Count} problem(s):\n" + string.Join("\n", problems));
        }

        public static List<string> Problems()
        {
            var problems = new List<string>();
            foreach (var language in GuideLibrary.Languages)
            {
                var book = GuideLibrary.Get(language);
                foreach (var p in book.Problems) problems.Add($"[{language}] {p}");
                foreach (var node in StrandCatalog.Current.All)
                {
                    var page = book.Node(node.Id);
                    if (page == null) problems.Add($"[{language}] {node.Id} has no guide page");
                    else if (page.Use.Count == 0) problems.Add($"[{language}] {node.Id} says nowhere when to use it");
                }
                foreach (var node in book.Nodes.Values)
                    foreach (var e in node.Examples) CheckExample(problems, language, node.Id, e);
                foreach (var topic in book.Topics.Values)
                    foreach (var e in topic.Examples) CheckExample(problems, language, "topic:" + topic.Id, e);
                CheckLinks(problems, language, book);
            }
            foreach (var demo in StrandDemos.All)
                foreach (var (obj, json) in demo.Events)
                    foreach (var p in Validate(json)) problems.Add($"[demo {demo.Id}] {obj}: {p}");
            return problems;
        }

        static readonly Regex Link = new Regex(@"\[\[(?:([a-z]+):)?([^\]|]+)(?:\|[^\]]*)?\]\]", RegexOptions.CultureInvariant);

        /// <summary>Every link, "See also" chip and lesson action leads to a page or demo that exists.</summary>
        static void CheckLinks(List<string> problems, string language, GuideBook book)
        {
            void Page(string where, string page)
            {
                if (!Exists(book, page)) problems.Add($"[{language}] {where} links to a missing page: {page}");
            }
            void Text(string where, string text)
            {
                foreach (Match m in Link.Matches(text))
                {
                    string kind = m.Groups[1].Value, id = m.Groups[2].Value.Trim();
                    Page(where, kind == "page" ? id : kind.Length > 0 ? kind + ":" + id : id.IndexOf('@') >= 0 ? "node:" + id : id);
                }
            }
            void Texts(string where, IEnumerable<string> texts) { foreach (var t in texts) Text(where, t); }
            void Pages(string where, IEnumerable<string> pages) { foreach (var p in pages) Page(where, p); }

            foreach (var node in book.Nodes.Values)
            {
                Text(node.Id, node.Summary);
                Texts(node.Id, node.Use);
                Texts(node.Id, node.Avoid);
                Texts(node.Id, node.Tips);
                Pages(node.Id, node.Related);
            }
            foreach (var topic in book.Topics.Values)
            {
                Text("topic:" + topic.Id, topic.Summary);
                Texts("topic:" + topic.Id, topic.Body);
                Pages("topic:" + topic.Id, topic.Related);
            }
            foreach (var term in book.Terms.Values)
            {
                Text("term:" + term.Id, term.Definition);
                if (term.More.Length > 0) Page("term:" + term.Id, term.More);
            }
            foreach (var lesson in book.Lessons.Values)
            {
                Text("lesson:" + lesson.Id, lesson.Summary);
                foreach (var step in lesson.Steps)
                {
                    Text("lesson:" + lesson.Id, step.Text);
                    if (step.Action.StartsWith("open-demo:", System.StringComparison.Ordinal)) Page("lesson:" + lesson.Id, "demo:" + step.Action.Substring("open-demo:".Length));
                    else if (step.Action.StartsWith("open:", System.StringComparison.Ordinal)) Page("lesson:" + lesson.Id, step.Action.Substring("open:".Length));
                    if (step.Check.StartsWith("demo:", System.StringComparison.Ordinal)) Page("lesson:" + lesson.Id, step.Check);
                    if (step.Check.StartsWith("scene:node:", System.StringComparison.Ordinal)) Page("lesson:" + lesson.Id, "node:" + step.Check.Substring("scene:node:".Length));
                    if (step.Check.StartsWith("selection:node:", System.StringComparison.Ordinal)) Page("lesson:" + lesson.Id, "node:" + step.Check.Substring("selection:node:".Length));
                }
            }
        }

        static bool Exists(GuideBook book, string page)
        {
            int colon = page.IndexOf(':');
            string kind = colon >= 0 ? page.Substring(0, colon) : page.IndexOf('@') >= 0 ? "node" : page;
            string id = colon < 0 ? "" : page.Substring(colon + 1);
            switch (kind)
            {
                // A node of a module that is not installed is fine: its page shows when the module is.
                case "node": return StrandCatalog.Current.TryGet(id, out _) || StrandModules.Find(id.Split('.')[0]) == null;
                case "topic": return book.Topic(id) != null;
                case "term": return book.Term(id) != null;
                case "lesson": return book.Lesson(id) != null;
                case "module": return StrandModules.Find(id) != null;
                case "demo": return StrandDemos.Find(id) != null;
                case "nodes": return id is "trigger" or "instruction" or "condition" or "signal";
                default: return kind is "home" or "glossary" or "demos";
            }
        }

        static void CheckExample(List<string> problems, string language, string where, GuideExample example)
        {
            if (example.Event == null) return;
            foreach (var p in Validate(DocumentOf(example))) problems.Add($"[{language}] {where} \"{example.Title}\": {p}");
        }

        /// <summary>An example as a full Event document, with the format and id the Guide adds.</summary>
        public static string DocumentOf(GuideExample example)
        {
            var doc = new JObject();
            doc.Set("format", "strand.event/0");
            doc.Set("id", "guide-example");
            if (example.Event != null)
                foreach (var key in example.Event.Keys) doc.Set(key, example.Event.Get(key));
            return JsonModel.Write(doc);
        }

        static IEnumerable<string> Validate(string json)
        {
            EventDocument document;
            string? error = null;
            try { document = EventDocument.Parse(json); }
            catch (System.Exception e) { error = e.Message; document = null!; }
            if (error != null) { yield return error; yield break; }
            foreach (var p in Validator.Validate(document, StrandCatalog.Current)) yield return p.ToString();
        }
    }
}
