using System.Globalization;
using System.Text.Json.Nodes;
using Strand.Catalog;
using Strand.Diagnostics;
using Strand.Documents;
using Strand.Runtime;
using Strand.Values;
using Strand.Modules.Behavior;
using Strand.Modules.Dialogue;
using Strand.Modules.Inventory;
using Strand.Modules.Quests;
using StrandJson = Strand.Json.JsonValue;

namespace Strand.Mcp;

/// <summary>A scene object in a simulation: a name, an active flag and a tag.</summary>
public sealed class SimObject
{
    public SimObject(string name) { Name = name; }
    public string Name { get; }
    public string Tag { get; set; } = "Untagged";
    public bool Active { get; set; } = true;
    public bool Destroyed { get; set; }
    /// <summary>The parent in the scene hierarchy, for commands sent "and children".</summary>
    public SimObject? Parent { get; set; }

    public bool IsInside(SimObject root)
    {
        for (var o = this; o != null; o = o.Parent) if (o == root) return true;
        return false;
    }

    public override string ToString() => Name;
}

/// <summary>
/// Runs Events on the C# core without an engine. Core nodes run for real. Engine nodes (Unity,
/// modules) come from the engine's catalog and run as stubs: Instructions are recorded as engine
/// calls (and wait when they have a duration and wait for it), Conditions and Signals return
/// values from <c>stubs</c> or a sensible default. A few are simulated: send command, set active,
/// destroy, random, vectors, object names and held input buttons. The official modules (Inventory,
/// Quest, Dialogue, Behavior) run for real when the engine catalog has their nodes: unknown items and
/// quests are created on the fly, conversations play headless (lines go on by themselves, menus pick
/// the first option or the next <c>choose</c> step), and Behavior agents live in a flat world where
/// objects are points (setup.world places them; nothing blocks the view unless setup.walls says so).
/// </summary>
public sealed class Simulator
{
    const int MaxTicks = 200_000;
    const int MaxRecords = 500;

    readonly EngineCatalog engine;
    readonly JsonObject stubs;
    readonly Random random;
    readonly Dictionary<string, SimObject> objects = new(StringComparer.Ordinal);
    readonly HashSet<string> held = new(StringComparer.OrdinalIgnoreCase);
    readonly List<(double At, SimObject Obj)> pendingDestroy = new();
    readonly JsonArray log = new();
    readonly JsonArray calls = new();
    readonly JsonArray trace = new();
    readonly JsonArray runErrors = new();
    readonly JsonArray warnings = new();
    readonly Dictionary<EventInstance, string[]> references = new();
    readonly JsonArray transcript = new();
    readonly JsonArray stateLog = new();
    readonly HashSet<string> modules = new(StringComparer.Ordinal);
    readonly bool keepTrace;
    readonly int seed;
    SimpleWorld? world;
    readonly HashSet<(SimObject, SimObject)> walls = new();
    int started, completed, stopped, canceled, errors, dropped;
    Host host = null!;

    public Simulator(EngineCatalog engine, JsonObject? stubs, int seed, bool keepTrace)
    {
        this.engine = engine;
        this.stubs = stubs ?? new JsonObject();
        random = new Random(seed);
        this.seed = seed;
        this.keepTrace = keepTrace;
    }

    /// <summary>The catalog the simulation runs: the core, plus a stub for every other node of the engine.</summary>
    public NodeCatalog BuildCatalog()
    {
        var catalog = NodeCatalog.CreateCore();
        modules.Clear();
        foreach (var (prefix, add) in Modules)
        {
            if (!engine.ById.Keys.Any(id => id.StartsWith(prefix, StringComparison.Ordinal))) continue;
            add(catalog);
            modules.Add(prefix.TrimEnd('.'));
        }
        foreach (var n in engine.Nodes.OfType<JsonObject>())
        {
            string id = n["id"]!.GetValue<string>();
            if (catalog.TryGet(id, out _)) continue;
            try { catalog.Add(Stub(n)); }
            catch (ArgumentException e) { warnings.Add($"{id}: {e.Message}"); }
        }
        return catalog;
    }

    static readonly (string Prefix, Func<NodeCatalog, NodeCatalog> Add)[] Modules =
    {
        ("inventory.", InventoryNodes.AddTo),
        ("quest.", QuestNodes.AddTo),
        ("dialogue.", DialogueNodes.AddTo),
        ("behavior.", BehaviorNodes.AddTo),
    };

