using System.Collections.Generic;
using Strand.Json;

namespace Strand.Catalog
{
    /// <summary>Exports a catalog as JSON: the machine-readable catalog used by editors, docs and the MCP server.</summary>
    public static class CatalogJson
    {
        public static JsonValue Export(NodeCatalog catalog)
        {
            var nodes = new List<JsonValue>();
            foreach (var d in catalog.All) nodes.Add(Export(d));
            return Obj(("format", JsonValue.FromString("strand.catalog/0")), ("nodes", JsonValue.FromArray(nodes)));
        }

        public static JsonValue Export(NodeDescriptor d)
        {
            var props = new List<KeyValuePair<string, JsonValue>>
            {
                P("id", JsonValue.FromString(d.Id)),
                P("kind", JsonValue.FromString(d.Kind.ToString().ToLowerInvariant())),
                P("title", JsonValue.FromString(d.Title)),
            };
            if (d.Description != null) props.Add(P("description", JsonValue.FromString(d.Description)));
            if (d.Icon != null) props.Add(P("icon", JsonValue.FromString(d.Icon)));
            if (d.Summary != null) props.Add(P("summary", JsonValue.FromString(d.Summary)));
            if (d.Deprecated != null) props.Add(P("deprecated", JsonValue.FromString(d.Deprecated)));
            if (d.Kind == NodeKind.Signal) props.Add(P("returns", JsonValue.FromString(ParamDescriptor.TypeName(d.Returns))));
            var ps = new List<JsonValue>();
            foreach (var p in d.Params)
            {
                var pp = new List<KeyValuePair<string, JsonValue>>
                {
                    P("name", JsonValue.FromString(p.Name)),
                    P("type", JsonValue.FromString(ParamDescriptor.TypeName(p.Type))),
                    P("required", JsonValue.FromBool(p.Required)),
                };
                if (p.Default != null) pp.Add(P("default", p.Default));
                if (p.EnumValues.Count > 0)
                {
                    var values = new List<JsonValue>();
                    foreach (var v in p.EnumValues) values.Add(JsonValue.FromString(v));
                    pp.Add(P("values", JsonValue.FromArray(values)));
                }
                if (p.Description != null) pp.Add(P("description", JsonValue.FromString(p.Description)));
                if (p.Label != null) pp.Add(P("label", JsonValue.FromString(p.Label)));
                if (p.Hint != null) pp.Add(P("hint", JsonValue.FromString(p.Hint)));
                if (p.OptionLabels.Count > 0)
                {
                    var labels = new List<KeyValuePair<string, JsonValue>>();
                    foreach (var v in p.EnumValues)
                        if (p.OptionLabels.TryGetValue(v, out var label)) labels.Add(P(v, JsonValue.FromString(label)));
                    pp.Add(P("optionLabels", JsonValue.FromObject(labels)));
                }
                ps.Add(JsonValue.FromObject(pp));
            }
            props.Add(P("params", JsonValue.FromArray(ps)));
            return JsonValue.FromObject(props);
        }

        static KeyValuePair<string, JsonValue> P(string k, JsonValue v) => new KeyValuePair<string, JsonValue>(k, v);

        static JsonValue Obj(params (string, JsonValue)[] props)
        {
            var list = new List<KeyValuePair<string, JsonValue>>();
            foreach (var (k, v) in props) list.Add(P(k, v));
            return JsonValue.FromObject(list);
        }
    }
}
