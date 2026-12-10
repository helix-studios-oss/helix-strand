#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Strand.Catalog;
using S = Strand.Unity.Editing.StrandEditorStyles;

namespace Strand.Unity.Editing
{
    /// <summary>Turns trace entries into the sentences the Inspector shows ("✓ 3. If (keys) ≥ 1").</summary>
    internal static class DebuggerText
    {
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly ConditionalWeakTable<StrandTraceEntry, string> Lines = new ConditionalWeakTable<StrandTraceEntry, string>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly ConditionalWeakTable<StrandTraceEntry, string> PlainLines = new ConditionalWeakTable<StrandTraceEntry, string>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly ConditionalWeakTable<StrandEventRecord, Dictionary<string, string>> Sentences = new ConditionalWeakTable<StrandEventRecord, Dictionary<string, string>>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly ConditionalWeakTable<StrandEventRecord, JObject> Documents = new ConditionalWeakTable<StrandEventRecord, JObject>();
#if UNITY_6000_7_OR_NEWER
        [global::Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
        static readonly Regex Tags = new Regex("<[^>]+>", RegexOptions.Compiled);

        /// <summary>One timeline line, as rich text.</summary>
        public static string Line(StrandTraceEntry e) => Lines.GetValue(e, Make);

        /// <summary>The same line without colors, for search and tooltips.</summary>
        public static string Plain(StrandTraceEntry e) => PlainLines.GetValue(e, x => Tags.Replace(Line(x), ""));

        static string Make(StrandTraceEntry e)
        {
            string Node() => e.Path != null ? Indent(e.Path) + Sentence(e.Event, e.Path) : "";
            switch (e.Kind)
            {
                case StrandTraceKind.RunStart:
                    return S.Colored($"▶ Run {e.Run} started", S.ToHex(S.Running), bold: true) + (e.Target != null ? S.Colored(" · Target: " + S.Escape(e.Target), S.MutedHex) : "");
                case StrandTraceKind.RunEnd:
                    switch (e.Status)
                    {
                        case "completed": return S.Colored($"■ Run {e.Run} finished", S.MutedHex);
                        case "stopped": return S.Colored($"■ Run {e.Run} stopped by Stop", S.MutedHex);
                        case "canceled": return S.Colored($"■ Run {e.Run} canceled", S.MutedHex) + (e.Reason != null ? S.Colored($" ({Reason(e.Reason)})", S.MutedHex) : "");
                        default:
                            return S.Colored($"⚠ Run {e.Run} failed", S.MissingHex, bold: true)
                                + (e.Path != null ? S.Colored(" at ", S.MutedHex) + Sentence(e.Event, e.Path) : "")
                                + (e.Text != null ? S.Colored(": " + S.Escape(e.Text), S.MissingHex) : "");
                    }
                case StrandTraceKind.Dropped:
                    return S.Colored("Trigger ignored: the Event was already running (see \"If it fires while running\")", S.MutedHex);
                case StrandTraceKind.Queued:
                    return S.Colored("Trigger queued: it runs when the current run ends", S.MutedHex);
                case StrandTraceKind.Enter:
                    return S.Colored("→ ", S.MutedHex) + Node();
                case StrandTraceKind.Exit:
                    return (e.Ok == false ? S.Colored("✗ ", S.ToHex(S.Problem), bold: true) : S.Colored("✓ ", S.ToHex(S.Running), bold: true)) + Node()
                        + (e.Jump != null && e.Jump != "next" ? S.Colored($"  then {e.Jump}", S.MutedHex) : "");
                case StrandTraceKind.Skip:
                    return S.Colored("– skipped (disabled) ", S.MutedHex) + Node();
                case StrandTraceKind.Cancel:
                    return S.Colored("⨯ canceled ", S.MutedHex) + Node();
                case StrandTraceKind.Check:
                    return Node() + (e.Ok == true ? S.Colored("  is true", S.ToHex(S.Running), bold: true) : S.Colored("  is false", S.ToHex(S.Problem), bold: true));
                case StrandTraceKind.Held:
                    return S.Colored("⏸ Paused before ", S.ToHex(S.Problem), bold: true) + Node();
                default:
                    string color = e.Level == "error" ? S.MissingHex : e.Level == "warning" ? S.ToHex(S.Problem) : S.ValueHex;
                    return S.Colored("Log: ", S.MutedHex) + S.Colored(S.Escape(e.Text ?? ""), color);
            }
        }

        static string Reason(string reason) => reason switch
        {
            "restart" => "a new trigger restarted it",
            "disabled" => "the component was disabled",
            "destroyed" => "the object was destroyed",
            "stopped" => "Stop all / the debugger",
            _ => reason,
        };

        /// <summary>Two spaces per nesting level: instructions/1/then/0 is one level in.</summary>
        static string Indent(string path)
        {
            int slashes = 0;
            foreach (char c in path) if (c == '/') slashes++;
            int depth = Math.Max(0, (slashes - 1) / 2);
            return depth == 0 ? "" : new string(' ', depth * 3);
        }

        /// <summary>The Inspector sentence of the node at a path ("3. If (keys) ≥ 1"), as rich text.</summary>
        public static string Sentence(StrandEventRecord record, string path)
        {
            var cache = Sentences.GetOrCreateValue(record);
            if (cache.TryGetValue(path, out var text)) return text;
            text = MakeSentence(record, path);
            cache[path] = text;
            return text;
        }

        static string MakeSentence(StrandEventRecord record, string path)
        {
            var node = Find(record, path);
            string number = "";
            int slash = path.LastIndexOf('/');
            if (slash >= 0 && int.TryParse(path.Substring(slash + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int index)
                && !path.Contains("/conditions/") && !path.StartsWith("triggers", StringComparison.Ordinal))
                number = (index + 1).ToString(CultureInfo.InvariantCulture) + ". ";
            string? type = node?.Str("type");
            if (node == null || type == null || !StrandCatalog.Current.TryGet(type, out var d))
                return number + S.Colored(S.Escape(type ?? path), S.MutedHex);
            var component = record.Component;
            string sentence = StrandSentences.Node(node, d, i => component != null ? component.GetReference(i) : null);
            if (node.Get("negate") is bool negate && negate) sentence = S.Colored("NOT ", S.MissingHex, bold: true) + sentence;
            return number + sentence;
        }

        static JObject? Find(StrandEventRecord record, string path)
        {
            if (record.DocumentJson == null) return null;
            JObject? doc;
            if (!Documents.TryGetValue(record, out doc))
            {
                try { doc = JsonModel.Parse(record.DocumentJson) as JObject; }
                catch (FormatException) { doc = null; }
                if (doc == null) return null;
                Documents.Add(record, doc);
            }
            object? current = doc;
            var parts = path.Split('/');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                if (current is List<object?> list)
                {
                    if (!int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) || n < 0 || n >= list.Count) return null;
                    current = list[n];
                }
                else if (current is JObject obj)
                {
                    // Lists inside a node live under its params; the root lists do not.
                    current = i == 0 ? obj.Get(part) : (obj.Get("params") as JObject)?.Get(part);
                }
                else return null;
            }
            return current as JObject;
        }
    }
}
