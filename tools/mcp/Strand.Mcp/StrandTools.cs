using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Strand.Catalog;
using Strand.Conformance;
using StrandJson = Strand.Json.JsonValue;

namespace Strand.Mcp;

/// <summary>The MCP tools. Every tool returns JSON text (or Markdown for guide pages).</summary>
[McpServerToolType]
public sealed class StrandTools
{
    public const string Instructions = """
        Strand builds game behavior from Events: JSON documents (format strand.event/0) that an engine runs.
        An Event has Triggers (when it runs), Instructions (steps, top to bottom), Conditions (yes/no questions
        that decide which steps run) and Signals (values computed while it runs). Every node has a permanent
        id like core.control.wait-seconds@1 and typed params.

        How to build an Event:
        1. catalog_overview, then catalog_search to find nodes; catalog_describe for params, when to use each
           node and worked examples. guide_read explains concepts (topic:events, topic:conditions…).
        2. Write the Event JSON: {"format":"strand.event/0","id":"…","name":"…","triggers":[…],"instructions":[…]}.
           A node is {"type": "<id>", "params": {…}}; add "negate": true on a Condition to invert it. A Signal used
           as a param value is {"signal": "<id>", "params": {…}}. Objects: omit for Self, {"object": "target"} for
           the run's Target, or {"object": "Name"} for a scene object by name. Use only ids from the catalog and
           leave a param out to use its default.
        3. event_validate and fix every problem. Read the preview: it is what the Inspector will show.
        4. event_simulate to check the behavior: press keys, send commands, set variables, wait.
        5. event_write saves it to a .json file; in Unity, open the Strand Event's "Document (JSON)" section and
           use Paste JSON, or keep the file for the person to review.
        6. When something does not work in the game, trace_read shows what really ran in the last Play session:
           which steps finished, which Conditions were false, logs and errors with where they happened.
        The default engine is unity; engine "godot" is the Godot addon (godot.* nodes instead of unity.*; core, tween,
        audio, input and save nodes are the same), engine "stage" is Strand Stage, which plays scene files
        (strand.scene/0, read spec_read scene) in MonoGame, LÖVE and the web editor (stage.* nodes, pixels with y down),
        engine "unreal" is the Unreal Engine plugin (unreal.* nodes, centimeters with Z up; a preview), and
        engine "core" means nodes every engine has. event_port moves a Unity Event to Godot or Stage. In Godot an Event
        is a Strand Event node whose Document property holds the JSON; in a scene file it is an entry of an object's
        events list. scene_validate checks a whole scene file.
        """;

    // One validation catalog per loaded engine catalog; a reloaded project catalog gets a new one.
    static readonly ConditionalWeakTable<EngineCatalog, NodeCatalog> ValidationCatalogs = new();
    readonly Knowledge k;

    public StrandTools(Knowledge knowledge) { k = knowledge; }

    // ------------------------------------------------------------------ catalog

    [McpServerTool(Name = "catalog_overview", ReadOnly = true, Idempotent = true)]
    [Description("Lists the engines and, for one engine, its modules and categories with node counts. Start here.")]
    public CallToolResult CatalogOverview([Description("Engine: unity (default), godot, stage, unreal or core.")] string engine = "unity") => Run(() =>
    {
        var e = k.Engine(engine);
        var modules = new JsonObject();
        foreach (var group in e.Nodes.OfType<JsonObject>().GroupBy(n => Id(n).Split('.')[0]))
        {
            var cats = new JsonObject();
            foreach (var c in group.GroupBy(n => Id(n).Split('.')[1]))
                cats[c.Key] = new JsonObject
                {
                    ["count"] = c.Count(),
                    ["kinds"] = string.Join(", ", c.GroupBy(n => n["kind"]!.GetValue<string>()).Select(x => $"{x.Count()} {x.Key}")),
                };
            modules[group.Key] = cats;
        }
        var warnings = k.Warnings;
        return new JsonObject
        {
            ["engines"] = new JsonArray(k.Engines.Select(x => (JsonNode)new JsonObject { ["engine"] = x.Engine, ["nodes"] = x.Nodes.Count, ["source"] = x.Source }).ToArray()),
            ["engine"] = e.Engine,
            ["modules"] = modules,
            ["warnings"] = warnings.Count > 0 ? new JsonArray(warnings.Select(w => (JsonNode)w!).ToArray()) : null,
        };
    });