    /// <summary>
    /// Runs the simulation. <paramref name="events"/> holds objects with <c>document</c> and an optional
    /// <c>object</c> name; Events on the same object share local variables.
    /// </summary>
    public JsonObject Run(JsonArray events, JsonObject? globals, JsonArray? steps, double dt, JsonObject? setup = null)
    {
        if (dt <= 0 || double.IsNaN(dt)) throw new ToolError("dt must be a positive number of seconds.");
        host = new Host(BuildCatalog())
        {
            Tracer = OnTrace,
            LogHandler = (run, text, level) => Add(log, new JsonObject
            {
                ["t"] = Round(run.Host.Time), ["object"] = run.Event.Owner?.ToString(), ["event"] = run.Event.Document.Name,
                ["level"] = level, ["text"] = text,
            }),
        };
        host.NodeException += (run, e) => warnings.Add($"{run.Event.Document.Name}: {e.GetType().Name}: {e.Message}");
        host.RunFailed += run =>
        {
            // The run-end trace comes first: add the message to its entry.
            if (runErrors.Count > 0 && runErrors[^1] is JsonObject last && last["run"]?.GetValue<int>() == run.Id && last["message"] is null)
            {
                last["message"] = run.ErrorMessage;
                if (run.ErrorAt != null) last["at"] = run.ErrorAt;
            }
        };
        host.ObjectResolver = Resolve;
        host.ObjectNamer = o => o is SimObject so ? so.Name : o.ToString() ?? "?";
        SetUpModules();
        if (setup != null)
        {
            ApplySetup(setup);
            ApplyWorld(setup);
        }

        if (globals != null)
            foreach (var (name, value) in globals) host.Variables.Set(VariableScope.Global, name, ToValue(value));

        var problems = new JsonArray();
        for (int i = 0; i < events.Count; i++)
        {
            if (events[i] is not JsonObject entry) throw new ToolError($"events[{i}] must be an object with a document.");
            var obj = Object(entry["object"]?.GetValue<string>() ?? "Self");
            if (entry["tag"]?.GetValue<string>() is string tag) obj.Tag = tag;
            if (entry["parent"]?.GetValue<string>() is string parent) obj.Parent = Object(parent);
            if (entry["locals"] is JsonObject locals)
                foreach (var (name, value) in locals) host.Variables.Set(VariableScope.Local, name, ToValue(value), obj);
            var docNode = entry["document"] ?? throw new ToolError($"events[{i}] has no document.");
            EventDocument doc;
            try { doc = EventDocument.FromJson(StrandJson.Parse(Documents.Text(docNode))); }
            catch (Exception e) when (e is FormatException or ArgumentException) { throw new ToolError($"events[{i}]: {e.Message}"); }
            var refs = (entry["references"] as JsonArray)?.Select(r => r?.GetValue<string>() ?? "").ToArray() ?? Array.Empty<string>();
            try
            {
                // Register the references before On start runs: load disabled, then enable.
                bool enabled = doc.Enabled;
                doc.Enabled = false;
                var loaded = host.Load(doc, obj, obj);
                references[loaded] = refs;
                doc.Enabled = enabled;
                if (enabled) loaded.Enable();
            }
            catch (ValidationException e)
            {
                foreach (var p in e.Problems) problems.Add(new JsonObject { ["event"] = i, ["path"] = p.Path, ["code"] = p.Code, ["message"] = p.Message });
            }
        }
        if (problems.Count > 0) return new JsonObject { ["ok"] = false, ["problems"] = problems };

        var timeline = new JsonArray();
        int ticks = 0;
        for (int i = 0; steps != null && i < steps.Count; i++)
        {
            if (steps[i] is not JsonObject step) throw new ToolError($"steps[{i}] must be an object.");
            timeline.Add(new JsonObject { ["step"] = i, ["t"] = Round(host.Time), ["do"] = step.DeepClone() });
            RunStep(step, i, dt, ref ticks);
        }

        return new JsonObject
        {
            ["ok"] = errors == 0,
            ["time"] = Round(host.Time),
            ["frames"] = host.Frame,
            ["log"] = log,
            ["engine_calls"] = calls,
            ["variables"] = Variables(),
            ["runs"] = new JsonObject
            {
                ["started"] = started, ["completed"] = completed, ["stopped"] = stopped, ["canceled"] = canceled,
                ["errors"] = errors, ["dropped_requests"] = dropped, ["error_details"] = runErrors, ["still_running"] = Active(),
            },
            ["steps"] = timeline,
            ["trace"] = keepTrace ? trace : null,
            ["modules"] = ModuleState(),
            ["warnings"] = warnings.Count > 0 ? warnings : null,
        };
    }

