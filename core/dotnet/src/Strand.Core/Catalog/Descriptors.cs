using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Strand.Json;
using Strand.Runtime;

namespace Strand.Catalog
{
    public enum NodeKind { Trigger, Instruction, Condition, Signal }

    public enum ParamType { Any, Number, Integer, String, Bool, Enum, Values, Instructions, Conditions, Vector2, Vector3, Color, Object, Asset }

    /// <summary>Color literals: <c>#RRGGBB</c> or <c>#RRGGBBAA</c> (format §3).</summary>
    public static class ColorText
    {
        public static bool IsValid(string text)
        {
            if (text == null || (text.Length != 7 && text.Length != 9) || text[0] != '#') return false;
            for (int i = 1; i < text.Length; i++)
            {
                char c = text[i];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))) return false;
            }
            return true;
        }

        /// <summary>Parses a color literal into red, green, blue and alpha in 0..1.</summary>
        public static bool TryParse(string text, out double r, out double g, out double b, out double a)
        {
            r = g = b = 0; a = 1;
            if (!IsValid(text)) return false;
            r = Hex(text, 1) / 255.0;
            g = Hex(text, 3) / 255.0;
            b = Hex(text, 5) / 255.0;
            if (text.Length == 9) a = Hex(text, 7) / 255.0;
            return true;
        }

        static int Hex(string s, int i) => System.Convert.ToInt32(s.Substring(i, 2), 16);
    }

    /// <summary>One parameter of a node: name, type, default and, for enums, the allowed values.</summary>
    public sealed class ParamDescriptor
    {
        static readonly string[] NoValues = new string[0];

        ParamDescriptor(string name, ParamType type, JsonValue? defaultValue, string[]? enumValues)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("A parameter needs a name", nameof(name));
            Name = name;
            Type = type;
            Default = defaultValue;
            EnumValues = enumValues ?? NoValues;
            if (defaultValue != null) DefaultValue = ParamValue.FromDefault(type, defaultValue);
        }

        public string Name { get; }
        public ParamType Type { get; }
        /// <summary>The catalog default, or null when the parameter is required.</summary>
        public JsonValue? Default { get; }
        public bool Required => Default == null;
        public IReadOnlyList<string> EnumValues { get; }
        public string? Description { get; set; }
        /// <summary>Presentation hint for editors, such as <c>input</c>, <c>multiline</c> or <c>audio</c>. Never changes behaviour.</summary>
        public string? Hint { get; set; }
        /// <summary>A display label for editors; null means the name, made readable.</summary>
        public string? Label { get; set; }

        Dictionary<string, string>? optionLabels;

        /// <summary>Display labels for enum values, for example <c>eq</c> shown as <c>=</c>. Presentation only.</summary>
        public IReadOnlyDictionary<string, string> OptionLabels => optionLabels ?? (IReadOnlyDictionary<string, string>)EmptyLabels;
        static readonly Dictionary<string, string> EmptyLabels = new Dictionary<string, string>();

        /// <summary>The display label of an enum value: its option label, or the value itself.</summary>
        public string OptionLabel(string value) => optionLabels != null && optionLabels.TryGetValue(value, out var label) ? label : value;

        public ParamDescriptor WithOptionLabel(string value, string label)
        {
            if (Array.IndexOf((string[])EnumValues, value) < 0) throw new ArgumentException($"'{value}' is not a value of '{Name}'", nameof(value));
            (optionLabels ??= new Dictionary<string, string>())[value] = label;
            return this;
        }

        public ParamDescriptor WithHint(string hint) { Hint = hint; return this; }
        public ParamDescriptor WithLabel(string label) { Label = label; return this; }
        public ParamDescriptor WithDescription(string description) { Description = description; return this; }

        internal ParamValue? DefaultValue { get; }

        public static ParamDescriptor Any(string name, JsonValue? defaultValue) => new ParamDescriptor(name, ParamType.Any, defaultValue, null);
        public static ParamDescriptor Number(string name, double? defaultValue = 0) => new ParamDescriptor(name, ParamType.Number, defaultValue is double d ? JsonValue.FromNumber(d) : null, null);
        public static ParamDescriptor Integer(string name, long? defaultValue = 0) => new ParamDescriptor(name, ParamType.Integer, defaultValue is long l ? JsonValue.FromNumber(l) : null, null);
        public static ParamDescriptor String(string name, string? defaultValue = "") => new ParamDescriptor(name, ParamType.String, defaultValue != null ? JsonValue.FromString(defaultValue) : null, null);
        public static ParamDescriptor Bool(string name, bool? defaultValue = false) => new ParamDescriptor(name, ParamType.Bool, defaultValue is bool b ? JsonValue.FromBool(b) : null, null);
        public static ParamDescriptor Values(string name) => new ParamDescriptor(name, ParamType.Values, JsonValue.FromArray(new JsonValue[0]), null);
        public static ParamDescriptor Instructions(string name) => new ParamDescriptor(name, ParamType.Instructions, JsonValue.FromArray(new JsonValue[0]), null);
        public static ParamDescriptor Conditions(string name) => new ParamDescriptor(name, ParamType.Conditions, JsonValue.FromArray(new JsonValue[0]), null);

        public static ParamDescriptor Vector2(string name, double x = 0, double y = 0) =>
            new ParamDescriptor(name, ParamType.Vector2, JsonValue.FromArray(new[] { JsonValue.FromNumber(x), JsonValue.FromNumber(y) }), null);
        public static ParamDescriptor Vector3(string name, double x = 0, double y = 0, double z = 0) =>
            new ParamDescriptor(name, ParamType.Vector3, JsonValue.FromArray(new[] { JsonValue.FromNumber(x), JsonValue.FromNumber(y), JsonValue.FromNumber(z) }), null);
        public static ParamDescriptor Color(string name, string defaultValue = "#FFFFFF") =>
            ColorText.IsValid(defaultValue) ? new ParamDescriptor(name, ParamType.Color, JsonValue.FromString(defaultValue), null)
            : throw new ArgumentException("Invalid color", nameof(defaultValue));
        /// <summary>An object reference. Null (the default) means the Event's owner for nodes that act on an object.</summary>
        public static ParamDescriptor Object(string name) => new ParamDescriptor(name, ParamType.Object, JsonValue.Null, null);
        public static ParamDescriptor Asset(string name) => new ParamDescriptor(name, ParamType.Asset, JsonValue.Null, null);

        public static ParamDescriptor Enum(string name, string defaultValue, params string[] values)
        {
            if (values == null || values.Length == 0) throw new ArgumentException("An enum needs values", nameof(values));
            if (Array.IndexOf(values, defaultValue) < 0) throw new ArgumentException("The default must be one of the values", nameof(defaultValue));
            return new ParamDescriptor(name, ParamType.Enum, JsonValue.FromString(defaultValue), values);
        }

        public static string TypeName(ParamType type) => type switch
        {
            ParamType.Any => "any",
            ParamType.Number => "number",
            ParamType.Integer => "integer",
            ParamType.String => "string",
            ParamType.Bool => "bool",
            ParamType.Enum => "enum",
            ParamType.Values => "values",
            ParamType.Instructions => "instructions",
            ParamType.Conditions => "conditions",
            ParamType.Vector2 => "vector2",
            ParamType.Vector3 => "vector3",
            ParamType.Color => "color",
            ParamType.Object => "object",
            _ => "asset",
        };
    }

    /// <summary>
    /// Describes a node type: its stable id, kind, parameters and implementation. The catalog of
    /// descriptors drives validation, editors, documentation and the MCP server.
    /// </summary>
    public sealed class NodeDescriptor
    {
        static readonly Regex IdPattern = new Regex("^[a-z][a-z0-9-]*(\\.[a-z][a-z0-9-]*)+@[0-9]+$", RegexOptions.CultureInvariant);

        NodeDescriptor(string id, NodeKind kind, string title, ParamDescriptor[] parameters)
        {
            if (id == null || !IdPattern.IsMatch(id)) throw new ArgumentException($"Invalid NodeId '{id}'", nameof(id));
            Id = id;
            Kind = kind;
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Params = parameters ?? new ParamDescriptor[0];
            for (int i = 0; i < Params.Count; i++)
                for (int j = 0; j < i; j++)
                    if (Params[i].Name == Params[j].Name) throw new ArgumentException($"Duplicate parameter '{Params[i].Name}' in {id}");
        }

        public string Id { get; }
        public NodeKind Kind { get; }
        public string Title { get; }
        public string? Description { get; set; }
        public IReadOnlyList<ParamDescriptor> Params { get; }
        /// <summary>For Signals: the type of the returned value.</summary>
        public ParamType Returns { get; private set; } = ParamType.Any;

        internal Func<Instruction>? CreateInstruction { get; private set; }
        internal Condition? Condition { get; private set; }
        internal Signal? Signal { get; private set; }

        /// <summary>The parameter with this name, or null.</summary>
        public ParamDescriptor? Param(string name)
        {
            int i = IndexOf(name);
            return i < 0 ? null : Params[i];
        }

        public int IndexOf(string name)
        {
            for (int i = 0; i < Params.Count; i++) if (Params[i].Name == name) return i;
            return -1;
        }

        public static NodeDescriptor Trigger(string id, string title, params ParamDescriptor[] parameters) =>
            new NodeDescriptor(id, NodeKind.Trigger, title, parameters);

        /// <summary>
        /// Describes an Instruction. <paramref name="factory"/> is called each time the Instruction is
        /// entered; it may return a shared instance when the Instruction keeps no state.
        /// </summary>
        public static NodeDescriptor Instruction(string id, string title, Func<Instruction> factory, params ParamDescriptor[] parameters) =>
            new NodeDescriptor(id, NodeKind.Instruction, title, parameters) { CreateInstruction = factory ?? throw new ArgumentNullException(nameof(factory)) };

        public static NodeDescriptor ForCondition(string id, string title, Condition condition, params ParamDescriptor[] parameters) =>
            new NodeDescriptor(id, NodeKind.Condition, title, parameters) { Condition = condition ?? throw new ArgumentNullException(nameof(condition)) };

        public static NodeDescriptor ForCondition(string id, string title, Func<NodeContext, bool> check, params ParamDescriptor[] parameters) =>
            ForCondition(id, title, new LambdaCondition(check), parameters);

        public static NodeDescriptor ForSignal(string id, string title, ParamType returns, Signal signal, params ParamDescriptor[] parameters) =>
            new NodeDescriptor(id, NodeKind.Signal, title, parameters) { Returns = returns, Signal = signal ?? throw new ArgumentNullException(nameof(signal)) };

        public static NodeDescriptor ForSignal(string id, string title, ParamType returns, Func<NodeContext, Values.Value> get, params ParamDescriptor[] parameters) =>
            ForSignal(id, title, returns, new LambdaSignal(get), parameters);

        public NodeDescriptor WithDescription(string description)
        {
            Description = description;
            return this;
        }

        /// <summary>
        /// An icon name for editors. Names come from the Lucide icon set (lucide.dev), so every editor
        /// can draw the same picture. Presentation only.
        /// </summary>
        public string? Icon { get; private set; }

        /// <summary>
        /// A sentence that editors show as the node's title, with <c>{param}</c> placeholders for
        /// parameter values, for example "Move {target} by {offset} in {duration} s". Presentation only.
        /// </summary>
        public string? Summary { get; private set; }

        public NodeDescriptor WithIcon(string icon)
        {
            Icon = icon;
            return this;
        }

        public NodeDescriptor WithSummary(string summary)
        {
            Summary = summary;
            return this;
        }

        /// <summary>
        /// Set when the node should no longer be used: a short note, usually naming its replacement.
        /// Deprecated nodes keep working; editors hide them from pickers.
        /// </summary>
        public string? Deprecated { get; private set; }

        public NodeDescriptor WithDeprecated(string note)
        {
            Deprecated = note;
            return this;
        }

        /// <summary>The module that defines the node: the first segment of its id (<c>core</c>, <c>audio</c>…).</summary>
        public string Module => Id.Substring(0, Id.IndexOf('.'));

        /// <summary>The node's category: the second segment of its id (<c>control</c>, <c>variables</c>…).</summary>
        public string Category
        {
            get
            {
                int first = Id.IndexOf('.');
                int second = Id.IndexOf('.', first + 1);
                return second < 0 ? Id.Substring(first + 1, Id.IndexOf('@') - first - 1) : Id.Substring(first + 1, second - first - 1);
            }
        }

        sealed class LambdaCondition : Condition
        {
            readonly Func<NodeContext, bool> check;
            public LambdaCondition(Func<NodeContext, bool> check) { this.check = check ?? throw new ArgumentNullException(nameof(check)); }
            protected override bool Check(NodeContext ctx) => check(ctx);
        }

        sealed class LambdaSignal : Signal
        {
            readonly Func<NodeContext, Values.Value> get;
            public LambdaSignal(Func<NodeContext, Values.Value> get) { this.get = get ?? throw new ArgumentNullException(nameof(get)); }
            protected override Values.Value Get(NodeContext ctx) => get(ctx);
        }
    }

    /// <summary>
    /// Base class of Instruction implementations. A new instance is created each time the node is
    /// entered, so fields can hold the activation's state (a start time, a loop counter…).
    /// </summary>
    public abstract class Instruction
    {
        /// <summary>Called when the list reaches this node.</summary>
        protected abstract Step Enter(InstructionContext ctx);

        /// <summary>Called on each tick after the node suspended with <see cref="Step.Running"/>.</summary>
        protected virtual Step Tick(InstructionContext ctx) =>
            throw new InvalidOperationException($"{GetType().Name} suspended but does not override Tick");

        /// <summary>
        /// Called when a list pushed by this node ends. By default the node finishes, propagating
        /// break, continue and stop outward (execution §7).
        /// </summary>
        protected virtual Step ChildEnded(InstructionContext ctx, ListOutcome outcome) => Propagate(outcome);

        /// <summary>Called when the run is canceled while this node is active.</summary>
        protected virtual void Cancel(InstructionContext ctx) { }

        // The Host calls the protected methods through these, so implementations override them with
        // plain "protected" whether they live in the core's assembly or another one (Godot and
        // MonoGame compile the core into the game's assembly).
        internal Step RunEnter(InstructionContext ctx) => Enter(ctx);
        internal Step RunTick(InstructionContext ctx) => Tick(ctx);
        internal Step RunChildEnded(InstructionContext ctx, ListOutcome outcome) => ChildEnded(ctx, outcome);
        internal void RunCancel(InstructionContext ctx) => Cancel(ctx);

        public static Step Propagate(ListOutcome outcome) => outcome switch
        {
            ListOutcome.Done => Step.Next,
            ListOutcome.Break => Step.JumpTo(Jump.Break),
            ListOutcome.Continue => Step.JumpTo(Jump.Continue),
            _ => Step.JumpTo(Jump.Stop),
        };
    }

    /// <summary>Base class of Condition implementations. Stateless and synchronous.</summary>
    public abstract class Condition
    {
        protected abstract bool Check(NodeContext ctx);

        internal bool RunCheck(NodeContext ctx) => Check(ctx);
    }

    /// <summary>Base class of Signal implementations. Stateless and synchronous.</summary>
    public abstract class Signal
    {
        protected abstract Values.Value Get(NodeContext ctx);

        internal Values.Value RunGet(NodeContext ctx) => Get(ctx);
    }

    /// <summary>The set of node types a Host knows. Thread-safe for reading once built.</summary>
    public sealed class NodeCatalog
    {
        readonly Dictionary<string, NodeDescriptor> nodes = new Dictionary<string, NodeDescriptor>(StringComparer.Ordinal);
        readonly List<NodeDescriptor> ordered = new List<NodeDescriptor>();

        public IReadOnlyList<NodeDescriptor> All => ordered;

        public NodeCatalog Add(NodeDescriptor descriptor)
        {
            if (descriptor == null) throw new ArgumentNullException(nameof(descriptor));
            if (nodes.ContainsKey(descriptor.Id)) throw new ArgumentException($"{descriptor.Id} is already in the catalog");
            nodes.Add(descriptor.Id, descriptor);
            ordered.Add(descriptor);
            return this;
        }

        public bool TryGet(string id, out NodeDescriptor descriptor) => nodes.TryGetValue(id, out descriptor!);

        public bool TryGet(string id, NodeKind kind, out NodeDescriptor descriptor) =>
            nodes.TryGetValue(id, out descriptor!) && descriptor.Kind == kind;

        /// <summary>A catalog with the <c>core</c> nodes of spec v0.</summary>
        public static NodeCatalog CreateCore() => Nodes.CoreNodes.AddTo(new NodeCatalog());
    }
}