    [McpServerTool(Name = "catalog_search", ReadOnly = true, Idempotent = true)]
    [Description("Finds nodes by words in their id, title, description and guide page (\"wait\", \"play sound\", \"key pressed\", \"rotate lid\"). Common endings and a few synonyms are understood; nodes that match more words come first. Returns ids, kinds and sentences.")]
    public CallToolResult CatalogSearch(
        [Description("Words to look for. Empty lists every node (filtered by kind and module).")] string query = "",
        [Description("Only this kind: trigger, instruction, condition or signal.")] string kind = "",
        [Description("Only this module, the first part of the id: core, unity, tween, audio, input, save…")] string module = "",
        [Description("Engine: unity (default), godot, stage, unreal or core.")] string engine = "unity",
        [Description("Include deprecated nodes.")] bool include_deprecated = false,
        [Description("Maximum results.")] int limit = 25) => Run(() =>
    {
        var e = k.Engine(engine);
        var guide = k.Guide("en");
        var terms = NodeSearch.Terms(query);
        // A node must match at least half of the words; nodes matching more words come first.
        int needed = (terms.Count + 1) / 2;
        var results = new List<(int Matched, int Score, JsonObject Node)>();
        foreach (var n in e.Nodes.OfType<JsonObject>())
        {
            string id = Id(n);
            if (kind.Length > 0 && n["kind"]?.GetValue<string>() != kind.ToLowerInvariant()) continue;
            if (module.Length > 0 && id.Split('.')[0] != module.ToLowerInvariant()) continue;
            if (!include_deprecated && n["deprecated"] != null) continue;
            if (terms.Count == 0) { results.Add((0, 0, n)); continue; }
            var text = new NodeSearch.Text(id, n["title"]?.GetValue<string>() ?? "", n["description"]?.GetValue<string>() ?? "",
                guide.Nodes.TryGetValue(id, out var p) ? p.ToJsonString() : "");
            var (matched, score) = text.Match(terms);
            if (matched > 0 && matched >= needed) results.Add((matched, score, n));
        }
        var list = new JsonArray();
        foreach (var (_, _, n) in results.OrderByDescending(r => r.Matched).ThenByDescending(r => r.Score).ThenBy(r => Id(r.Node), StringComparer.Ordinal).Take(Math.Clamp(limit, 1, 200)))
            list.Add(new JsonObject
            {
                ["id"] = Id(n), ["kind"] = n["kind"]?.GetValue<string>(), ["title"] = n["title"]?.GetValue<string>(),
                ["summary"] = n["summary"]?.GetValue<string>(), ["description"] = n["description"]?.GetValue<string>(),
                ["deprecated"] = n["deprecated"]?.GetValue<string>(),
            });
        return new JsonObject { ["engine"] = e.Engine, ["count"] = results.Count, ["nodes"] = list };
    });

    [McpServerTool(Name = "catalog_describe", ReadOnly = true, Idempotent = true)]
    [Description("Everything about one node: params with types and defaults, the sentence the Inspector shows, which engines have it, when to use it, when not to, and complete example Events.")]
    public CallToolResult CatalogDescribe(
        [Description("Node id, for example audio.sound.play@1.")] string id,
        [Description("Engine: unity (default), godot, stage, unreal or core.")] string engine = "unity",
        [Description("Guide language: en (default) or es.")] string language = "en") => Run(() =>
    {
        var e = k.Engine(engine);
        if (!e.ById.TryGetValue(id, out var n))
        {
            var close = e.ById.Keys.OrderBy(x => Distance(x, id)).Take(5);
            throw new ToolError($"{id} is not in the {e.Engine} catalog." + (close.Any() ? " Similar: " + string.Join(", ", close) : " Use catalog_search."));
        }
        var result = (JsonObject)n.DeepClone();
        result["engines"] = new JsonArray(k.EnginesOf(id).Select(x => (JsonNode)x!).ToArray());
        if (k.Guide(language).Nodes.TryGetValue(id, out var page)) result["guide"] = page.DeepClone();
        return result;
    });

    // ------------------------------------------------------------------ guide and spec

    [McpServerTool(Name = "guide_read", ReadOnly = true, Idempotent = true)]
    [Description("Reads a guide page as Markdown: \"index\" (all pages), \"topic:<id>\", \"term:<id>\" (glossary), \"lesson:<id>\" or \"node:<id>\". Links look like [[topic:events|Events]].")]
    public CallToolResult GuideRead(
        [Description("Page: index, topic:events, term:target, lesson:first-event, node:core.control.if@1…")] string page = "index",
        [Description("Language: en (default) or es.")] string language = "en") => RunText(() =>
    {
        var g = k.Guide(language);
        var sb = new StringBuilder();
        if (page is "" or "index")
        {
            sb.AppendLine("# Strand guide\n\n## Topics");
            foreach (var t in g.Topics.Values.OrderBy(t => t["group"]?.GetValue<string>()).ThenBy(t => t["order"]?.GetValue<double>() ?? 0))
                sb.AppendLine($"- topic:{t["id"]} ({t["group"]}): {t["title"]}. {t["summary"]}");
            sb.AppendLine("\n## Lessons");
            foreach (var l in g.Lessons.Values.OrderBy(l => l["order"]?.GetValue<double>() ?? 0)) sb.AppendLine($"- lesson:{l["id"]}: {l["title"]}. {l["summary"]}");
            sb.AppendLine("\n## Glossary");
            foreach (var t in g.Terms.Values.OrderBy(t => t["term"]?.GetValue<string>(), StringComparer.OrdinalIgnoreCase)) sb.AppendLine($"- term:{t["id"]}: {t["term"]}");
            sb.AppendLine($"\nNode pages: node:<id> for {g.Nodes.Count} nodes (catalog_describe gives the same with params).");
            return sb.ToString();
        }
        string kind = page.Contains(':') ? page[..page.IndexOf(':')] : page.Contains('@') ? "node" : "topic";
        string id = page.Contains(':') ? page[(page.IndexOf(':') + 1)..] : page;
        switch (kind)
        {
            case "topic":
            {
                var t = g.Topics.GetValueOrDefault(id) ?? throw new ToolError($"No topic '{id}'. Read the index.");
                sb.AppendLine($"# {t["title"]}\n\n{t["summary"]}\n");
                foreach (var block in t["body"] as JsonArray ?? new JsonArray()) AppendBlock(sb, block);
                return sb.ToString();
            }
            case "term":
            {
                var t = g.Terms.GetValueOrDefault(id) ?? throw new ToolError($"No glossary term '{id}'. Read the index.");
                sb.AppendLine($"# {t["term"]}\n\n{t["definition"]}");
                if (t["more"] != null) sb.AppendLine($"\nMore: {t["more"]}");
                return sb.ToString();
            }
            case "lesson":
            {
                var l = g.Lessons.GetValueOrDefault(id) ?? throw new ToolError($"No lesson '{id}'. Read the index.");
                sb.AppendLine($"# {l["title"]}\n\n{l["summary"]}\n");
                int i = 1;
                foreach (var s in l["steps"] as JsonArray ?? new JsonArray()) sb.AppendLine($"{i++}. {s?["text"]}");
                return sb.ToString();
            }
            case "node":
            {
                var p = g.Nodes.GetValueOrDefault(id) ?? throw new ToolError($"No guide page for node '{id}'.");
                sb.AppendLine($"# {id}\n\n{p["summary"]}");
                Section(sb, "Use it for", p["use"]);
                Section(sb, "Avoid it for", p["avoid"]);
                Section(sb, "Tips", p["tips"]);
                foreach (var ex in p["examples"] as JsonArray ?? new JsonArray())
                    sb.AppendLine($"\n## Example: {ex?["title"]}\n{ex?["context"]}\n```json\n{Documents.Format(ex?["event"] ?? new JsonObject())}\n```");
                Section(sb, "Related", p["related"]);
                return sb.ToString();
            }
            default: throw new ToolError("Pages are index, topic:<id>, term:<id>, lesson:<id> or node:<id>.");
        }
    });

