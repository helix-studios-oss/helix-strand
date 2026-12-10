#nullable enable
using System.Collections.Generic;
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
            }
            foreach (var demo in StrandDemos.All)
                foreach (var (obj, json) in demo.Events)
                    foreach (var p in Validate(json)) problems.Add($"[demo {demo.Id}] {obj}: {p}");
            return problems;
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
