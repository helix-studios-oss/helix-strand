using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Strand.Mcp;

/// <summary>Writes the starting code of new nodes and modules, in the style of modules/example-lights.</summary>
public static partial class Scaffold
{
    [GeneratedRegex("^[a-z][a-z0-9-]*(\\.[a-z][a-z0-9-]*)+@[0-9]+$")]
    private static partial Regex IdPattern();

    static readonly string[] Kinds = { "instruction", "condition", "signal", "trigger" };
    static readonly string[] Types = { "any", "number", "integer", "string", "bool", "enum", "values", "instructions", "conditions", "vector2", "vector3", "color", "object", "asset" };

    /// <summary>A node: its registration, its class, a guide page and, for the core, a conformance case outline.</summary>
    public static JsonObject Node(string id, string kind, string title, JsonArray? parameters, string? description, string? summary, string? icon, string? returns, string engine)
    {
        if (!IdPattern().IsMatch(id)) throw new ToolError($"'{id}' is not a NodeId. Use <module>.<category>.<name>@<major>, lower case, for example game.player.heal@1.");
        kind = kind.Trim().ToLowerInvariant();
        if (Array.IndexOf(Kinds, kind) < 0) throw new ToolError("kind must be instruction, condition, signal or trigger.");
        if (engine != "unity" && engine != "core") throw new ToolError("engine must be unity or core.");
        var ps = (parameters ?? new JsonArray()).Select((p, i) => p as JsonObject ?? throw new ToolError($"params[{i}] must be an object with name and type.")).ToList();
        foreach (var p in ps)
        {
            var type = p["type"]?.GetValue<string>() ?? "";
            if (Array.IndexOf(Types, type) < 0) throw new ToolError($"Param {p["name"]}: unknown type '{type}'. Types: {string.Join(", ", Types)}.");
            if (p["name"]?.GetValue<string>() is not string n || n.Length == 0) throw new ToolError("Every param needs a name.");
            if (type == "enum" && p["values"] is not JsonArray) throw new ToolError($"Param {n}: an enum needs values.");
        }

        string className = Pascal(id[(id.LastIndexOf('.') + 1)..id.IndexOf('@')]);
        bool unity = engine == "unity";
        var code = new StringBuilder();
        code.AppendLine("// Registration: inside AddNodes(NodeCatalog catalog) of your IStrandNodeProvider" + (unity ? "" : " (or a catalog you build)") + ".");
        string paramList = ps.Count == 0 ? "" : ",\n        " + string.Join(",\n        ", ps.Select(Factory));
        string chain = Chain(description, icon, summary);
        switch (kind)
        {
            case "instruction":
                code.AppendLine($"catalog.Add(NodeDescriptor.Instruction(\"{id}\", \"{Esc(title)}\", () => new {className}(){paramList})");
                code.AppendLine($"    {chain});");
                code.AppendLine();
                code.AppendLine($"sealed class {className} : Instruction");
                code.AppendLine("{");
                code.AppendLine("    // A new instance per activation: fields can keep state (an end time, a counter).");
                code.AppendLine("    protected override Step Enter(InstructionContext ctx)");
                code.AppendLine("    {");
                foreach (var p in ps) code.AppendLine("        " + Read(p, unity));
                code.AppendLine("        // TODO: do the work. To wait, return Step.Running and override Tick.");
                code.AppendLine(ps.Any(p => p["type"]!.GetValue<string>() == "instructions")
                    ? $"        return Step.Push(\"{ps.First(p => p["type"]!.GetValue<string>() == "instructions")["name"]}\");"
                    : "        return Step.Next;");
                code.AppendLine("    }");
                code.AppendLine("}");
                break;
            case "condition":
                code.AppendLine($"catalog.Add(NodeDescriptor.ForCondition(\"{id}\", \"{Esc(title)}\", ctx =>");
                code.AppendLine("    {");
                foreach (var p in ps) code.AppendLine("        " + Read(p, unity));
                code.AppendLine("        return false; // TODO: answer the question. Conditions are synchronous and keep no state.");
                code.AppendLine($"    }}{paramList})");
                code.AppendLine($"    {chain});");
                break;
            case "signal":
            {
                string ret = returns ?? "number";
                if (Array.IndexOf(Types, ret) < 0) throw new ToolError($"returns: unknown type '{ret}'.");
                code.AppendLine($"catalog.Add(NodeDescriptor.ForSignal(\"{id}\", \"{Esc(title)}\", ParamType.{Pascal(ret)}, ctx =>");
                code.AppendLine("    {");
                foreach (var p in ps) code.AppendLine("        " + Read(p, unity));
                code.AppendLine($"        return {DefaultValue(ret)}; // TODO: compute the value.");
                code.AppendLine($"    }}{paramList})");
                code.AppendLine($"    {chain});");
                break;
            }
            default:
                code.AppendLine($"catalog.Add(NodeDescriptor.Trigger(\"{id}\", \"{Esc(title)}\"{paramList})");
                code.AppendLine($"    {chain});");
                code.AppendLine();
                code.AppendLine("// Firing it. Trigger params are filters: fire only the Triggers whose filter matches.");
                code.AppendLine(unity
                    ? $"StrandRunner.FireAll(\"{id}\", slot => true /* TODO: check slot.Node.TryGetLiteral(...) */, slot => new RunArgs(null, null /* the run's Target */, null));"
                    : $"foreach (var ev in host.Events) ev.Fire(\"{id}\", new RunArgs(source, target, null), node => true /* TODO: filters */);");
                break;
        }

        var usings = new StringBuilder("using Strand.Catalog;\nusing Strand.Runtime;\nusing Strand.Values;\n");
        if (ps.Any(p => p["type"]!.GetValue<string>() == "any")) usings.Append("using Strand.Json;\n");
        if (unity) usings.Append("using Strand.Unity;\nusing UnityEngine;\n");
        usings.Append("using static Strand.Catalog.ParamDescriptor;\n");

        var page = new JsonObject
        {
            ["summary"] = description ?? title,
            ["use"] = new JsonArray("TODO: when to use it, in one line per situation."),
            ["avoid"] = new JsonArray("TODO: when another node is the better choice, with a [[node.id@1|link]]."),
            ["examples"] = new JsonArray(new JsonObject
            {
                ["title"] = "TODO: an example title",
                ["context"] = "TODO: which object holds the Event",
                ["event"] = Example(id, kind, ps),
            }),
            ["related"] = new JsonArray(),
        };

        var notes = new JsonArray
        {
            "The id is permanent: change behaviour only with a new major (@2) and keep @1 working.",
            "summary is the sentence the Inspector shows; every {param} must be a param name, [ ... ] hides a part while its params are at their defaults.",
        };
        if (unity)
        {
            notes.Add("Put the registration in a class that implements IStrandNodeProvider with a public parameterless constructor; Strand finds it on its own.");
            notes.Add("Unity 6.7: a static field that holds a shared instance needs [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] under #if UNITY_6000_7_OR_NEWER.");
            notes.Add("Add the guide page to the module's strand-guide.json (and strand-guide.es.json), then run Tools > Strand > Help > Check Guide Pages and Demos.");
        }
        else
        {
            notes.Add("Core nodes exist in every engine: add the node to spec/nodes/core-v0.md and conformance cases in conformance/cases, and implement it in core/dotnet and tools/reference-js.");
        }

        return new JsonObject
        {
            ["id"] = id,
            ["engine"] = engine,
            ["usings"] = usings.ToString(),
            ["code"] = code.ToString(),
            ["guide_page"] = new JsonObject { [id] = page },
            ["notes"] = notes,
        };
    }