    void SetUpModules()
    {
        if (modules.Contains("inventory")) InventoryService.Of(host).CreateUnknownItems = true;
        if (modules.Contains("quest")) QuestService.Of(host).CreateUnknown = true;
        if (modules.Contains("behavior"))
        {
            world = new SimpleWorld
            {
                TagOf = o => o is SimObject so ? so.Tag : "Untagged",
                LineOfSight = (viewer, target) => viewer is not SimObject a || target is not SimObject b || !walls.Contains((a, b)),
            };
            foreach (var obj in objects.Values) _ = world[obj];
            var behavior = BehaviorService.Of(host);
            behavior.World = world;
            behavior.Random = new Random(seed);
            behavior.StateChanged += agent => Add(stateLog, new JsonObject
            {
                ["t"] = Round(host.Time), ["agent"] = host.NameOf(agent.Object), ["state"] = agent.State,
                ["from"] = agent.Previous.Length > 0 ? agent.Previous : null,
            });
        }
        if (modules.Contains("dialogue"))
        {
            var dialogue = DialogueService.Of(host);
            dialogue.LineShown += line => Add(transcript, new JsonObject
            {
                ["t"] = Round(host.Time), ["speaker"] = line.Name.Length > 0 ? line.Name : null, ["text"] = line.Text,
            });
            dialogue.OptionPicked += (index, text) => Add(transcript, new JsonObject
            {
                ["t"] = Round(host.Time), ["picked"] = text, ["option"] = index + 1, ["of"] = dialogue.Options.Count,
            });
        }
    }

    /// <summary>Item and quest definitions and starting bags, from the setup argument.</summary>
    void ApplySetup(JsonObject setup)
    {
        string Text(JsonNode? n, string fallback) => n?.GetValue<string>() ?? fallback;
        if (setup["items"] is JsonArray items)
        {
            if (!modules.Contains("inventory")) throw new ToolError("setup.items needs the inventory module's nodes in the catalog.");
            var inventory = InventoryService.Of(host);
            foreach (var node in items)
            {
                if (node is not JsonObject o || o["id"] is null) throw new ToolError("Each setup item needs an id.");
                string id = Text(o["id"], "");
                var item = new ItemDefinition(id, Text(o["name"], id))
                {
                    Description = Text(o["description"], ""),
                    MaxStack = o["maxStack"]?.GetValue<int>() ?? 99,
                    ConsumeOnUse = o["consumeOnUse"]?.GetValue<bool>() ?? false,
                };
                if (o["properties"] is JsonObject props)
                    foreach (var (name, value) in props) item.Properties[name] = ToValue(value);
                inventory.Items.Add(item);
            }
        }
        if (setup["bags"] is JsonObject bags)
        {
            if (!modules.Contains("inventory")) throw new ToolError("setup.bags needs the inventory module's nodes in the catalog.");
            var inventory = InventoryService.Of(host);
            foreach (var (owner, node) in bags)
            {
                var o = node as JsonObject ?? throw new ToolError($"setup.bags.{owner} must be an object.");
                var bag = inventory.SetUpBag(Object(owner), o["slots"]?.GetValue<int>() ?? 0, Text(o["title"], owner));
                if (o["items"] is JsonObject contents)
                    foreach (var (id, amount) in contents) inventory.Stock(bag, inventory.RequireItem(id), amount!.GetValue<int>());
            }
        }
        if (setup["quests"] is JsonArray questList)
        {
            if (!modules.Contains("quest")) throw new ToolError("setup.quests needs the quest module's nodes in the catalog.");
            var quests = QuestService.Of(host);
            foreach (var node in questList)
            {
                if (node is not JsonObject o || o["id"] is null) throw new ToolError("Each setup quest needs an id.");
                string id = Text(o["id"], "");
                var quest = new QuestDefinition(id, Text(o["title"], id))
                {
                    Description = Text(o["description"], ""),
                    Order = Text(o["order"], "together") == "in-order" ? TaskOrder.InOrder : TaskOrder.Together,
                    Automatic = o["automatic"]?.GetValue<bool>() ?? true,
                };
                foreach (var t in o["tasks"] as JsonArray ?? new JsonArray())
                {
                    if (t is not JsonObject task || task["id"] is null) throw new ToolError($"Each task of the quest {id} needs an id.");
                    string taskId = Text(task["id"], "");
                    quest.WithTask(taskId, Text(task["title"], taskId), task["required"]?.GetValue<int>() ?? 1, task["optional"]?.GetValue<bool>() ?? false);
                }
                quests.Book.Add(quest);
            }
        }
    }

