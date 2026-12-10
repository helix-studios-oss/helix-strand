using System;
using System.Collections.Generic;
using Strand.Documents;
using Strand.Json;
using Strand.Values;

namespace Strand.Catalog
{
    public static class ProblemCodes
    {
        public const string InvalidFormat = "invalid-format";
        public const string UnknownNode = "unknown-node";
        public const string UnknownParameter = "unknown-parameter";
        public const string MissingParameter = "missing-parameter";
        public const string InvalidValue = "invalid-value";
    }

    /// <summary>A validation problem (format §6).</summary>
    public sealed class Problem
    {
        public Problem(string path, string code, string message) { Path = path; Code = code; Message = message; }
        public string Path { get; }
        public string Code { get; }
        public string Message { get; }
        public override string ToString() => $"{Path}: {Code}: {Message}";
    }

    public sealed class ValidationException : Exception
    {
        public ValidationException(IReadOnlyList<Problem> problems)
            : base("Invalid Event document:" + Environment.NewLine + string.Join(Environment.NewLine, problems)) { Problems = problems; }
        public IReadOnlyList<Problem> Problems { get; }
    }

    /// <summary>A parameter value resolved against the catalog.</summary>
    sealed class ParamValue
    {
        public enum ParamKind : byte { Literal, Signal, List, Nodes }

        static readonly CompiledNode[] NoNodes = new CompiledNode[0];
        static readonly ParamValue[] NoItems = new ParamValue[0];

        public ParamKind Kind;
        public Value Literal;
        public CompiledNode? Signal;
        public ParamValue[] Items = NoItems;
        public CompiledNode[] Nodes = NoNodes;

        public static ParamValue FromLiteral(Value v) => new ParamValue { Kind = ParamKind.Literal, Literal = v };

        public static ParamValue FromDefault(ParamType type, JsonValue json)
        {
            switch (type)
            {
                case ParamType.Instructions:
                case ParamType.Conditions: return new ParamValue { Kind = ParamKind.Nodes };
                case ParamType.Values: return new ParamValue { Kind = ParamKind.List };
                default:
                    if (!Value.TryFromJson(json, out var v)) throw new ArgumentException("Defaults must be literals");
                    return FromLiteral(v);
            }
        }
    }

    /// <summary>A node with its descriptor and compiled parameters.</summary>
    public sealed class CompiledNode
    {
        internal CompiledNode(NodeData data, NodeDescriptor descriptor, ParamValue?[] parameters)
        {
            Data = data;
            Descriptor = descriptor;
            Params = parameters;
        }

        public NodeData Data { get; }
        public NodeDescriptor Descriptor { get; }
        public bool Enabled => Data.Enabled;
        internal ParamValue?[] Params { get; }

        /// <summary>
        /// Reads a parameter written as a literal (or left at its default). Returns false for Signals,
        /// which only have a value inside a run. Adapters use it to match Triggers (a key, a tag…).
        /// </summary>
        public bool TryGetLiteral(string name, out Value value)
        {
            int index = Descriptor.IndexOf(name);
            if (index >= 0)
            {
                var pv = Param(index);
                if (pv.Kind == ParamValue.ParamKind.Literal) { value = pv.Literal; return true; }
            }
            value = Value.Null;
            return false;
        }

        internal ParamValue Param(int index) =>
            Params[index] ?? Descriptor.Params[index].DefaultValue ?? throw new InvalidOperationException("missing required parameter");
    }

    /// <summary>An Event document resolved against a catalog, ready to run.</summary>
    public sealed class CompiledEvent
    {
        internal CompiledEvent(EventDocument document, CompiledNode[] triggers, CompiledNode[] instructions)
        {
            Document = document;
            TriggerArray = triggers;
            InstructionArray = instructions;
        }

        public EventDocument Document { get; }
        public IReadOnlyList<CompiledNode> Triggers => TriggerArray;
        public IReadOnlyList<CompiledNode> Instructions => InstructionArray;
        internal CompiledNode[] TriggerArray { get; }
        internal CompiledNode[] InstructionArray { get; }