    /// <summary>A Unity module folder like modules/example-lights/unity: package, module manifest, asmdef, provider and guide.</summary>
    public static JsonObject Module(string moduleId, string name, string packageName, string? summary, string? author, string strandVersion)
    {
        if (!Regex.IsMatch(moduleId, "^[a-z][a-z0-9-]*$")) throw new ToolError("module id: lower case letters, digits and dashes, for example inventory.");
        if (!Regex.IsMatch(packageName, "^[a-z0-9-]+(\\.[a-z0-9-]+){2,}$")) throw new ToolError("package: a reverse-domain UPM name, for example com.mystudio.strand.inventory.");
        string ns = string.Join('.', packageName.Split('.').Skip(1).Select(Pascal));
        string asm = ns;
        string cls = Pascal(moduleId) + "Module";
        author ??= "TODO";
        var files = new JsonObject
        {
            ["package.json"] = Documents.Format(new JsonObject
            {
                ["name"] = packageName, ["version"] = "0.1.0", ["displayName"] = "Strand " + name,
                ["description"] = summary ?? $"Strand nodes for {name}.", ["unity"] = "2022.3", ["license"] = "MIT OR Apache-2.0",
                ["author"] = new JsonObject { ["name"] = author },
                ["dependencies"] = new JsonObject { ["com.helixstudios.strand"] = strandVersion },
            }) + "\n",
            ["strand-module.json"] = Documents.Format(new JsonObject
            {
                ["format"] = "strand.module/0", ["id"] = moduleId, ["name"] = name, ["version"] = "0.1.0",
                ["summary"] = summary ?? $"Strand nodes for {name}.", ["icon"] = "box", ["nodes"] = moduleId + ".*",
                ["license"] = "MIT OR Apache-2.0", ["authors"] = new JsonArray(author), ["docs"] = "README.md",
                ["engines"] = new JsonObject { ["unity"] = new JsonObject { ["assembly"] = asm } },
                ["dependencies"] = new JsonObject(),
            }) + "\n",
            [$"Runtime/{asm}.asmdef"] = Documents.Format(new JsonObject
            {
                ["name"] = asm, ["rootNamespace"] = ns,
                ["references"] = new JsonArray("HelixStudios.Strand.Core", "HelixStudios.Strand.Unity"),
                ["includePlatforms"] = new JsonArray(), ["excludePlatforms"] = new JsonArray(), ["allowUnsafeCode"] = false,
                ["overrideReferences"] = false, ["precompiledReferences"] = new JsonArray(), ["autoReferenced"] = true,
                ["defineConstraints"] = new JsonArray(), ["versionDefines"] = new JsonArray(), ["noEngineReferences"] = false,
            }) + "\n",
            [$"Runtime/{cls}.cs"] =
                "#nullable enable\nusing Strand.Catalog;\nusing Strand.Runtime;\nusing Strand.Unity;\nusing Strand.Values;\nusing UnityEngine;\nusing static Strand.Catalog.ParamDescriptor;\n\n" +
                $"namespace {ns}\n{{\n    /// <summary>The <c>{moduleId}</c> module. Strand finds it because it implements IStrandNodeProvider.</summary>\n" +
                $"    public sealed class {cls} : IStrandNodeProvider\n    {{\n        public void AddNodes(NodeCatalog catalog)\n        {{\n" +
                "            // Add nodes here. node_scaffold writes the code for each one.\n        }\n    }\n}\n",
            ["strand-guide.json"] = Documents.Format(new JsonObject { ["format"] = "strand.guide/0", ["language"] = "en", ["nodes"] = new JsonObject() }) + "\n",
            ["strand-guide.es.json"] = Documents.Format(new JsonObject { ["format"] = "strand.guide/0", ["language"] = "es", ["nodes"] = new JsonObject() }) + "\n",
            ["README.md"] = $"# Strand {name}\n\n{summary ?? $"Strand nodes for {name}."}\n\nInstall it next to `com.helixstudios.strand` (Package Manager > Add package from disk, or copy the folder into `Packages/`). Its nodes appear in the node picker under **{name}**.\n",
        };
        return new JsonObject
        {
            ["module"] = moduleId,
            ["folder"] = packageName,
            ["files"] = files,
            ["notes"] = new JsonArray(
                "Unity generates the .meta files when it imports the folder.",
                "Add every node to strand-guide.json so the Guide window and the MCP can explain it.",
                "Node ids of this module start with " + moduleId + ". (for example " + moduleId + ".items.add@1)."),
        };
    }