    [McpServerTool(Name = "guide_search", ReadOnly = true, Idempotent = true)]
    [Description("Searches the guide (topics, glossary, lessons, node pages) and returns the pages that mention every word.")]
    public CallToolResult GuideSearch(
        [Description("Words to look for, for example \"save load\" or \"reentry\".")] string query,
        [Description("Language: en (default) or es.")] string language = "en") => Run(() =>
    {
        var g = k.Guide(language);
        var terms = query.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var hits = new JsonArray();
        void Try(string page, string title, JsonNode body)
        {
            string text = body.ToJsonString().ToLowerInvariant();
            if (terms.Length == 0 || terms.All(text.Contains)) hits.Add(new JsonObject { ["page"] = page, ["title"] = title });
        }
        foreach (var t in g.Topics.Values) Try("topic:" + t["id"], t["title"]?.GetValue<string>() ?? "", t);
        foreach (var t in g.Terms.Values) Try("term:" + t["id"], t["term"]?.GetValue<string>() ?? "", t);
        foreach (var l in g.Lessons.Values) Try("lesson:" + l["id"], l["title"]?.GetValue<string>() ?? "", l);
        foreach (var (id, p) in g.Nodes) Try("node:" + id, p["summary"]?.GetValue<string>() ?? "", p);
        return new JsonObject { ["count"] = hits.Count, ["pages"] = hits.Count > 40 ? new JsonArray(hits.Take(40).Select(h => h!.DeepClone()).ToArray()) : hits };
    });

    [McpServerTool(Name = "spec_read", ReadOnly = true, Idempotent = true)]
    [Description("Reads the Strand specification: format (the Event JSON), execution (how runs, waits and reentry work), catalog, core-nodes, event-schema (JSON Schema), trace-file (what trace_read reads), scene (scene files of Strand Stage) or scene-schema.")]
    public CallToolResult SpecRead([Description("format, execution, catalog, core-nodes, event-schema, trace-file, scene or scene-schema.")] string name = "format") => RunText(() =>
    {
        string resource = name switch
        {
            "format" => "spec/format-v0.md",
            "execution" => "spec/execution-v0.md",
            "catalog" => "spec/catalog-v0.md",
            "core-nodes" => "spec/nodes/core-v0.md",
            "event-schema" => "spec/schema/event-v0.schema.json",
            "trace-file" => "spec/trace-file-v0.md",
            "scene" => "spec/scene-v0.md",
            "scene-schema" => "spec/schema/scene-v0.schema.json",
            "readme" => "spec/README.md",
            _ => throw new ToolError("Specs: format, execution, catalog, core-nodes, event-schema, trace-file, scene, scene-schema."),
        };
        return Knowledge.Resource(resource) ?? throw new ToolError(resource + " is missing from this build.");
    });

    // ------------------------------------------------------------------ events

    [McpServerTool(Name = "event_validate", ReadOnly = true, Idempotent = true)]
    [Description("Checks an Event document against the engine's catalog (unknown nodes, missing or wrong params, bad references) and shows it as the Inspector would.")]
    public CallToolResult EventValidate(
        [Description("The Event: a JSON object, or a string holding one.")] JsonElement document,
        [Description("Engine: unity (default), godot, stage, unreal or core.")] string engine = "unity") => Run(() =>
    {
        var e = k.Engine(engine);
        var doc = Documents.Object(document);
        var problems = Documents.Validate(doc, ValidationCatalog(e));
        return new JsonObject
        {
            ["valid"] = problems.Count == 0,
            ["problems"] = problems,
            ["advice"] = Documents.Advice(doc, e),
            ["preview"] = Preview.Render(doc, e),
        };
    });

