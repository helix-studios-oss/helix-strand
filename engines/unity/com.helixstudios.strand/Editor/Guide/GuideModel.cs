#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Strand.Unity.Editing
{
    /// <summary>An example Event in the guide: a few Triggers and Instructions with the context they fit.</summary>
    internal sealed class GuideExample
    {
        public string Title = "";
        public string Context = "";
        /// <summary>A Strand Event document (format and id are added when it is used).</summary>
        public JObject? Event;
    }

    /// <summary>What the guide says about one node: when to use it, when not, examples and tips.</summary>
    internal sealed class GuideNode
    {
        public string Id = "";
        public string Module = "";
        /// <summary>What the node does, in the guide's language. Empty: the catalog description (English).</summary>
        public string Summary = "";
        public List<string> Use = new List<string>();
        public List<string> Avoid = new List<string>();
        public List<string> Tips = new List<string>();
        public List<string> Related = new List<string>();
        public List<GuideExample> Examples = new List<GuideExample>();
    }

    /// <summary>A page about a concept, a recipe or a module.</summary>
    internal sealed class GuideTopic
    {
        public string Id = "";
        public string Module = "";
        public string Title = "";
        public string Icon = "book-open";
        public string Group = "concepts";
        public int Order = 100;
        public string Summary = "";
        public List<string> Body = new List<string>();
        public List<GuideExample> Examples = new List<GuideExample>();
        public List<string> Related = new List<string>();
    }

    /// <summary>A glossary entry. The id stays the same in every language; the term is translated.</summary>
    internal sealed class GuideTerm
    {
        public string Id = "";
        public string Module = "";
        public string Term = "";
        public List<string> Aliases = new List<string>();
        public string Definition = "";
        /// <summary>A page to read more: "topic:reentry", "node:core.control.if@1".</summary>
        public string More = "";
    }

    /// <summary>A step of a lesson. The check tells when it is done; the action does it for the user.</summary>
    internal sealed class GuideStep
    {
        public string Text = "";
        public string Check = "";
        public string Action = "";
        public string ActionLabel = "";
    }

    internal sealed class GuideLesson
    {
        public string Id = "";
        public string Module = "";
        public string Title = "";
        public string Summary = "";
        public string Icon = "graduation-cap";
        public int Order = 100;
        public List<GuideStep> Steps = new List<GuideStep>();
    }

    /// <summary>Every guide file of the installed modules for one language, English filling the gaps.</summary>
    internal sealed class GuideBook
    {
        public readonly string Language;
        public readonly Dictionary<string, GuideNode> Nodes = new Dictionary<string, GuideNode>();
        public readonly Dictionary<string, GuideTopic> Topics = new Dictionary<string, GuideTopic>();
        public readonly Dictionary<string, GuideTerm> Terms = new Dictionary<string, GuideTerm>();
        public readonly Dictionary<string, GuideLesson> Lessons = new Dictionary<string, GuideLesson>();
        public readonly List<string> Problems = new List<string>();

        public GuideBook(string language) { Language = language; }

        public GuideNode? Node(string id) => Nodes.TryGetValue(id, out var n) ? n : null;
        public GuideTopic? Topic(string id) => Topics.TryGetValue(id, out var t) ? t : null;
        public GuideTerm? Term(string id) => Terms.TryGetValue(id, out var t) ? t : null;
        public GuideLesson? Lesson(string id) => Lessons.TryGetValue(id, out var l) ? l : null;

        /// <summary>Finds a glossary entry by id, term or alias, ignoring case.</summary>
        public GuideTerm? FindTerm(string word)
        {
            if (Terms.TryGetValue(word, out var direct)) return direct;
            foreach (var t in Terms.Values)
            {
                if (string.Equals(t.Term, word, StringComparison.OrdinalIgnoreCase)) return t;
                foreach (var a in t.Aliases) if (string.Equals(a, word, StringComparison.OrdinalIgnoreCase)) return t;
            }
            return null;
        }
    }

    /// <summary>
    /// Loads the guide files (<c>strand.guide/0</c>) that modules ship next to their manifest:
    /// <c>strand-guide.json</c> in English and <c>strand-guide.&lt;language&gt;.json</c> for translations.
    /// </summary>
    internal static class GuideLibrary
    {
        public const string FileName = "strand-guide";
        public const string Format = "strand.guide/0";
        const string LanguageKey = "Strand.Guide.Language";

#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        public static readonly string[] Languages = { "en", "es" };
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Dictionary<string, GuideBook> Books = new Dictionary<string, GuideBook>();

        public static string Language
        {
            get
            {
                string fallback = Application.systemLanguage == SystemLanguage.Spanish ? "es" : "en";
                string value = EditorPrefs.GetString(LanguageKey, fallback);
                return Array.IndexOf(Languages, value) >= 0 ? value : "en";
            }
            set => EditorPrefs.SetString(LanguageKey, value);
        }

        public static GuideBook Current => Get(Language);

        public static GuideBook Get(string language)
        {
            if (!Books.TryGetValue(language, out var book)) Books[language] = book = Load(language);
            return book;
        }

        public static void Refresh() => Books.Clear();

        static GuideBook Load(string language)
        {
            var book = new GuideBook(language);
            foreach (var module in StrandModules.Installed)
            {
                if (string.IsNullOrEmpty(module.Path)) continue;
                string folder = Path.GetDirectoryName(module.Path)!.Replace('\\', '/');
                Read(book, module.Id, folder + "/" + FileName + ".json");
                if (language != "en") Read(book, module.Id, folder + "/" + FileName + "." + language + ".json");
            }
            return book;
        }

        static void Read(GuideBook book, string module, string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            if (asset == null) return;
            JObject? root;
            try { root = JsonModel.Parse(asset.text) as JObject; }
            catch (FormatException e) { book.Problems.Add($"{path}: {e.Message}"); return; }
            if (root == null || root.Str("format") != Format) { book.Problems.Add($"{path}: not a {Format} file"); return; }

            if (root.Get("nodes") is JObject nodes)
                foreach (var id in nodes.Keys)
                    if (nodes.Get(id) is JObject n)
                        book.Nodes[id] = new GuideNode
                        {
                            Id = id,
                            Module = module,
                            Summary = n.Str("summary") ?? "",
                            Use = Strings(n.Get("use")),
                            Avoid = Strings(n.Get("avoid")),
                            Tips = Strings(n.Get("tips")),
                            Related = Strings(n.Get("related")),
                            Examples = Examples(n.Get("examples")),
                        };

            foreach (var item in Items(root.Get("topics")))
            {
                string id = item.Str("id") ?? "";
                if (id.Length == 0) continue;
                book.Topics[id] = new GuideTopic
                {
                    Id = id,
                    Module = module,
                    Title = item.Str("title") ?? id,
                    Icon = item.Str("icon") ?? "book-open",
                    Group = item.Str("group") ?? "concepts",
                    Order = item.Get("order") is double o ? (int)o : 100,
                    Summary = item.Str("summary") ?? "",
                    Body = Strings(item.Get("body")),
                    Examples = Examples(item.Get("examples")),
                    Related = Strings(item.Get("related")),
                };
            }

            foreach (var item in Items(root.Get("glossary")))
            {
                string id = item.Str("id") ?? "";
                if (id.Length == 0) continue;
                book.Terms[id] = new GuideTerm
                {
                    Id = id,
                    Module = module,
                    Term = item.Str("term") ?? id,
                    Aliases = Strings(item.Get("aliases")),
                    Definition = item.Str("definition") ?? "",
                    More = item.Str("more") ?? "",
                };
            }

            foreach (var item in Items(root.Get("lessons")))
            {
                string id = item.Str("id") ?? "";
                if (id.Length == 0) continue;
                var lesson = new GuideLesson
                {
                    Id = id,
                    Module = module,
                    Title = item.Str("title") ?? id,
                    Summary = item.Str("summary") ?? "",
                    Icon = item.Str("icon") ?? "graduation-cap",
                    Order = item.Get("order") is double o ? (int)o : 100,
                };
                foreach (var s in Items(item.Get("steps")))
                    lesson.Steps.Add(new GuideStep
                    {
                        Text = s.Str("text") ?? "",
                        Check = s.Str("check") ?? "",
                        Action = s.Str("action") ?? "",
                        ActionLabel = s.Str("actionLabel") ?? "",
                    });
                book.Lessons[id] = lesson;
            }
        }

        static IEnumerable<JObject> Items(object? list)
        {
            if (!(list is List<object?> items)) yield break;
            foreach (var item in items) if (item is JObject o) yield return o;
        }

        static List<string> Strings(object? list)
        {
            var result = new List<string>();
            if (list is string single) result.Add(single);
            else if (list is List<object?> items)
                foreach (var item in items) if (item is string s) result.Add(s);
            return result;
        }

        static List<GuideExample> Examples(object? list)
        {
            var result = new List<GuideExample>();
            foreach (var item in Items(list))
                result.Add(new GuideExample
                {
                    Title = item.Str("title") ?? "",
                    Context = item.Str("context") ?? "",
                    Event = item.Get("event") as JObject,
                });
            return result;
        }
    }

    /// <summary>Refreshes the guide when a guide file changes.</summary>
    internal sealed class GuidePostprocessor : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (var list in new[] { imported, deleted, moved })
                foreach (var path in list)
                    if (Path.GetFileName(path).StartsWith(GuideLibrary.FileName, StringComparison.Ordinal))
                    {
                        GuideLibrary.Refresh();
                        StrandGuideWindow.RefreshOpen();
                        return;
                    }
        }
    }
}