    /// <summary>Places Behavior bodies, routes, senses and walls, from setup.world and setup.walls.</summary>
    void ApplyWorld(JsonObject setup)
    {
        if (setup["world"] is not JsonObject places && setup["walls"] is null) return;
        if (world == null) throw new ToolError("setup.world and setup.walls need the behavior module's nodes in the catalog.");
        foreach (var (name, node) in setup["world"] as JsonObject ?? new JsonObject())
        {
            var o = node as JsonObject ?? throw new ToolError($"setup.world.{name} must be an object.");
            var obj = Object(name);
            var body = world[obj];
            if (o["position"] is JsonNode p) body.Position = Point(p, $"setup.world.{name}.position");
            if (o["forward"] is JsonNode f) body.Forward = Point(f, $"setup.world.{name}.forward").Flat.Normalized;
            if (o["tag"]?.GetValue<string>() is string tag) obj.Tag = tag;
            if (o["height"] is JsonNode h) body.Height = h.GetValue<double>();
            if (o["stops"] is JsonArray stops) body.Stops = stops.Select((s, i) => Point(s!, $"setup.world.{name}.stops[{i}]")).ToList();
            if (o["sight"] is JsonObject sight)
            {
                if (sight["range"] is JsonNode r) body.Senses.SightRange = r.GetValue<double>();
                if (sight["angle"] is JsonNode a) body.Senses.SightAngle = a.GetValue<double>();
                if (sight["eyes"] is JsonNode e) body.Senses.EyeHeight = e.GetValue<double>();
            }
            if (o["hearing"] is JsonNode hearing) body.Senses.Hearing = hearing.GetValue<double>();
            if (o["state"]?.GetValue<string>() is string state) BehaviorService.Of(host).Agent(obj).StartState = state;
        }
        foreach (var pair in setup["walls"] as JsonArray ?? new JsonArray()) Wall(pair, true, "setup.walls");
    }

    void Wall(JsonNode? pair, bool blocked, string where)
    {
        if (pair is not JsonArray two || two.Count != 2) throw new ToolError($"{where}: each wall is a pair of object names, such as [\"Guard\", \"Player\"].");
        var a = Object(two[0]!.GetValue<string>());
        var b = Object(two[1]!.GetValue<string>());
        if (blocked) { walls.Add((a, b)); walls.Add((b, a)); }
        else { walls.Remove((a, b)); walls.Remove((b, a)); }
    }

    static Point3 Point(JsonNode node, string where)
    {
        if (node is not JsonArray a || a.Count < 2 || a.Count > 3) throw new ToolError($"{where} must be [x, y, z].");
        return Point3.FromVector(a.Select(x => x!.GetValue<double>()).ToArray());
    }

    /// <summary>What the modules hold at the end: bags and their items, quests and tasks, the conversation.</summary>
    JsonObject? ModuleState()
    {
        if (modules.Count == 0) return null;
        var state = new JsonObject();
        if (modules.Contains("inventory") && host.TryGetService<InventoryService>(out var inventory))
        {
            var bags = new JsonObject();
            foreach (var bag in inventory.Bags)
            {
                var items = new JsonObject();
                foreach (var stack in bag.Stacks) items[stack.Item.Id] = (items[stack.Item.Id]?.GetValue<int>() ?? 0) + stack.Amount;
                bags[host.NameOf(bag.Owner)] = items;
            }
            state["inventory"] = bags;
        }
        if (modules.Contains("quest") && host.TryGetService<QuestService>(out var quests))
        {
            var list = new JsonObject();
            foreach (var p in quests.Started)
            {
                var tasks = new JsonObject();
                foreach (var t in p.Tasks)
                    tasks[t.Definition.Id] = t.Definition.Required > 1
                        ? $"{QuestNames.Of(t.State)} {t.Count}/{t.Definition.Required}"
                        : QuestNames.Of(t.State);
                list[p.Definition.Id] = new JsonObject { ["state"] = QuestNames.Of(p.State), ["tasks"] = tasks };
            }
            state["quests"] = list;
        }
        if (modules.Contains("behavior") && host.TryGetService<BehaviorService>(out var behavior) && world != null)
        {
            var agents = new JsonObject();
            foreach (var agent in behavior.Agents)
            {
                var a = new JsonObject();
                if (agent.State.Length > 0) a["state"] = agent.State;
                world.TryGetPosition(agent.Object, out var at);
                a["position"] = new JsonArray(Round(at.X), Round(at.Y), Round(at.Z));
                if (behavior.IsMoving(agent.Object)) a["moving"] = true;
                if (agent.LastDecision.Length > 0) a["last_decision"] = agent.LastDecision;
                if (agent.LastHeard is Point3 heard) a["last_heard"] = new JsonArray(Round(heard.X), Round(heard.Y), Round(heard.Z));
                agents[host.NameOf(agent.Object)] = a;
            }
            state["behavior"] = agents;
            state["behavior_states"] = stateLog;
        }
        if (modules.Contains("dialogue"))
        {
            state["dialogue"] = transcript;
            if (host.TryGetService<DialogueService>(out var dialogue) && dialogue.IsOpen) state["conversation_open"] = true;
        }
        return state;
    }