    [McpServerTool(Name = "event_port", ReadOnly = true, Idempotent = true)]
    [Description("Moves an Event document to another engine (unity to godot or stage): renames engine nodes and their renamed params, then validates the result against that engine's catalog. Core and module nodes keep their ids. Read checks: values that may need a human edit (scene names become paths, tags become groups).")]
    public CallToolResult EventPort(
        [Description("The Event: a JSON object, or a string holding one.")] JsonElement document,
        [Description("Engine the document comes from.")] string from = "unity",
        [Description("Engine to move it to.")] string to = "godot") => Run(() =>
    {
        var doc = Documents.Object(document);
        var ported = Porting.Port(doc, from, to);
        var e = k.Engine(to);
        var problems = Documents.Validate(ported.Document, ValidationCatalog(e));
        return new JsonObject
        {
            ["document"] = ported.Document,
            ["renamed"] = new JsonArray(ported.Renamed.Select(r => (JsonNode)r!).ToArray()),
            ["checks"] = new JsonArray(ported.Checks.Select(c => (JsonNode)c!).ToArray()),
            ["valid"] = problems.Count == 0,
            ["problems"] = problems,
            ["preview"] = Preview.Render(ported.Document, e),
        };
    });

    [McpServerTool(Name = "event_simulate", ReadOnly = true, Idempotent = true)]
    [Description("""
        Runs Events without an engine and reports logs, engine calls, variables and runs. Core nodes run for real;
        engine nodes are recorded as calls (tweens wait for their duration). Steps, in order:
        {"wait": 2} seconds · {"ticks": 3} · {"press": "<Keyboard>/space"} (fires On press and holds) · {"release": "<Keyboard>/space"} ·
        {"hold": "<Keyboard>/w"} · {"command": "open", "object": "Door", "params": {…}} · {"fire": "unity.physics.on-trigger-enter@1",
        "object": "Door", "with": {"tag": "Player"}, "target": "Player"} · {"set": "coins", "value": 3, "scope": "global"} ·
        {"enable": "Door"} · {"disable": "Door"} · {"choose": "Bye"} (the next dialogue menu picks that option; otherwise the first) ·
        {"place": "Player", "at": [0, 0, 8]} (moves an object; a character is teleported) · {"block": ["Guard", "Player"]} / {"unblock": [...]} (a wall between them) ·
        {"look": [30, -5]} (one tick of look input, degrees right and up, for third-person, first-person and anchor camera shots;
        a third number zooms in by that many scroll notches).
        On start Triggers fire when the Events load. Module nodes (inventory, quest, dialogue, behavior, character, traversal, stats, shooter, melee, camera, freeflow, mounts) run for real: the result's
        "modules" shows bags, quests, the conversation, each Behavior agent's state and position with the list of state changes, and
        each character's position, ground and speed. Unknown items and quests are created on the fly; give their real definitions in
        setup when tasks, stack sizes or starting items matter. Behavior objects are points on flat ground: place them, give routes
        their stops and agents their senses in setup.world. Characters (setup.characters) stand on a floor at height 0 among solid
        boxes (setup.boxes) and move with the held keys: hold <Keyboard>/w (W is +Z, D is +X), <Keyboard>/space jumps,
        <Keyboard>/leftShift runs, <Keyboard>/c crouches. Ladders, ledges and zip lines go in setup.traversables. Objects with health and stats go in setup.stats (each max-X stat also gives an attribute X, full); damage, effects and regeneration run for
        real and the result lists every object's attributes under modules.stats. Guns go in setup.guns and what bullets can hit
        (spheres) in setup.targets; setup.boxes also stop bullets. Holding <Mouse>/leftButton fires player guns, <Keyboard>/r
        reloads; modules.guns shows ammo and shots. Melee fighters go in setup.fighters (their attacks can hit other fighters and
        setup.targets); <Mouse>/leftButton attacks and <Mouse>/rightButton blocks for player fighters; modules.fighters shows phases.
        Camera shots go in setup.shots (kind third-person, first-person, follow, fixed, lock-on, track, group, anchor or animation;
        "main": true marks the shot shown first; follow and look_at name characters, agents or other shots; setup.camera sets the
        main camera object (brain), default_blend and seed); modules.camera shows the shot shown, the history Revert goes back
        through, the camera's position, forward and field of view, and modules.camera_changes lists every change of shot.
        Freeflow fights go in setup.freeflow (each names its fighter, one of setup.characters, and its enemies with positions);
        freeflow.fighter.press@1 presses their buttons; modules.freeflow shows each fight's phase, the fighter's phase and combo and
        each enemy's phase, and modules.freeflow_blows lists every blow that landed.
        Mounts go in setup.mounts (position, heading in degrees, optional walk/trot/canter/gallop speeds, breath, reach, callable);
        any character can ride them: hold E to get on or off and U to whistle, and the held keys drive the mount (Left Shift gallops,
        Space jumps, C keeps it calm). modules.mounts shows each mount's position, gait, speed, breath, rider and ride phase.
        """)]
    public CallToolResult EventSimulate(
        [Description("One Event document (used when events is empty). Runs on an object named Self.")] JsonElement? document = null,
        [Description("Several Events: [{\"object\": \"Door\", \"document\": {…}, \"locals\": {\"hp\": 3}, \"tag\": \"Player\", \"parent\": \"Room\", \"references\": [\"Lamp\"]}]. Events on the same object share local variables; {\"object\": \"#0\"} is references[0]; parent places the object in the hierarchy for commands sent to children. The events list of a strand.demo/0 file works as is.")] JsonElement? events = null,
        [Description("The steps to run, in order (see the tool description).")] JsonElement? steps = null,
        [Description("Starting global variables, for example {\"hasKey\": false}.")] JsonElement? globals = null,
        [Description("Values for engine Conditions and Signals by node id, for example {\"unity.random.chance@1\": true}.")] JsonElement? stubs = null,
        [Description("Engine: unity (default), godot, stage, unreal or core.")] string engine = "unity",
        [Description("Seconds per tick.")] double dt = 1.0 / 60,
        [Description("Random seed for unity.random, godot.random and stage.random nodes and Behavior wandering.")] int seed = 1,
        [Description("Include the full execution trace (up to 500 entries).")] bool trace = false,
        [Description("Module data: {\"items\": [{\"id\": \"potion\", \"name\": \"Potion\", \"maxStack\": 10, \"consumeOnUse\": true, \"properties\": {\"heal\": 25}}], \"bags\": {\"Chest\": {\"slots\": 8, \"items\": {\"potion\": 2}}}, \"quests\": [{\"id\": \"lost-ring\", \"title\": \"The lost ring\", \"order\": \"in-order\", \"automatic\": true, \"tasks\": [{\"id\": \"find\", \"title\": \"Find the ring\", \"required\": 1}]}], \"world\": {\"Guard\": {\"position\": [0, 0, 0], \"forward\": [0, 0, 1], \"state\": \"patrol\", \"sight\": {\"range\": 12, \"angle\": 120}, \"hearing\": 1}, \"Player\": {\"position\": [0, 0, 20], \"tag\": \"Player\"}, \"Route\": {\"stops\": [[0, 0, 0], [6, 0, 0]]}}, \"walls\": [[\"Guard\", \"Player\"]], \"characters\": {\"Hero\": {\"position\": [0, 0, 0], \"player\": true, \"walk\": 4.5, \"jump_height\": 1.5, \"air_jumps\": 1, \"interactor\": true, \"parkour\": true, \"ragdoll\": {\"full\": 260, \"partial\": 40, \"landing\": 12, \"autoGetUp\": true, \"faceUp\": true}, \"locomotion\": {\"gait\": \"run\", \"rotation\": \"view\", \"overlays\": [\"Rifle\"], \"overlay\": \"Rifle\", \"view\": [0, 0, 1]}}}, \"interactives\": {\"Lever\": {\"kind\": \"switch\", \"position\": [0, 1, 2], \"facing\": [0, 0, 1], \"verb\": \"Pull\"}, \"Key\": {\"kind\": \"pick\", \"position\": [1, 0, 2]}}, \"boxes\": [[-2, 0, 4, 2, 1, 6]], \"floor\": 0, \"traversables\": {\"Ladder\": {\"kind\": \"climb\", \"from\": [0, 0, 6], \"to\": [0, 4, 6], \"out\": [0, 0, -1]}, \"Line\": {\"kind\": \"zipline\", \"from\": [0, 8, 0], \"to\": [20, 3, 0], \"speed\": 10}}, \"stats\": {\"Orc\": {\"max-health\": 50, \"defense\": 10, \"attack\": 8}, \"Hero\": {\"max-health\": 100, \"max-stamina\": 50, \"attributes\": {\"stamina\": {\"max\": \"max-stamina\", \"regen\": 10, \"delay\": 1}}}}, \"guns\": {\"Turret Gun\": {\"position\": [0, 1, 0], \"direction\": [0, 0, 1], \"damage\": 8, \"fire_rate\": 4, \"magazine\": 6, \"reserve\": 30}}, \"targets\": {\"Orc\": {\"position\": [0, 1, 10], \"radius\": 0.5}}, \"fighters\": {\"Knight\": {\"position\": [0, 1, 0], \"forward\": [0, 0, 1], \"player\": true, \"attacks\": [{\"name\": \"Slash\", \"damage\": 10, \"windup\": 0.15, \"reach\": 1.8}], \"parry_window\": 0.2, \"weapons\": [{\"name\": \"Sword\"}, {\"name\": \"Axe\", \"attacks\": [{\"name\": \"Chop\", \"damage\": 25, \"unblockable\": true}]}], \"start_drawn\": false, \"counter_window\": 1.1, \"slow_scale\": 0.15}}, \"freeflow\": {\"Fight\": {\"fighter\": \"Hero\", \"start_radius\": 0, \"first_delay\": 1.2, \"enemies\": {\"Thug\": {\"position\": [0, 0, 3], \"health\": 100, \"damage\": 10}}}}, \"mounts\": {\"Horse\": {\"position\": [2, 0, 0], \"heading\": 90, \"gallop\": 10, \"breath\": 100}}, \"shots\": {\"Player Shot\": {\"kind\": \"third-person\", \"follow\": \"Hero\", \"main\": true, \"distance\": 5, \"side\": 0.6}, \"Gate Shot\": {\"kind\": \"fixed\", \"position\": [0, 4, -6], \"look_at\": \"Gate\", \"blend_in\": {\"curve\": \"ease-in-out\", \"duration\": 1}}}, \"camera\": {\"brain\": \"Camera\", \"default_blend\": {\"curve\": \"linear\", \"duration\": 0.5}}}.")] JsonElement? setup = null) => Run(() =>
    {
        var e = k.Engine(engine);
        JsonArray list;
        if (events is JsonElement ev && ev.ValueKind != JsonValueKind.Null && ev.ValueKind != JsonValueKind.Undefined)
            list = JsonNode.Parse(Documents.Text(ev)) as JsonArray ?? throw new ToolError("events must be an array.");
        else if (document is JsonElement d && d.ValueKind != JsonValueKind.Null && d.ValueKind != JsonValueKind.Undefined)
            list = new JsonArray(new JsonObject { ["object"] = "Self", ["document"] = Documents.Object(d) });
        else throw new ToolError("Give a document or events.");
        var stepList = Parse<JsonArray>(steps, "steps must be an array.");
        var globalVars = Parse<JsonObject>(globals, "globals must be an object.");
        var stubValues = Parse<JsonObject>(stubs, "stubs must be an object.");
        var setupData = Parse<JsonObject>(setup, "setup must be an object.");
        return new Simulator(e, stubValues, seed, trace).Run(list, globalVars, stepList, dt, setupData);
    });