    static string Factory(JsonObject p)
    {
        string name = p["name"]!.GetValue<string>();
        string type = p["type"]!.GetValue<string>();
        JsonNode? def = p["default"];
        bool required = p["required"] is JsonValue r && r.TryGetValue<bool>(out var req) && req;
        string call = type switch
        {
            "number" => $"Number(\"{name}\", {(required ? "null" : Num(def, 0))})",
            "integer" => $"Integer(\"{name}\", {(required ? "null" : Num(def, 0))})",
            "string" => $"String(\"{name}\", {(required ? "null" : Str(def?.GetValue<string>() ?? ""))})",
            "bool" => $"Bool(\"{name}\", {(required ? "null" : (def?.GetValue<bool>() ?? false) ? "true" : "false")})",
            "enum" => EnumCall(name, def, p["values"] as JsonArray),
            "vector2" => $"Vector2(\"{name}\"{Vec(def, 2)})",
            "vector3" => $"Vector3(\"{name}\"{Vec(def, 3)})",
            "color" => $"Color(\"{name}\", {Str(def?.GetValue<string>() ?? "#FFFFFF")})",
            "object" => $"Object(\"{name}\")",
            "asset" => $"Asset(\"{name}\")",
            "values" => $"Values(\"{name}\")",
            "instructions" => $"Instructions(\"{name}\")",
            "conditions" => $"Conditions(\"{name}\")",
            _ => $"Any(\"{name}\", {(required ? "null" : $"JsonValue.Parse({Str(def?.ToJsonString() ?? "null")})")})",
        };
        if (p["label"]?.GetValue<string>() is string label) call += $".WithLabel({Str(label)})";
        if (p["description"]?.GetValue<string>() is string d) call += $".WithDescription({Str(d)})";
        return call;
    }

    static string EnumCall(string name, JsonNode? def, JsonArray? values)
    {
        var vs = values!.Select(v => v!.GetValue<string>()).ToList();
        string d = def?.GetValue<string>() ?? vs[0];
        return $"Enum(\"{name}\", {Str(d)}, {string.Join(", ", vs.Select(Str))})";
    }

