using System;
using System.Collections.Generic;
using Strand.Json;

namespace Strand.Documents
{
    public enum ReentryPolicy { Ignore, Restart, Queue, Parallel }

    /// <summary>
    /// A Node as written in a document (format §2): Triggers, Instructions and Conditions share this
    /// shape. Parameters stay as raw JSON until the Event is compiled against a catalog.
    /// </summary>
    public sealed class NodeData
    {
        static readonly IReadOnlyList<KeyValuePair<string, JsonValue>> NoParams = new KeyValuePair<string, JsonValue>[0];

        public NodeData(string type, IReadOnlyList<KeyValuePair<string, JsonValue>>? parameters = null)
        {
            Type = type ?? throw new ArgumentNullException(nameof(type));
            Params = parameters ?? NoParams;
        }

        public string Type { get; }
        public string? Key { get; set; }
        public bool Enabled { get; set; } = true;
        public bool Breakpoint { get; set; }
        public string? Note { get; set; }
        public bool Negate { get; set; }
        public IReadOnlyList<KeyValuePair<string, JsonValue>> Params { get; }

        /// <summary>The JSON this node was read from, if any (keeps unknown and <c>x-</c> fields).</summary>
        public JsonValue? Source { get; private set; }

        public bool TryGetParam(string name, out JsonValue value)
        {
            for (int i = Params.Count - 1; i >= 0; i--)
            {
                if (Params[i].Key == name) { value = Params[i].Value; return true; }
            }
            value = JsonValue.Null;
            return false;
        }

        /// <summary>Reads a node leniently: structural problems surface during validation.</summary>
        public static NodeData FromJson(JsonValue json)
        {
            if (json.Kind != JsonKind.Object) return new NodeData("") { Source = json };
            var p = json["params"];
            var node = new NodeData(json.GetString("type") ?? "", p != null && p.Kind == JsonKind.Object ? p.Properties : null)
            {
                Key = json.GetString("key"),
                Enabled = json.GetBool("enabled", true),
                Breakpoint = json.GetBool("breakpoint", false),
                Note = json.GetString("note"),
                Negate = json.GetBool("negate", false),
                Source = json,
            };
            return node;
        }
    }

    public sealed class ReentryOptions
    {
        public static readonly ReentryOptions Default = new ReentryOptions(ReentryPolicy.Ignore, null);

        public ReentryOptions(ReentryPolicy policy, int? limit)
        {
            Policy = policy;
            Limit = limit;
        }

        public ReentryPolicy Policy { get; }
        /// <summary>The explicit limit, or null for the default (queue 1, parallel 4).</summary>
        public int? Limit { get; }
        public int EffectiveLimit => Limit ?? (Policy == ReentryPolicy.Parallel ? 4 : 1);

        public static bool TryParsePolicy(string? text, out ReentryPolicy policy)
        {
            switch (text)
            {
                case "ignore": policy = ReentryPolicy.Ignore; return true;
                case "restart": policy = ReentryPolicy.Restart; return true;
                case "queue": policy = ReentryPolicy.Queue; return true;
                case "parallel": policy = ReentryPolicy.Parallel; return true;
                default: policy = ReentryPolicy.Ignore; return false;
            }
        }
    }

    /// <summary>An Event document (format §1).</summary>
    public sealed class EventDocument
    {
        public const string CurrentFormat = "strand.event/0";

        public EventDocument(string id, IReadOnlyList<NodeData> triggers, IReadOnlyList<NodeData> instructions)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Triggers = triggers ?? throw new ArgumentNullException(nameof(triggers));
            Instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));
        }

        public string Format { get; set; } = CurrentFormat;
        public string Id { get; }
        public string? Name { get; set; }
        public string? Note { get; set; }
        public bool Enabled { get; set; } = true;
        public ReentryOptions Reentry { get; set; } = ReentryOptions.Default;
        public IReadOnlyList<NodeData> Triggers { get; }
        public IReadOnlyList<NodeData> Instructions { get; }

        /// <summary>The JSON this document was read from, if any.</summary>
        public JsonValue? Source { get; private set; }

        public static EventDocument Parse(string json) => FromJson(JsonValue.Parse(json));

        /// <summary>
        /// Reads a document leniently. Catalog problems (and reentry values that do not parse) are
        /// reported by <see cref="Strand.Catalog.Validator"/>, which looks at <see cref="Source"/>.
        /// </summary>
        public static EventDocument FromJson(JsonValue json)
        {
            if (json.Kind != JsonKind.Object) throw new FormatException("An Event document must be a JSON object");
            var doc = new EventDocument(json.GetString("id") ?? "", ReadList(json["triggers"]), ReadList(json["instructions"]))
            {
                Format = json.GetString("format") ?? "",
                Name = json.GetString("name"),
                Note = json.GetString("note"),
                Enabled = json.GetBool("enabled", true),
                Source = json,
            };
            var reentry = json["reentry"];
            if (reentry != null && reentry.Kind == JsonKind.Object)
            {
                ReentryOptions.TryParsePolicy(reentry.GetString("policy"), out var policy);
                var limitJson = reentry["limit"];
                int? limit = limitJson != null && limitJson.Kind == JsonKind.Number && limitJson.AsNumber >= 1 && limitJson.AsNumber <= int.MaxValue
                    ? (int)limitJson.AsNumber : (int?)null;
                doc.Reentry = new ReentryOptions(policy, limit);
            }
            return doc;
        }

        static IReadOnlyList<NodeData> ReadList(JsonValue? json)
        {
            if (json == null || json.Kind != JsonKind.Array) return new NodeData[0];
            var list = new NodeData[json.Items.Count];
            for (int i = 0; i < list.Length; i++) list[i] = NodeData.FromJson(json.Items[i]);
            return list;
        }
    }
}