    [McpServerTool(Name = "event_read", ReadOnly = true, Idempotent = true)]
    [Description("Reads a JSON file under the server's root folder. For an Event, also validates it and shows the preview.")]
    public CallToolResult EventRead(
        [Description("Path relative to the root folder, for example events/door.strand.json.")] string path,
        [Description("Engine for validation: unity (default) or core.")] string engine = "unity") => Run(() =>
    {
        var full = SafePath(path);
        if (!File.Exists(full)) throw new ToolError($"{path} does not exist under {k.Options.Root}.");
        string text = File.ReadAllText(full);
        var result = new JsonObject { ["path"] = path, ["text"] = text };
        if (JsonNode.Parse(text) is JsonObject doc && doc["format"]?.GetValue<string>() == "strand.event/0")
        {
            var e = k.Engine(engine);
            var problems = Documents.Validate(doc, ValidationCatalog(e));
            result["valid"] = problems.Count == 0;
            result["problems"] = problems;
            result["preview"] = Preview.Render(doc, e);
        }
        return result;
    });

    [McpServerTool(Name = "trace_read", ReadOnly = true, Idempotent = true)]
    [Description("""
        Reads a Strand trace (strand.trace/0) recorded by the Unity Debugger: every run, the result of each step and
        Condition, logs and errors (with where they happened) of a Play session, each step written as the Inspector
        shows it. Use it to find out why an Event did not do what was expected. Without a path it reads the Unity
        project's last Play session (Library/Strand/trace.json; needs --unity-project).
        """)]
    public CallToolResult TraceRead(
        [Description("A trace file under the root folder. Empty: the Unity project's last Play session.")] string path = "",
        [Description("Only Events on objects whose name contains this.")] string object_name = "",
        [Description("Only Events whose name or id contains this.")] string event_name = "",
        [Description("Only this run number (runs are numbered per Event).")] int run = 0,
        [Description("Only failed runs, warnings, errors and ignored Triggers.")] bool errors_only = false,
        [Description("Also list each step as it starts, not only its result.")] bool every_step = false,
        [Description("The most entries returned (the last ones).")] int limit = 200) => Run(() =>
    {
        string file;
        if (path.Length > 0) file = SafePath(path);
        else if (k.Options.UnityProject != null) file = Path.Combine(k.Options.UnityProject, "Library", "Strand", "trace.json");
        else throw new ToolError("Give the path of a trace file, or start the server with --unity-project to read the last Play session.");
        if (!File.Exists(file))
            throw new ToolError(path.Length > 0 ? $"{path} does not exist." : "No trace yet: play the scene in Unity (Strand 0.4 or later) and stop; the trace is saved when Play mode ends.");
        var trace = JsonNode.Parse(File.ReadAllText(file)) as JsonObject ?? throw new ToolError("The trace file is not a JSON object.");
        var result = Traces.Read(trace, k.Engine(trace["engine"]?.GetValue<string>() is "core" ? "core" : "unity"),
            new Traces.Filter(object_name, event_name, run, errors_only, every_step, limit));
        result["file"] = file;
        return result;
    });