    /// <summary>Object references for module nodes: self, target, "#i" from the Event's reference table, or a name.</summary>
    object? Resolve(EventInstance ev, RunArgs args, Reference? r)
    {
        if (r == null || r.Path == "self") return ev.Owner;
        if (r.Kind != "object") return null;
        if (r.Path == "target") return args.Target;
        if (!r.Path.StartsWith('#')) return Object(r.Path);
        return int.TryParse(r.Path[1..], out int i) && references.TryGetValue(ev, out var refs) && i >= 0 && i < refs.Length && !refs[i].StartsWith('@')
            ? Object(refs[i]) : null;
    }

    void RunStep(JsonObject step, int index, double dt, ref int ticks)
    {
        string? Str(string key) => step[key]?.GetValue<string>();
        IReadOnlyDictionary<string, Value>? Params() =>
            step["params"] is JsonObject p ? p.ToDictionary(kv => kv.Key, kv => ToValue(kv.Value)) : null;
        SimObject? Target() => Str("target") is string t ? Object(t) : null;

        if (step["wait"] is JsonNode w)
        {
            double seconds = w.GetValue<double>();
            int n = (int)Math.Ceiling(seconds / dt - 1e-9);
            for (int k = 0; k < n; k++) Tick(dt, ref ticks);
        }
        else if (step["ticks"] is JsonNode t)
        {
            int n = t.GetValue<int>();
            for (int k = 0; k < n; k++) Tick(dt, ref ticks);
        }
        else if (Str("command") is string command)
        {
            var target = Target();
            var parameters = Params();
            foreach (var ev in EventsOf(Str("object"))) ev.SendCommand(command, target, parameters);
        }
        else if (Str("fire") is string trigger)
        {
            var with = step["with"] as JsonObject;
            var args = new RunArgs(null, Target(), Params());
            int fired = 0;
            foreach (var ev in EventsOf(Str("object"))) fired += ev.Fire(trigger, args, node => Matches(node, with));
            if (fired == 0) warnings.Add($"steps[{index}]: no enabled Trigger {trigger} matched.");
        }
        else if (Str("set") is string name)
        {
            var scope = Strand.Runtime.Variables.ParseScope(Str("scope") ?? "global");
            var owner = scope == VariableScope.Local ? Object(Str("object") ?? "Self") : null;
            host.Variables.Set(scope, name, ToValue(step["value"]), owner);
        }
        else if (Str("press") is string press)
        {
            held.Add(press);
            FireInput("input.button.on-press@1", press);
            FireKey(press);
        }
        else if (Str("release") is string release)
        {
            held.Remove(release);
            FireInput("input.button.on-release@1", release);
        }
        else if (Str("hold") is string hold) held.Add(hold);
        else if (Str("choose") is string choose)
        {
            if (!modules.Contains("dialogue")) throw new ToolError($"steps[{index}]: choose needs the dialogue module's nodes in the catalog.");
            DialogueService.Of(host).Script(choose);
        }
        else if (Str("place") is string place)
        {
            if (world == null) throw new ToolError($"steps[{index}]: place needs the behavior module's nodes in the catalog.");
            var body = world[Object(place)];
            if (step["at"] is JsonNode at) body.Position = Point(at, $"steps[{index}].at");
            if (step["forward"] is JsonNode f) body.Forward = Point(f, $"steps[{index}].forward").Flat.Normalized;
        }
        else if (step["block"] is JsonNode block)
        {
            if (world == null) throw new ToolError($"steps[{index}]: block needs the behavior module's nodes in the catalog.");
            Wall(block, true, $"steps[{index}].block");
        }
        else if (step["unblock"] is JsonNode unblock)
        {
            if (world == null) throw new ToolError($"steps[{index}]: unblock needs the behavior module's nodes in the catalog.");
            Wall(unblock, false, $"steps[{index}].unblock");
        }
        else if (Str("enable") is string enable) SetActive(Object(enable), true);
        else if (Str("disable") is string disable) SetActive(Object(disable), false);
        else throw new ToolError($"steps[{index}]: unknown step. Use wait, ticks, command, fire, set, press, release, hold, choose, place, block, unblock, enable or disable.");
    }

