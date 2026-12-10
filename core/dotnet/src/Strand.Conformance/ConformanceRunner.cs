using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Strand.Catalog;
using Strand.Diagnostics;
using Strand.Documents;
using Strand.Json;
using Strand.Runtime;
using Strand.Values;

namespace Strand.Conformance
{
    public sealed class CaseResult
    {
        public CaseResult(string id, IReadOnlyList<string> failures, IReadOnlyList<JsonValue> observed)
        {
            Id = id;
            Failures = failures;
            Observed = observed;
        }

        public string Id { get; }
        public bool Passed => Failures.Count == 0;
        public IReadOnlyList<string> Failures { get; }
        public IReadOnlyList<JsonValue> Observed { get; }
    }

    /// <summary>Runs conformance cases as described in conformance/README.md.</summary>
    public static class ConformanceRunner
    {
        public static IReadOnlyList<string> FindCases(string directory) =>
            Directory.GetFiles(directory, "*.json", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal).ToList();

        public static CaseResult RunFile(string path, NodeCatalog? catalog = null) => Run(JsonValue.Parse(File.ReadAllText(path)), catalog);

        public static CaseResult Run(JsonValue c, NodeCatalog? catalog = null)
        {
            catalog ??= NodeCatalog.CreateCore();
            string id = c.GetString("id") ?? "(no id)";
            try
            {
                return c["expectProblems"] != null ? RunValidation(id, c, catalog) : RunTrace(id, c, catalog);
            }
            catch (Exception e)
            {
                return new CaseResult(id, new[] { "runner error: " + e }, new JsonValue[0]);
            }
        }

        static CaseResult RunValidation(string id, JsonValue c, NodeCatalog catalog)
        {
            var problems = Validator.Validate(EventDocument.FromJson(c["event"]!), catalog)
                .Select(p => JsonValue.FromObject(new[]
                {
                    new KeyValuePair<string, JsonValue>("path", JsonValue.FromString(p.Path)),
                    new KeyValuePair<string, JsonValue>("code", JsonValue.FromString(p.Code)),
                    new KeyValuePair<string, JsonValue>("message", JsonValue.FromString(p.Message)),
                })).ToList();
            var left = new List<JsonValue>(problems);
            var failures = new List<string>();
            foreach (var expected in c["expectProblems"]!.Items)
            {
                int index = left.FindIndex(p => Matches(expected, p.TryGet));
                if (index < 0) failures.Add($"missing problem {expected}");
                else left.RemoveAt(index);
            }
            foreach (var extra in left) failures.Add($"unexpected problem {extra}");
            return new CaseResult(id, failures, problems);
        }

        static CaseResult RunTrace(string id, JsonValue c, NodeCatalog catalog)
        {
            var trace = new List<TraceEvent>();
            var host = new Host(catalog) { Tracer = trace.Add };
            var vars = c["vars"];
            if (vars != null)
            {
                foreach (var scope in vars.Properties)
                    foreach (var v in scope.Value.Properties)
                        host.Variables.Set(Variables.ParseScope(scope.Key), v.Key, ToValue(v.Value));
            }
            var ev = host.Load(EventDocument.FromJson(c["event"]!));

            foreach (var step in c["steps"]!.Items)
            {
                if (step.TryGet("command", out var command))
                {
                    var target = step.GetString("target");
                    var ps = step["params"];
                    Dictionary<string, Value>? parameters = null;
                    if (ps != null)
                    {
                        parameters = new Dictionary<string, Value>();
                        foreach (var p in ps.Properties) parameters[p.Key] = ToValue(p.Value);
                    }
                    ev.SendCommand(command.AsString, target, parameters);
                }
                else if (step.TryGet("tick", out var dt))
                {
                    int times = step.TryGet("times", out var t) ? (int)t.AsNumber : 1;
                    double? real = step.TryGet("real", out var r) ? r.AsNumber : (double?)null;
                    for (int i = 0; i < times; i++) host.Tick(dt.AsNumber, real);
                }
                else if (step["enable"] != null) ev.Enable();
                else if (step["disable"] != null) ev.Disable();
                else if (step["stop"] != null) ev.Stop();
                else if (step.TryGet("set", out var set))
                {
                    var scope = Variables.ParseScope(set.GetString("scope") ?? "global");
                    host.Variables.Set(scope, set.GetString("name")!, ToValue(set["value"]!));
                }
                else throw new FormatException("unknown step " + step);
            }

            var observe = new HashSet<string>(c["observe"]!.Items.Select(i => i.AsString));
            var observed = trace.Where(e => observe.Contains(e.Name)).ToList();
            var expect = c["expect"]!.Items;
            var failures = new List<string>();
            for (int i = 0; i < Math.Max(observed.Count, expect.Count); i++)
            {
                if (i >= expect.Count) { failures.Add($"[{i}] unexpected {observed[i]}"); continue; }
                if (i >= observed.Count) { failures.Add($"[{i}] missing {expect[i]}"); continue; }
                var e = observed[i];
                if (!Matches(expect[i], e.TryGetField)) failures.Add($"[{i}] expected {expect[i]}, got {e}");
            }
            return new CaseResult(id, failures, observed.Select(e => e.ToJson()).ToList());
        }

        delegate bool FieldReader(string name, out JsonValue value);

        static bool Matches(JsonValue expected, FieldReader read)
        {
            foreach (var field in expected.Properties)
            {
                if (!read(field.Key, out var actual) || !JsonValue.DeepEquals(field.Value, actual)) return false;
            }
            return true;
        }

        static Value ToValue(JsonValue json) =>
            Value.TryFromJson(json, out var v) ? v : throw new FormatException("not a value: " + json);
    }
}