    [McpServerTool(Name = "event_write", Destructive = true)]
    [Description("Validates an Event and writes it, formatted, to a .json file under the server's root folder. Refuses invalid Events unless allow_invalid is true.")]
    public CallToolResult EventWrite(
        [Description("Path relative to the root folder, ending in .json (for example events/door.strand.json).")] string path,
        [Description("The Event: a JSON object, or a string holding one.")] JsonElement document,
        [Description("Engine for validation: unity (default) or core.")] string engine = "unity",
        [Description("Replace the file if it exists.")] bool overwrite = false,
        [Description("Write even if validation finds problems.")] bool allow_invalid = false) => Run(() =>
    {
        if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) throw new ToolError("The path must end in .json.");
        var full = SafePath(path);
        if (File.Exists(full) && !overwrite) throw new ToolError($"{path} exists. Pass overwrite: true to replace it.");
        var e = k.Engine(engine);
        var doc = Documents.Object(document);
        var problems = Documents.Validate(doc, ValidationCatalog(e));
        if (problems.Count > 0 && !allow_invalid) return new JsonObject { ["written"] = false, ["problems"] = problems };
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, Documents.Format(doc) + "\n");
        return new JsonObject { ["written"] = true, ["path"] = path, ["valid"] = problems.Count == 0, ["problems"] = problems };
    });

    [McpServerTool(Name = "scene_validate", ReadOnly = true, Idempotent = true)]
    [Description("Checks a scene file (strand.scene/0, read spec_read scene): its objects and fields, then every Event document of every object against the stage catalog. Give the scene as JSON or a path under the root folder (then Events in files are checked too).")]
    public CallToolResult SceneValidate(
        [Description("The scene: a JSON object, or a string holding one.")] JsonElement? scene = null,
        [Description("Or a scene file under the root folder, such as levels/level-1.scene.json.")] string path = "") => Run(() =>
    {
        string text;
        string? folder = null;
        if (path.Length > 0)
        {
            var full = SafePath(path);
            if (!File.Exists(full)) throw new ToolError($"There is no file at {path}.");
            text = File.ReadAllText(full);
            folder = Path.GetDirectoryName(full);
        }
        else if (scene is JsonElement s && s.ValueKind != JsonValueKind.Null && s.ValueKind != JsonValueKind.Undefined) text = Documents.Text(s);
        else throw new ToolError("Give a scene or a path.");
        var problems = new JsonArray();
        var tree = new JsonArray();
        int objects = 0, events = 0;
        try { Strand.Stage.SceneDocument.Parse(text); }
        catch (FormatException e) { problems.Add(new JsonObject { ["path"] = "", ["message"] = e.Message }); }
        var root = JsonNode.Parse(text) as JsonObject ?? throw new ToolError("A scene must be a JSON object.");
        var catalog = ValidationCatalog(k.Engine("stage"));

        void Walk(JsonArray? list, string at, int depth)
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] is not JsonObject o) continue;
                objects++;
                string where = $"{at}/{i}";
                var evs = o["events"] as JsonArray;
                tree.Add($"{new string(' ', depth * 2)}{o["name"]}" + (evs is { Count: > 0 } ? $" ({evs.Count} Event{(evs.Count == 1 ? "" : "s")})" : ""));
                for (int j = 0; evs != null && j < evs.Count; j++)
                {
                    events++;
                    string evAt = $"{where}/events/{j}";
                    JsonObject? doc = evs[j]?["document"] as JsonObject;
                    if (doc == null && evs[j]?["file"]?.GetValue<string>() is string file && folder != null)
                    {
                        string full = Path.GetFullPath(Path.Combine(folder, file));
                        if (!File.Exists(full)) { problems.Add(new JsonObject { ["path"] = evAt + "/file", ["message"] = $"there is no file at {file}" }); continue; }
                        doc = JsonNode.Parse(File.ReadAllText(full)) as JsonObject;
                    }
                    if (doc == null) continue;
                    foreach (var problem in Documents.Validate(doc, catalog))
                    {
                        var copy = problem!.DeepClone().AsObject();
                        copy["path"] = evAt + "/document" + (copy["path"]?.GetValue<string>() is string p && p.Length > 0 ? (p.StartsWith('/') ? p : "/" + p) : "");
                        problems.Add(copy);
                    }
                }
                Walk(o["children"] as JsonArray, where + "/children", depth + 1);
            }
        }

        Walk(root["objects"] as JsonArray, "/objects", 0);
        return new JsonObject { ["valid"] = problems.Count == 0, ["problems"] = problems, ["objects"] = objects, ["events"] = events, ["tree"] = tree };
    });

    // ------------------------------------------------------------------ conformance and scaffolding

    [McpServerTool(Name = "conformance_run", ReadOnly = true, Idempotent = true)]
    [Description("Runs the Strand conformance suite on the C# core: every case of the spec, with the failures of the ones that fail.")]
    public CallToolResult ConformanceRun([Description("Only cases whose path contains this text, for example reentry or control/if.")] string filter = "") => Run(() =>
    {
        int passed = 0;
        var failed = new JsonArray();
        foreach (var name in Knowledge.ResourceNames("conformance/"))
        {
            string path = name["conformance/".Length..].Replace('\\', '/');
            if (filter.Length > 0 && !path.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
            var result = ConformanceRunner.Run(StrandJson.Parse(Knowledge.Resource(name)!));
            if (result.Passed) { passed++; continue; }
            failed.Add(new JsonObject { ["case"] = result.Id, ["file"] = path, ["failures"] = new JsonArray(result.Failures.Take(5).Select(f => (JsonNode)f!).ToArray()) });
        }
        return new JsonObject { ["passed"] = passed, ["failed"] = failed.Count, ["failures"] = failed };
    });

    [McpServerTool(Name = "node_scaffold", ReadOnly = true, Idempotent = true)]
    [Description("Writes the starting code of a new node: its catalog registration, its class, a guide page with an example, and notes. Nothing is saved; put the code in your module.")]
    public CallToolResult NodeScaffold(
        [Description("New node id: <module>.<category>.<name>@1, for example inventory.items.add@1.")] string id,
        [Description("instruction, condition, signal or trigger.")] string kind,
        [Description("Short title for pickers, for example \"Add item\".")] string title,
        [Description("Params: [{\"name\": \"amount\", \"type\": \"number\", \"default\": 1}, {\"name\": \"mode\", \"type\": \"enum\", \"values\": [\"wait\", \"continue\"], \"default\": \"wait\"}]. Types: any, number, integer, string, bool, enum, values, instructions, conditions, vector2, vector3, color, object, asset. Set required: true for a param without default.")] JsonElement? @params = null,
        [Description("One or two sentences on what it does.")] string? description = null,
        [Description("The Inspector sentence, for example \"Add {amount} {item}\". {param} shows a value, [ ... ] hides while at defaults.")] string? summary = null,
        [Description("Lucide icon name, for example package-plus.")] string? icon = null,
        [Description("For signals: the type of the value.")] string? returns = null,
        [Description("unity (default) or core.")] string engine = "unity") => Run(() =>
    {
        var ps = Parse<JsonArray>(@params, "params must be an array.");
        var result = Scaffold.Node(id, kind, title, ps, description, summary, icon, returns, engine);
        if (k.EnginesOf(id) is { Count: > 0 } engines) result["warning"] = $"{id} already exists in: {string.Join(", ", engines)}.";
        return result;
    });

    [McpServerTool(Name = "module_scaffold", ReadOnly = true, Idempotent = true)]
    [Description("Writes the files of a new Unity module (package.json, strand-module.json, asmdef, node provider class, guide files, README) like modules/example-lights. Nothing is saved.")]
    public CallToolResult ModuleScaffold(
        [Description("Module id, the first part of its node ids, for example inventory.")] string module_id,
        [Description("Display name, for example Inventory.")] string name,
        [Description("UPM package name, for example com.mystudio.strand.inventory.")] string package,
        [Description("One sentence on what the module does.")] string? summary = null,
        [Description("Author name.")] string? author = null) => Run(() =>
        Scaffold.Module(module_id, name, package, summary, author, "0.7.0-preview.1"));

    // ------------------------------------------------------------------ helpers

    static NodeCatalog ValidationCatalog(EngineCatalog e) =>
        ValidationCatalogs.GetValue(e, x => new Simulator(x, null, 0, false).BuildCatalog());

    string SafePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ToolError("Give a path.");
        string root = Path.GetFullPath(k.Options.Root);
        string full = Path.GetFullPath(Path.Combine(root, path));
        string prefix = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        if (!full.StartsWith(prefix, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            throw new ToolError($"{path} is outside the root folder {root}.");
        return full;
    }

    static T? Parse<T>(JsonElement? element, string error) where T : JsonNode
    {
        if (element is not JsonElement e || e.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return null;
        try { return JsonNode.Parse(Documents.Text(e)) as T ?? throw new ToolError(error); }
        catch (JsonException ex) { throw new ToolError(error + " " + ex.Message); }
    }

    static string Id(JsonObject n) => n["id"]!.GetValue<string>();

    /// <summary>Edit distance, to suggest the ids closest to a mistyped one.</summary>
    static int Distance(string a, string b)
    {
        var prev = new int[b.Length + 1];
        var cur = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++) prev[j] = j;
        for (int i = 1; i <= a.Length; i++)
        {
            cur[0] = i;
            for (int j = 1; j <= b.Length; j++)
                cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            (prev, cur) = (cur, prev);
        }
        return prev[b.Length];
    }

    static void AppendBlock(StringBuilder sb, JsonNode? block)
    {
        if (block is JsonValue v && v.TryGetValue<string>(out var s)) sb.AppendLine(s).AppendLine();
        else if (block is JsonObject o) sb.AppendLine("```json").AppendLine(Documents.Format(o)).AppendLine("```").AppendLine();
    }

    static void Section(StringBuilder sb, string title, JsonNode? list)
    {
        if (list is not JsonArray a || a.Count == 0) return;
        sb.AppendLine($"\n## {title}");
        foreach (var item in a) sb.AppendLine("- " + item);
    }

    static CallToolResult Run(Func<JsonNode> body) => RunText(() => Documents.Format(Documents.Clean(body())));

    /// <summary>Runs a tool body. Mistakes the agent can fix come back as an error result with a plain message.</summary>
    static CallToolResult RunText(Func<string> body)
    {
        string text;
        bool error = false;
        try { text = body(); }
        catch (ToolError e) { text = e.Message; error = true; }
        catch (JsonException e) { text = "Invalid JSON: " + e.Message; error = true; }
        return new CallToolResult { Content = [new TextContentBlock { Text = text }], IsError = error };
    }
}