    void Tick(double dt, ref int ticks)
    {
        if (++ticks > MaxTicks) throw new ToolError($"The simulation is limited to {MaxTicks} ticks. Use a larger dt or shorter waits.");
        host.Tick(dt);
        for (int i = pendingDestroy.Count - 1; i >= 0; i--)
        {
            if (pendingDestroy[i].At > host.Time + 1e-9) continue;
            Destroy(pendingDestroy[i].Obj);
            pendingDestroy.RemoveAt(i);
        }
    }

    static bool Matches(CompiledNode trigger, JsonObject? with)
    {
        if (with == null) return true;
        foreach (var (key, value) in with)
        {
            if (!trigger.TryGetLiteral(key, out var literal) || literal.IsNull) continue;
            if (literal.Kind == ValueKind.Text && literal.AsText.Length == 0) continue;
            if (literal != ToValue(value)) return false;
        }
        return true;
    }

    void FireInput(string trigger, string binding)
    {
        foreach (var ev in host.Events.ToArray())
            ev.Fire(trigger, RunArgs.Empty, node => node.TryGetLiteral("binding", out var b) && b.Kind == ValueKind.Text && BindingMatches(b.AsText, binding));
    }

    void FireKey(string binding)
    {
        string key = binding[(binding.LastIndexOf('/') + 1)..];
        foreach (var ev in host.Events.ToArray())
            ev.Fire("unity.input.on-key-down@1", RunArgs.Empty, node => node.TryGetLiteral("key", out var k) && k.Kind == ValueKind.Text && string.Equals(k.AsText, key, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Bindings may list alternatives separated by <c>|</c>; "wasd" and "arrows" are named composites.</summary>
    static bool BindingMatches(string bindings, string pressed) =>
        bindings.Split('|').Any(b => string.Equals(b.Trim(), pressed, StringComparison.OrdinalIgnoreCase));

    bool IsHeld(string bindings) => bindings.Split('|').Any(b => held.Contains(b.Trim()));

    IEnumerable<EventInstance> EventsOf(string? objectName) =>
        host.Events.Where(e => objectName == null || (e.Owner as SimObject)?.Name == objectName).ToArray();

    SimObject Object(string name)
    {
        if (!objects.TryGetValue(name, out var obj))
        {
            objects[name] = obj = new SimObject(name);
            if (world != null) _ = world[obj];
        }
        return obj;
    }

    void SetActive(SimObject obj, bool active)
    {
        obj.Active = active;
        if (world != null) world[obj].Present = active;
        foreach (var ev in host.Events.Where(e => e.Owner == obj).ToArray())
        {
            if (active) ev.Enable();
            else ev.Disable();
        }
    }

    void Destroy(SimObject obj)
    {
        obj.Destroyed = true;
        obj.Active = false;
        if (world != null) world[obj].Destroyed = true;
        foreach (var ev in host.Events.Where(e => e.Owner == obj).ToArray()) host.Unload(ev);
    }

    // ------------------------------------------------------------------ stubs

    NodeDescriptor Stub(JsonObject n)
    {
        string id = n["id"]!.GetValue<string>();
        string title = n["title"]?.GetValue<string>() ?? id;
        var ps = (n["params"] as JsonArray ?? new JsonArray()).OfType<JsonObject>().Select(ToParam).ToArray();
        string kind = n["kind"]?.GetValue<string>() ?? "instruction";
        return kind switch
        {
            "trigger" => NodeDescriptor.Trigger(id, title, ps),
            "condition" => NodeDescriptor.ForCondition(id, title, ctx => Check(id, ctx), ps),
            "signal" => NodeDescriptor.ForSignal(id, title, ParseType(n["returns"]?.GetValue<string>()), ctx => Get(id, n, ctx), ps),
            _ => NodeDescriptor.Instruction(id, title, () => new StubInstruction(this), ps),
        };
    }

    static ParamDescriptor ToParam(JsonObject p)
    {
        string name = p["name"]!.GetValue<string>();
        string type = p["type"]?.GetValue<string>() ?? "any";
        bool has = p.ContainsKey("default");
        JsonNode? def = p["default"];
        var values = (p["values"] as JsonArray)?.Select(v => v!.GetValue<string>()).ToArray() ?? Array.Empty<string>();
        double[] Vec(int size) => def is JsonArray a ? a.Select(x => x!.GetValue<double>()).Concat(new double[size]).Take(size).ToArray() : new double[size];
        return type switch
        {
            "number" => ParamDescriptor.Number(name, has && def != null ? def.GetValue<double>() : null),
            "integer" => ParamDescriptor.Integer(name, has && def != null ? (long)def.GetValue<double>() : null),
            "string" => ParamDescriptor.String(name, has && def != null ? def.GetValue<string>() : null),
            "bool" => ParamDescriptor.Bool(name, has && def != null ? def.GetValue<bool>() : null),
            "enum" => ParamDescriptor.Enum(name, def?.GetValue<string>() ?? values.FirstOrDefault() ?? "", values.Length > 0 ? values : new[] { "" }),
            "values" => ParamDescriptor.Values(name),
            "instructions" => ParamDescriptor.Instructions(name),
            "conditions" => ParamDescriptor.Conditions(name),
            "vector2" => ParamDescriptor.Vector2(name, Vec(2)[0], Vec(2)[1]),
            "vector3" => ParamDescriptor.Vector3(name, Vec(3)[0], Vec(3)[1], Vec(3)[2]),
            "color" => ParamDescriptor.Color(name, def?.GetValue<string>() ?? "#FFFFFF"),
            "object" => ParamDescriptor.Object(name),
            "asset" => ParamDescriptor.Asset(name),
            _ => ParamDescriptor.Any(name, has ? StrandJson.Parse(def?.ToJsonString() ?? "null") : null),
        };
    }

    static ParamType ParseType(string? name) => name switch
    {
        "number" => ParamType.Number, "integer" => ParamType.Integer, "string" => ParamType.String, "bool" => ParamType.Bool,
        "enum" => ParamType.Enum, "values" => ParamType.Values, "vector2" => ParamType.Vector2, "vector3" => ParamType.Vector3,
        "color" => ParamType.Color, "object" => ParamType.Object, "asset" => ParamType.Asset, _ => ParamType.Any,
    };

    bool Check(string id, NodeContext ctx)
    {
        if (stubs[id] is JsonNode s) return s.GetValue<bool>();
        switch (id)
        {
            case "unity.random.chance@1": return random.NextDouble() * 100 < ctx.Number("percent");
            case "unity.gameobject.is-active@1": return ObjectOf(ctx, "target") is SimObject a && a.Active;
            case "unity.gameobject.has-tag@1": return ObjectOf(ctx, "target") is SimObject t && t.Tag == ctx.Text("tag");
            case "input.button.is-held@1": return IsHeld(ctx.Text("binding"));
            case "unity.input.is-key-held@1": return held.Any(b => b.EndsWith("/" + ctx.Text("key"), StringComparison.OrdinalIgnoreCase));
            default: return false;
        }
    }

    Value Get(string id, JsonObject n, NodeContext ctx)
    {
        if (stubs[id] is JsonNode s) return ToValue(s);
        switch (id)
        {
            case "unity.math.vector@1": return Value.FromVector(ctx.Number("x"), ctx.Number("y"), ctx.Number("z"));
            case "unity.random.number@1":
            {
                double min = ctx.Number("min"), max = ctx.Number("max");
                if (ctx.Bool("whole")) return Value.FromNumber(random.Next((int)Math.Ceiling(min), (int)Math.Floor(max) + 1));
                return Value.FromNumber(min + random.NextDouble() * (max - min));
            }
            case "unity.gameobject.name@1": return Value.FromText(ObjectOf(ctx, "target")?.Name ?? "");
            case "unity.transform.position@1" when world != null && ObjectOf(ctx, "target") is SimObject placed:
                return world[placed].Position.ToValue();
        }
        return n["returns"]?.GetValue<string>() switch
        {
            "number" or "integer" => Value.FromNumber(0),
            "string" => Value.EmptyText,
            "bool" => Value.False,
            "vector2" => Value.FromVector(0, 0),
            "vector3" => Value.FromVector(0, 0, 0),
            "color" => Value.FromText("#FFFFFF"),
            _ => Value.Null,
        };
    }

    /// <summary>Resolves an object param: null is the Event's owner, "target" the run's Target, else a name.</summary>
    SimObject? ObjectOf(NodeContext ctx, string param) => Resolve(ctx.Event, ctx.Args, ctx.Reference(param)) as SimObject;

    sealed class StubInstruction : Instruction
    {
        readonly Simulator sim;
        double end;
        string clock = "game";

        public StubInstruction(Simulator sim) { this.sim = sim; }

        protected override Step Enter(InstructionContext ctx)
        {
            double wait = sim.Call(ctx);
            if (wait <= 0) return Step.Next;
            if (ctx.Node.Descriptor.IndexOf("clock") >= 0) clock = ctx.Enum("clock");
            end = ctx.Now(clock) + wait;
            return Step.Running;
        }

        protected override Step Tick(InstructionContext ctx) => ctx.Now(clock) + 1e-9 >= end ? Step.Next : Step.Running;
    }

    /// <summary>Records an engine Instruction, applies the few that change the simulation, and returns how long it waits.</summary>
    double Call(InstructionContext ctx)
    {
        var d = ctx.Node.Descriptor;
        var values = new JsonObject();
        foreach (var p in d.Params)
        {
            if (p.Type is ParamType.Instructions or ParamType.Conditions) continue;
            values[p.Name] = JsonNode.Parse(ctx.Any(p.Name).ToJson().ToString());
        }
        Add(calls, new JsonObject
        {
            ["t"] = Round(ctx.Host.Time), ["frame"] = ctx.Host.Frame, ["object"] = ctx.Event.Owner?.ToString(),
            ["event"] = ctx.Event.Document.Name, ["run"] = ctx.Run.Id, ["node"] = d.Id, ["params"] = values,
        });

        switch (d.Id)
        {
            case "unity.event.send-command@1":
            {
                var target = ObjectOf(ctx, "target");
                string command = ctx.Text("command");
                bool children = ctx.Bool("children");
                if (target == null) return 0;
                foreach (var ev in host.Events.Where(e => e.Owner is SimObject o && (o == target || children && o.IsInside(target))).ToArray())
                    ev.SendCommand(command, ctx.Event.Owner, null);
                return 0;
            }
            case "unity.gameobject.set-active@1":
                if (ObjectOf(ctx, "target") is SimObject o) SetActive(o, ctx.Bool("active"));
                return 0;
            case "unity.gameobject.destroy@1":
                if (ObjectOf(ctx, "target") is SimObject dead) pendingDestroy.Add((ctx.Host.Time + ctx.Number("delay"), dead));
                return 0;
        }
        // Tweens and moves wait for their duration unless their mode says not to.
        if (d.IndexOf("duration") < 0) return 0;
        if (d.IndexOf("mode") >= 0 && ctx.Enum("mode") != "wait") return 0;
        return Math.Max(0, ctx.Number("duration"));
    }

    // ------------------------------------------------------------------ output

    void OnTrace(TraceEvent e)
    {
        switch (e.Kind)
        {
            case TraceKind.RunStart: started++; break;
            case TraceKind.RequestDropped: dropped++; break;
            case TraceKind.RunEnd:
                switch (e.Status)
                {
                    case "completed": completed++; break;
                    case "stopped": stopped++; break;
                    case "canceled": canceled++; break;
                    case "error":
                        errors++;
                        Add(runErrors, new JsonObject { ["t"] = Round(e.Time), ["object"] = e.Event.Owner?.ToString(), ["event"] = e.Event.Document.Name, ["run"] = e.Run, ["reason"] = e.Reason, ["text"] = e.Text });
                        break;
                }
                break;
        }
        if (!keepTrace) return;
        var json = JsonNode.Parse(e.ToString())!.AsObject();
        json["object"] = e.Event.Owner?.ToString();
        json["event"] = e.Event.Document.Name;
        Add(trace, json);
    }

    JsonObject Variables()
    {
        var global = new JsonObject();
        foreach (var (k, v) in host.Variables.Snapshot(VariableScope.Global).OrderBy(x => x.Key, StringComparer.Ordinal)) global[k] = JsonNode.Parse(v.ToJson().ToString());
        var local = new JsonObject();
        foreach (var obj in objects.Values)
        {
            var vars = host.Variables.Snapshot(VariableScope.Local, obj);
            if (vars.Count == 0) continue;
            var o = new JsonObject();
            foreach (var (k, v) in vars.OrderBy(x => x.Key, StringComparer.Ordinal)) o[k] = JsonNode.Parse(v.ToJson().ToString());
            local[obj.Name] = o;
        }
        return new JsonObject { ["global"] = global, ["local"] = local };
    }

    JsonArray Active()
    {
        var list = new JsonArray();
        var paths = new List<string>();
        foreach (var ev in host.Events)
            foreach (var run in ev.ActiveRuns)
            {
                paths.Clear();
                run.GetActivePaths(paths);
                list.Add(new JsonObject { ["object"] = ev.Owner?.ToString(), ["event"] = ev.Document.Name, ["run"] = run.Id, ["at"] = string.Join(", ", paths) });
            }
        return list;
    }

    static void Add(JsonArray list, JsonNode item)
    {
        if (list.Count < MaxRecords) list.Add(item);
        else if (list.Count == MaxRecords) list.Add(new JsonObject { ["truncated"] = true });
    }

    static double Round(double t) => Math.Round(t, 4);

    static Value ToValue(JsonNode? node)
    {
        var json = StrandJson.Parse(node?.ToJsonString() ?? "null");
        return Value.TryFromJson(json, out var v) ? v : throw new ToolError("Not a value: " + json);
    }
}