    static string Read(JsonObject p, bool unity)
    {
        string name = p["name"]!.GetValue<string>();
        string v = Camel(name);
        return p["type"]!.GetValue<string>() switch
        {
            "number" => $"double {v} = ctx.Number(\"{name}\");",
            "integer" => $"long {v} = ctx.Integer(\"{name}\");",
            "string" => $"string {v} = ctx.Text(\"{name}\");",
            "bool" => $"bool {v} = ctx.Bool(\"{name}\");",
            "enum" => $"string {v} = ctx.Enum(\"{name}\");",
            "vector2" or "vector3" => $"var {v} = ctx.Vector(\"{name}\");",
            "color" => $"string {v} = ctx.Color(\"{name}\"); // #RRGGBB or #RRGGBBAA",
            "object" => unity ? $"GameObject {v} = Targets.GameObject(ctx, \"{name}\");" : $"var {v} = ctx.Reference(\"{name}\"); // the engine resolves it",
            "asset" => unity ? $"var {v} = Targets.Asset<UnityEngine.Object>(ctx, \"{name}\"); // use the asset type you need" : $"var {v} = ctx.Reference(\"{name}\");",
            "values" => $"var {v} = ctx.Values(\"{name}\");",
            "conditions" => $"bool {v} = ctx.Check(\"{name}\"); // AND of the Conditions; CheckAny for OR",
            "instructions" => $"// \"{name}\" is a nested list: return Step.Push(\"{name}\") to run it.",
            _ => $"Value {v} = ctx.Any(\"{name}\");",
        };
    }

    static JsonObject Example(string id, string kind, List<JsonObject> ps)
    {
        var values = new JsonObject();
        foreach (var p in ps)
            if (p["default"] is JsonNode d && p["type"]!.GetValue<string>() is not ("instructions" or "conditions")) values[p["name"]!.GetValue<string>()] = d.DeepClone();
        var node = new JsonObject { ["type"] = id };
        if (values.Count > 0) node["params"] = values;
        return kind switch
        {
            "trigger" => new JsonObject { ["name"] = "TODO", ["triggers"] = new JsonArray(node), ["instructions"] = new JsonArray(new JsonObject { ["type"] = "core.debug.log@1", ["params"] = new JsonObject { ["text"] = "It fired" } }) },
            "condition" => new JsonObject { ["name"] = "TODO", ["triggers"] = new JsonArray(new JsonObject { ["type"] = "core.lifecycle.on-start@1" }), ["instructions"] = new JsonArray(new JsonObject { ["type"] = "core.control.if@1", ["params"] = new JsonObject { ["conditions"] = new JsonArray(node), ["then"] = new JsonArray() } }) },
            "signal" => new JsonObject { ["name"] = "TODO", ["triggers"] = new JsonArray(new JsonObject { ["type"] = "core.lifecycle.on-start@1" }), ["instructions"] = new JsonArray(new JsonObject { ["type"] = "core.debug.log@1", ["params"] = new JsonObject { ["text"] = node } }) },
            _ => new JsonObject { ["name"] = "TODO", ["triggers"] = new JsonArray(new JsonObject { ["type"] = "core.lifecycle.on-start@1" }), ["instructions"] = new JsonArray(node) },
        };
    }

    static string Chain(string? description, string? icon, string? summary)
    {
        var parts = new List<string>();
        if (description != null) parts.Add($".WithDescription({Str(description)})");
        parts.Add($".WithIcon({Str(icon ?? "box")})");
        if (summary != null) parts.Add($".WithSummary({Str(summary)})");
        return string.Join("", parts);
    }

    static string DefaultValue(string type) => type switch
    {
        "number" or "integer" => "Value.FromNumber(0)",
        "string" or "color" => "Value.FromText(\"\")",
        "bool" => "Value.False",
        "vector2" => "Value.FromVector(0, 0)",
        "vector3" => "Value.FromVector(0, 0, 0)",
        _ => "Value.Null",
    };

    static string Num(JsonNode? def, double fallback) => (def?.GetValue<double>() ?? fallback).ToString("0.######", CultureInfo.InvariantCulture);

    static string Vec(JsonNode? def, int size) =>
        def is JsonArray a ? ", " + string.Join(", ", a.Take(size).Select(x => x!.GetValue<double>().ToString("0.######", CultureInfo.InvariantCulture))) : "";

    static string Str(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

    static string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");

    static string Pascal(string s) => string.Concat(s.Split('-', '_', ' ').Where(x => x.Length > 0).Select(x => char.ToUpperInvariant(x[0]) + x[1..]));

    static string Camel(string s)
    {
        var p = Pascal(s);
        var c = p.Length == 0 ? "value" : char.ToLowerInvariant(p[0]) + p[1..];
        return c is "object" or "string" or "base" or "params" or "event" or "class" ? "@" + c : c;
    }
}