        Dictionary<CompiledNode, string>? paths;

        /// <summary>
        /// The document path of a node of this Event ("instructions/2/conditions/0"), or null.
        /// For debuggers; the index is built on first use.
        /// </summary>
        public string? PathOf(CompiledNode node)
        {
            if (paths == null)
            {
                var index = new Dictionary<CompiledNode, string>();
                AddList(index, TriggerArray, "triggers");
                AddList(index, InstructionArray, "instructions");
                paths = index;
            }
            return paths.TryGetValue(node, out var path) ? path : null;
        }

        static void AddList(Dictionary<CompiledNode, string> index, CompiledNode[] list, string path)
        {
            for (int i = 0; i < list.Length; i++)
                AddNode(index, list[i], path + "/" + i.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        static void AddNode(Dictionary<CompiledNode, string> index, CompiledNode node, string path)
        {
            index[node] = path;
            var ps = node.Descriptor.Params;
            for (int i = 0; i < ps.Count && i < node.Params.Length; i++)
                if (node.Params[i] is ParamValue pv) AddValue(index, pv, path + "/" + ps[i].Name);
        }

        static void AddValue(Dictionary<CompiledNode, string> index, ParamValue pv, string path)
        {
            switch (pv.Kind)
            {
                case ParamValue.ParamKind.Nodes: AddList(index, pv.Nodes, path); break;
                case ParamValue.ParamKind.Signal: AddNode(index, pv.Signal!, path); break;
                case ParamValue.ParamKind.List:
                    for (int i = 0; i < pv.Items.Length; i++)
                        AddValue(index, pv.Items[i], path + "/" + i.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    break;
            }
        }
    }

    /// <summary>Validates documents against a catalog (format §6) and compiles them.</summary>
    public static class Validator
    {
        public static IReadOnlyList<Problem> Validate(EventDocument document, NodeCatalog catalog)
        {
            var c = new Compilation(catalog);
            c.CompileEvent(document);
            return c.Problems;
        }

        /// <summary>Compiles a document. Throws <see cref="ValidationException"/> if it is invalid.</summary>
        public static CompiledEvent Compile(EventDocument document, NodeCatalog catalog)
        {
            var c = new Compilation(catalog);
            var compiled = c.CompileEvent(document);
            if (c.Problems.Count > 0) throw new ValidationException(c.Problems);
            return compiled;
        }

        sealed class Compilation
        {
            readonly NodeCatalog catalog;
            public readonly List<Problem> Problems = new List<Problem>();

            public Compilation(NodeCatalog catalog) { this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog)); }

            void Add(string path, string code, string message) => Problems.Add(new Problem(path, code, message));

            public CompiledEvent CompileEvent(EventDocument doc)
            {
                if (doc.Format != EventDocument.CurrentFormat) Add("format", ProblemCodes.InvalidFormat, "expected " + EventDocument.CurrentFormat);
                CheckReentry(doc);
                var triggers = CompileList(doc.Triggers, NodeKind.Trigger, "triggers");
                var instructions = CompileList(doc.Instructions, NodeKind.Instruction, "instructions");
                return new CompiledEvent(doc, triggers, instructions);
            }

            void CheckReentry(EventDocument doc)
            {
                var reentry = doc.Source?["reentry"];
                if (reentry == null) return;
                if (!ReentryOptions.TryParsePolicy(reentry.GetString("policy"), out _))
                    Add("reentry/policy", ProblemCodes.InvalidValue, "expected ignore, restart, queue or parallel");
                var limit = reentry["limit"];
                if (limit != null && !(limit.Kind == JsonKind.Number && limit.AsNumber >= 1 && limit.AsNumber <= int.MaxValue && Math.Floor(limit.AsNumber) == limit.AsNumber))
                    Add("reentry/limit", ProblemCodes.InvalidValue, "expected an integer of at least 1");
            }

            CompiledNode[] CompileList(IReadOnlyList<NodeData> list, NodeKind kind, string path)
            {
                var result = new List<CompiledNode>(list.Count);
                for (int i = 0; i < list.Count; i++)
                {
                    var node = list[i];
                    string p = path + "/" + i;
                    if (!catalog.TryGet(node.Type, kind, out var descriptor))
                    {
                        Add(p, ProblemCodes.UnknownNode, $"unknown {KindName(kind)} {node.Type}");
                        continue;
                    }
                    result.Add(new CompiledNode(node, descriptor, CompileParams(descriptor, node.Params, p)));
                }
                return result.ToArray();
            }

            ParamValue?[] CompileParams(NodeDescriptor descriptor, IReadOnlyList<KeyValuePair<string, JsonValue>> raw, string path)
            {
                var values = new ParamValue?[descriptor.Params.Count];
                foreach (var pair in raw)
                {
                    if (pair.Key.StartsWith("x-", StringComparison.Ordinal)) continue;
                    string p = path + "/" + pair.Key;
                    int index = descriptor.IndexOf(pair.Key);
                    if (index < 0)
                    {
                        Add(p, ProblemCodes.UnknownParameter, "unknown parameter " + pair.Key);
                        continue;
                    }
                    var pdef = descriptor.Params[index];
                    if (pdef.Type == ParamType.Instructions || pdef.Type == ParamType.Conditions)
                    {
                        if (pair.Value.Kind != JsonKind.Array)
                        {
                            Add(p, ProblemCodes.InvalidValue, "expected a list of nodes");
                            continue;
                        }
                        var nodes = new NodeData[pair.Value.Items.Count];
                        for (int i = 0; i < nodes.Length; i++) nodes[i] = NodeData.FromJson(pair.Value.Items[i]);
                        var kind = pdef.Type == ParamType.Instructions ? NodeKind.Instruction : NodeKind.Condition;
                        values[index] = new ParamValue { Kind = ParamValue.ParamKind.Nodes, Nodes = CompileList(nodes, kind, p) };
                    }
                    else
                    {
                        values[index] = CompileValue(pair.Value, pdef.Type, pdef, p);
                    }
                }
                for (int i = 0; i < descriptor.Params.Count; i++)
                {
                    var pdef = descriptor.Params[i];
                    if (pdef.Required && !HasKey(raw, pdef.Name))
                        Add(path + "/" + pdef.Name, ProblemCodes.MissingParameter, "missing parameter " + pdef.Name);
                }
                return values;
            }

            ParamValue? CompileValue(JsonValue v, ParamType type, ParamDescriptor? pdef, string path)
            {
                string? signalId = v.Kind == JsonKind.Object ? v.GetString("signal") : null;
                if (signalId != null)
                {
                    if (!catalog.TryGet(signalId, NodeKind.Signal, out var sdesc))
                    {
                        Add(path, ProblemCodes.UnknownNode, "unknown signal " + signalId);
                        return null;
                    }
                    if (!ReturnsCompatible(sdesc.Returns, type))
                        Add(path, ProblemCodes.InvalidValue, $"{signalId} returns {ParamDescriptor.TypeName(sdesc.Returns)}, expected {ParamDescriptor.TypeName(type)}");
                    var rawParams = v["params"];
                    var parameters = rawParams != null && rawParams.Kind == JsonKind.Object ? rawParams.Properties : new KeyValuePair<string, JsonValue>[0];
                    var node = new NodeData(signalId, parameters);
                    return new ParamValue { Kind = ParamValue.ParamKind.Signal, Signal = new CompiledNode(node, sdesc, CompileParams(sdesc, parameters, path)) };
                }

                switch (type)
                {
                    case ParamType.Any:
                        if (v.Kind == JsonKind.Array)
                        {
                            foreach (var item in v.Items)
                                if (item.Kind != JsonKind.Number) { Add(path, ProblemCodes.InvalidValue, "expected a vector literal"); return null; }
                        }
                        else if (v.Kind == JsonKind.Object && !Value.IsReference(v, out _))
                        {
                            Add(path, ProblemCodes.InvalidValue, "expected a value");
                            return null;
                        }
                        Value.TryFromJson(v, out var any);
                        return ParamValue.FromLiteral(any);

                    case ParamType.Values:
                    {
                        if (v.Kind != JsonKind.Array)
                        {
                            Add(path, ProblemCodes.InvalidValue, "expected a list of values");
                            return null;
                        }
                        var items = new ParamValue[v.Items.Count];
                        bool ok = true;
                        for (int i = 0; i < items.Length; i++)
                        {
                            var item = CompileValue(v.Items[i], ParamType.Any, null, path + "/" + i);
                            if (item == null) ok = false; else items[i] = item;
                        }
                        return ok ? new ParamValue { Kind = ParamValue.ParamKind.List, Items = items } : null;
                    }

                    case ParamType.Enum:
                        if (v.Kind != JsonKind.String || pdef == null || !Contains(pdef.EnumValues, v.AsString))
                        {
                            Add(path, ProblemCodes.InvalidValue, "expected one of " + string.Join(", ", pdef?.EnumValues ?? new string[0]));
                            return null;
                        }
                        return ParamValue.FromLiteral(Value.FromText(v.AsString));

                    case ParamType.Number:
                    case ParamType.Integer:
                        if (v.Kind != JsonKind.Number) return Invalid(path, type);
                        return ParamValue.FromLiteral(Value.FromNumber(v.AsNumber));

                    case ParamType.String:
                        if (v.Kind != JsonKind.String) return Invalid(path, type);
                        return ParamValue.FromLiteral(Value.FromText(v.AsString));

                    case ParamType.Bool:
                        if (v.Kind != JsonKind.Bool) return Invalid(path, type);
                        return ParamValue.FromLiteral(Value.FromBool(v.AsBool));

                    case ParamType.Vector2:
                    case ParamType.Vector3:
                    {
                        int size = type == ParamType.Vector2 ? 2 : 3;
                        if (v.Kind != JsonKind.Array || v.Items.Count != size) return Invalid(path, type);
                        var components = new double[size];
                        for (int i = 0; i < size; i++)
                        {
                            if (v.Items[i].Kind != JsonKind.Number) return Invalid(path, type);
                            components[i] = v.Items[i].AsNumber;
                        }
                        return ParamValue.FromLiteral(Value.FromVector(components));
                    }

                    case ParamType.Color:
                        if (v.Kind != JsonKind.String || !ColorText.IsValid(v.AsString)) return Invalid(path, type);
                        return ParamValue.FromLiteral(Value.FromText(v.AsString));

                    case ParamType.Object:
                    case ParamType.Asset:
                    {
                        if (v.IsNull) return ParamValue.FromLiteral(Value.Null);
                        string expected = type == ParamType.Object ? "object" : "asset";
                        if (!Value.IsReference(v, out var reference) || reference!.Kind != expected) return Invalid(path, type);
                        return ParamValue.FromLiteral(Value.FromReference(reference));
                    }

                    default:
                        return Invalid(path, type);
                }
            }

            ParamValue? Invalid(string path, ParamType type)
            {
                Add(path, ProblemCodes.InvalidValue, "expected " + ParamDescriptor.TypeName(type));
                return null;
            }

            static bool ReturnsCompatible(ParamType returns, ParamType type)
            {
                if (returns == ParamType.Any || type == ParamType.Any) return true;
                if (type == ParamType.Number || type == ParamType.Integer) return returns == ParamType.Number;
                if (type == ParamType.Enum) return returns == ParamType.String;
                return returns == type;
            }

            static bool HasKey(IReadOnlyList<KeyValuePair<string, JsonValue>> raw, string key)
            {
                foreach (var pair in raw) if (pair.Key == key) return true;
                return false;
            }

            static bool Contains(IReadOnlyList<string> values, string value)
            {
                foreach (var v in values) if (v == value) return true;
                return false;
            }

            static string KindName(NodeKind kind) => kind switch
            {
                NodeKind.Trigger => "trigger",
                NodeKind.Instruction => "instruction",
                NodeKind.Condition => "condition",
                _ => "signal",
            };
        }
    }
}
