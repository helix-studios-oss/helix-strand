using System.Globalization;
using System.Text.Json.Nodes;
using Strand.Catalog;
using Strand.Diagnostics;
using Strand.Documents;
using Strand.Runtime;
using Strand.Values;
using Strand.Modules.Behavior;
using Strand.Modules.Character;
using Strand.Modules.Traversal;
using Strand.Modules.Dialogue;
using Strand.Modules.Inventory;
using Strand.Modules.Quests;
using Strand.Modules.Stats;
using ShooterVec = Strand.Modules.Shooter.Vec3;
using MeleeVec = Strand.Modules.Melee.Vec3;
using Vec3 = Strand.Modules.Character.Vec3;
using Strand.Modules.Shooter;
using Strand.Modules.Melee;
using StrandJson = Strand.Json.JsonValue;
using Cam = Strand.Modules.Camera;
using Loco = Strand.Modules.Locomotion;
using Inter = Strand.Modules.Interaction;
using Rag = Strand.Modules.Ragdoll;
using Ff = Strand.Modules.Freeflow;
using Mt = Strand.Modules.Mounts;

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
/// Godot, modules) come from the engine's catalog and run as stubs: Instructions are recorded as engine
/// calls (and wait when they have a duration and wait for it), Conditions and Signals return
/// values from <c>stubs</c> or a sensible default. A few are simulated (their unity.*, godot.*, stage.* and unreal.* forms):
/// send command, set active, destroy (free), random, vectors, object names, tags (groups) and held input buttons. The official modules (Inventory,
/// Quest, Dialogue, Behavior, Character, Traversal, Stats, Shooter, Melee, Camera, Locomotion, Interaction, Ragdoll, Freeflow, Mounts) run for real when the engine catalog has their nodes: unknown
/// items and quests are created on the fly, conversations play headless (lines go on by themselves,
/// menus pick the first option or the next <c>choose</c> step), Behavior agents live in a flat world
/// where objects are points (setup.world places them; nothing blocks the view unless setup.walls says
/// so), and characters (setup.characters) walk on a floor among solid boxes (setup.boxes), moved by the
/// held keys (WASD or arrows, Space jumps, Left Shift runs, C crouches). Camera shots (setup.shots) follow
/// those characters and agents; a look step turns third-person, first-person and anchor shots (and zooms).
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
    SimpleCharacterWorld? characterWorld;
    SimpleTraversalWorld? traversalWorld;
    SimpleParkourWorld? parkourWorld;
    Loco.SimpleLocomotionWorld? locomotionWorld;
    Inter.SimpleInteractionWorld? interactionWorld;
    Rag.SimpleRagdollWorld? ragdollWorld;
    Ff.SimpleFreeflowWorld? freeflowWorld;
    readonly JsonArray freeflowLog = new();
    Mt.SimpleMountsWorld? mountsWorld;
    bool mountHeld, whistleHeld;
    SimpleStatsWorld? statsWorld;
    SimpleShooterWorld? shooterWorld;
    SimpleMeleeWorld? meleeWorld;
    Cam.SimpleCameraWorld? cameraWorld;
    readonly JsonArray cameraChanges = new();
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
        ("character.", CharacterNodes.AddTo),
        ("traversal.", TraversalNodes.AddTo),
        ("stats.", StatsNodes.AddTo),
        ("shooter.", ShooterNodes.AddTo),
        ("melee.", MeleeNodes.AddTo),
        ("camera.", Cam.CameraNodes.AddTo),
        ("locomotion.", Loco.LocomotionNodes.AddTo),
        ("interaction.", Inter.InteractionNodes.AddTo),
        ("ragdoll.", Rag.RagdollNodes.AddTo),
        ("freeflow.", Ff.FreeflowNodes.AddTo),
        ("mounts.", Mt.MountsNodes.AddTo),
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
        if (modules.Contains("character"))
        {
            characterWorld = new SimpleCharacterWorld();
            foreach (var obj in objects.Values) characterWorld.Add(obj, Vec3.Zero);
            CharacterService.Of(host).World = characterWorld;
        }
        if (modules.Contains("traversal"))
        {
            traversalWorld = new SimpleTraversalWorld();
            TraversalService.Of(host).World = traversalWorld;
            if (characterWorld != null)
            {
                parkourWorld = new SimpleParkourWorld(characterWorld);
                TraversalService.Of(host).Parkour = parkourWorld;
            }
        }
        if (modules.Contains("stats"))
        {
            statsWorld = new SimpleStatsWorld();
            StatsService.Of(host).World = statsWorld;
        }
        if (modules.Contains("shooter"))
        {
            shooterWorld = new SimpleShooterWorld();
            ShooterService.Of(host).World = shooterWorld;
        }
        if (modules.Contains("melee"))
        {
            meleeWorld = new SimpleMeleeWorld();
            MeleeService.Of(host).World = meleeWorld;
        }
        if (modules.Contains("locomotion"))
        {
            locomotionWorld = new Loco.SimpleLocomotionWorld();
            Loco.LocomotionService.Of(host).World = locomotionWorld;
        }
        if (modules.Contains("interaction"))
        {
            interactionWorld = new Inter.SimpleInteractionWorld();
            Inter.InteractionService.Of(host).World = interactionWorld;
        }
        if (modules.Contains("ragdoll"))
        {
            ragdollWorld = new Rag.SimpleRagdollWorld();
            Rag.RagdollService.Of(host).World = ragdollWorld;
        }
        if (modules.Contains("freeflow") && characterWorld != null)
        {
            freeflowWorld = new Ff.SimpleFreeflowWorld { Characters = characterWorld };
            var freeflow = Ff.FreeflowService.Of(host);
            freeflow.World = freeflowWorld;
            freeflow.Random = new Random(seed);
            freeflow.BlowLanded += (attacker, target, point, kind, combo) => Add(freeflowLog, new JsonObject
            {
                ["t"] = Round(host.Time), ["by"] = host.NameOf(attacker), ["on"] = host.NameOf(target),
                ["kind"] = Ff.FreeflowService.KindName(kind), ["combo"] = combo,
            });
        }
        if (modules.Contains("mounts") && characterWorld != null)
        {
            mountsWorld = new Mt.SimpleMountsWorld(characterWorld);
            Mt.MountsService.Of(host).World = mountsWorld;
        }
        if (modules.Contains("camera"))
        {
            cameraWorld = new Cam.SimpleCameraWorld { Locate = LocateForCamera };
            var camera = Cam.CameraService.Of(host);
            camera.World = cameraWorld;
            camera.Seed = seed;
            camera.ShotChanged += (from, to) => Add(cameraChanges, new JsonObject
            {
                ["t"] = Round(host.Time), ["from"] = from != null ? host.NameOf(from.Object) : null, ["to"] = host.NameOf(to.Object),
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

    /// <summary>
    /// Places Behavior bodies, routes, senses and walls (setup.world, setup.walls), and characters and
    /// solid boxes (setup.characters, setup.boxes, setup.floor).
    /// </summary>
    void ApplyWorld(JsonObject setup)
    {
        ApplyStats(setup);
        ApplyCharacters(setup);
        ApplyGuns(setup);
        ApplyFighters(setup);
        ApplyFreeflow(setup);
        ApplyMounts(setup);
        ApplyShots(setup);
        if (setup["world"] is not JsonObject places && setup["walls"] is null) return;
        if (world == null && characterWorld == null) throw new ToolError("setup.world needs the behavior or character module's nodes in the catalog.");
        if (world == null && setup["walls"] is not null) throw new ToolError("setup.walls needs the behavior module's nodes in the catalog.");
        foreach (var (name, node) in setup["world"] as JsonObject ?? new JsonObject())
        {
            var o = node as JsonObject ?? throw new ToolError($"setup.world.{name} must be an object.");
            var obj = Object(name);
            if (characterWorld?.Find(obj) is SimpleCharacterWorld.Body placed)
            {
                if (o["position"] is JsonNode cp) placed.Position = Vec(cp, $"setup.world.{name}.position");
                if (o["forward"] is JsonNode cf) placed.Forward = Vec(cf, $"setup.world.{name}.forward").Flat.Normalized;
            }
            if (world == null)
            {
                if (o["tag"]?.GetValue<string>() is string t) obj.Tag = t;
                continue;
            }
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

    void ApplyCharacters(JsonObject setup)
    {
        if (setup["characters"] is null && setup["boxes"] is null && setup["floor"] is null && setup["traversables"] is null && setup["interactives"] is null) return;
        if (characterWorld == null) throw new ToolError("setup.characters, setup.boxes and setup.floor need the character module's nodes in the catalog.");
        foreach (var (name, node) in setup["characters"] as JsonObject ?? new JsonObject())
        {
            var o = node as JsonObject ?? throw new ToolError($"setup.characters.{name} must be an object.");
            var body = characterWorld.MakeCharacter(Object(name), null, o["player"]?.GetValue<bool>() ?? true);
            var s = body.Settings!;
            if (o["position"] is JsonNode p) body.Position = Vec(p, $"setup.characters.{name}.position");
            if (o["forward"] is JsonNode f) body.Forward = Vec(f, $"setup.characters.{name}.forward").Flat.Normalized;
            if (o["walk"] is JsonNode walk) s.WalkSpeed = walk.GetValue<double>();
            if (o["run"] is JsonNode run) s.RunSpeed = run.GetValue<double>();
            if (o["jump_height"] is JsonNode jump) s.JumpHeight = jump.GetValue<double>();
            if (o["air_jumps"] is JsonNode air) s.AirJumps = air.GetValue<int>();
            if (o["gravity"] is JsonNode g) s.Gravity = g.GetValue<double>();
            if (o["height"] is JsonNode h) s.Height = h.GetValue<double>();
            if (o["radius"] is JsonNode r) s.Radius = r.GetValue<double>();
            if (o["locomotion"] is JsonObject lo)
            {
                if (locomotionWorld == null) throw new ToolError("setup.characters.*.locomotion needs the locomotion module's nodes in the catalog.");
                var ls = new Loco.LocomotionSettings();
                if (lo["gait"]?.GetValue<string>() is string gait) ls.DefaultGait = gait == "walk" ? Loco.Gait.Walking : gait == "sprint" ? Loco.Gait.Sprinting : Loco.Gait.Running;
                if (lo["rotation"]?.GetValue<string>() == "view") ls.DefaultRotation = Loco.RotationMode.ViewDirection;
                foreach (var ov in lo["overlays"] as JsonArray ?? new JsonArray())
                    if (ov?.GetValue<string>() is string ovName) ls.Overlays.Add(new Loco.OverlaySpec { Name = ovName });
                if (lo["overlay"]?.GetValue<string>() is string start) ls.StartOverlay = start;
                locomotionWorld.Settings[Object(name)] = ls;
                if (lo["view"] is JsonNode view) locomotionWorld.Views[Object(name)] = Vec(view, $"setup.characters.{name}.locomotion.view");
            }
            if (o["parkour"] is JsonNode pk && (pk is JsonObject || pk.GetValue<bool>()))
            {
                if (parkourWorld == null) throw new ToolError("setup.characters.*.parkour needs the traversal module's nodes in the catalog.");
                var ps = new ParkourSettings();
                if (pk is JsonObject po && po["auto"] is JsonNode auto) ps.AutoWhenSprinting = auto.GetValue<bool>();
                parkourWorld.Settings[Object(name)] = ps;
            }
            if (o["ragdoll"] is JsonNode rg && (rg is JsonObject || rg.GetValue<bool>()))
            {
                if (ragdollWorld == null) throw new ToolError("setup.characters.*.ragdoll needs the ragdoll module's nodes in the catalog.");
                var rs = new Rag.RagdollSettings();
                if (rg is JsonObject ro)
                {
                    if (ro["full"] is JsonNode full) rs.FullImpulse = full.GetValue<double>();
                    if (ro["partial"] is JsonNode partial) rs.PartialImpulse = partial.GetValue<double>();
                    if (ro["landing"] is JsonNode landing) rs.LandingSpeed = landing.GetValue<double>();
                    if (ro["autoGetUp"] is JsonNode auto) rs.AutoGetUp = auto.GetValue<bool>();
                    if (ro["getUp"] is JsonNode hold) rs.GetUpSeconds = hold.GetValue<double>();
                }
                var rb = ragdollWorld.Add(Object(name), rs);
                if (rg is JsonObject ro2 && ro2["faceUp"] is JsonNode fu) rb.FaceUp = fu.GetValue<bool>();
            }
            if (o["interactor"]?.GetValue<bool>() == true)
            {
                if (interactionWorld == null) throw new ToolError("setup.characters.*.interactor needs the interaction module's nodes in the catalog.");
                interactionWorld.Interactors.Add(Object(name));
            }
        }
        foreach (var (box, i) in (setup["boxes"] as JsonArray ?? new JsonArray()).Select((b, i) => (b, i)))
        {
            if (box is not JsonArray six || six.Count != 6) throw new ToolError($"setup.boxes[{i}] must be [minX, minY, minZ, maxX, maxY, maxZ].");
            var v = six.Select(x => x!.GetValue<double>()).ToArray();
            characterWorld.Boxes.Add(new SimpleCharacterWorld.Box(new Vec3(v[0], v[1], v[2]), new Vec3(v[3], v[4], v[5])));
        }
        if (setup.ContainsKey("floor")) characterWorld.Floor = setup["floor"]?.GetValue<double>();
        foreach (var (name, node) in setup["traversables"] as JsonObject ?? new JsonObject())
        {
            if (traversalWorld == null) throw new ToolError("setup.traversables needs the traversal module's nodes in the catalog.");
            var o = node as JsonObject ?? throw new ToolError($"setup.traversables.{name} must be an object.");
            var kind = (o["kind"]?.GetValue<string>() ?? "") switch
            {
                "climb" => TraversalKind.Climb,
                "hang" => TraversalKind.Hang,
                "zipline" => TraversalKind.Zipline,
                var k => throw new ToolError($"setup.traversables.{name}.kind must be climb, hang or zipline, not '{k}'."),
            };
            var from = Vec(o["from"] ?? throw new ToolError($"setup.traversables.{name} needs from."), $"setup.traversables.{name}.from");
            var to = Vec(o["to"] ?? throw new ToolError($"setup.traversables.{name} needs to."), $"setup.traversables.{name}.to");
            var outward = o["out"] is JsonNode n ? Vec(n, $"setup.traversables.{name}.out") : to - from;
            var t = new Traversable(Object(name), kind, from, to, outward)
            {
                Width = o["width"]?.GetValue<double>() ?? 0,
                AutoGrab = o["auto"]?.GetValue<bool>() ?? true,
            };
            if (o["speed"] is JsonNode speed) t.Speed = speed.GetValue<double>();
            else if (kind == TraversalKind.Zipline) t.Speed = 10;
            else if (kind == TraversalKind.Hang) t.Speed = 1.5;
            traversalWorld.Items.Add(t);
        }
        foreach (var (name, node) in setup["interactives"] as JsonObject ?? new JsonObject())
        {
            if (interactionWorld == null) throw new ToolError("setup.interactives needs the interaction module's nodes in the catalog.");
            var o = node as JsonObject ?? throw new ToolError($"setup.interactives.{name} must be an object.");
            string kindName = o["kind"]?.GetValue<string>() ?? "use";
            Inter.InteractionKind? kind = null;
            foreach (Inter.InteractionKind k in Enum.GetValues(typeof(Inter.InteractionKind)))
                if (Inter.Interactive.Name(k) == kindName) kind = k;
            if (kind == null) throw new ToolError($"setup.interactives.{name}.kind must be use, button, switch, wheel, pick, carry, push, seat or cover, not '{kindName}'.");
            var at = Vec(o["position"] ?? throw new ToolError($"setup.interactives.{name} needs position."), $"setup.interactives.{name}.position");
            var facing = o["facing"] is JsonNode fn ? Vec(fn, $"setup.interactives.{name}.facing") : Vec3.Zero;
            var item = new Inter.Interactive(Object(name), kind.Value, at, facing);
            if (o["verb"]?.GetValue<string>() is string verb) item.Verb = verb;
            if (o["enabled"] is JsonNode en) item.Enabled = en.GetValue<bool>();
            if (o["on"] is JsonNode on) item.On = on.GetValue<bool>();
            if (o["range"] is JsonNode range) item.Range = range.GetValue<double>();
            if (o["approach"] is JsonNode approach) item.Approach = approach.GetValue<double>();
            if (o["crouch"] is JsonNode crouch) item.Crouch = crouch.GetValue<bool>();
            interactionWorld.Items.Add(item);
        }
    }

    /// <summary>
    /// Objects with stats (setup.stats): {"Orc": {"max-health": 50, "defense": 10}} gives stats, and an
    /// attribute for each "max-X" stat (X up to max-X, full). "attributes" lists others:
    /// {"stamina": {"max": "max-stamina", "start": 1, "regen": 10, "delay": 1}}; "health" names the
    /// attribute damage lowers.
    /// </summary>
    void ApplyStats(JsonObject setup)
    {
        if (setup["stats"] is null) return;
        if (statsWorld == null) throw new ToolError("setup.stats needs the stats module's nodes in the catalog.");
        foreach (var (name, node) in setup["stats"] as JsonObject ?? throw new ToolError("setup.stats must be an object."))
        {
            var o = node as JsonObject ?? throw new ToolError($"setup.stats.{name} must be an object.");
            var sheet = new StatSheet();
            foreach (var (key, value) in o)
            {
                if (key == "attributes" || key == "health") continue;
                if (value is not JsonValue v || !v.TryGetValue<double>(out double number))
                    throw new ToolError($"setup.stats.{name}.{key} must be a number (a stat).");
                sheet.Stats.Add(new StatDefinition(key, number));
                if (key.StartsWith("max-", StringComparison.Ordinal) && o["attributes"]?[key[4..]] is null)
                    sheet.Attributes.Add(new AttributeDefinition(key[4..], key));
            }
            foreach (var (id, a) in o["attributes"] as JsonObject ?? new JsonObject())
            {
                if (a is not JsonObject ao) throw new ToolError($"setup.stats.{name}.attributes.{id} must be an object.");
                sheet.Attributes.Add(new AttributeDefinition(id, ao["max"]?.GetValue<string>() ?? "max-" + id,
                    ao["start"]?.GetValue<double>() ?? 1, ao["regen"]?.GetValue<double>() ?? 0, ao["delay"]?.GetValue<double>() ?? 0));
            }
            if (o["health"]?.GetValue<string>() is string health) sheet.Health = health;
            statsWorld.Add(Object(name), sheet);
        }
    }

    /// <summary>
    /// Guns (setup.guns: {"Pistol": {"holder": "Hero", "position": [0, 1, 0], "direction": [0, 0, 1], "player": true,
    /// "damage": 10, "fire_rate": 6, "automatic": false, "magazine": 12, "reserve": 48, "reload": 1.2, "spread": 0,
    /// "pellets": 1, "range": 100, "speed": 0, "gravity": 0, "blast": 0, "kind": "bullet"}}), what they can hit
    /// (setup.targets: {"Orc": {"position": [0, 1, 10], "radius": 0.5}}) and setup.boxes as walls.
    /// </summary>
    void ApplyGuns(JsonObject setup)
    {
        if (setup["guns"] is null && setup["targets"] is null) return;
        if (shooterWorld == null) throw new ToolError("setup.guns and setup.targets need the shooter module's nodes in the catalog.");
        ShooterVec SV(JsonNode? node, string where, ShooterVec fallback)
        {
            if (node == null) return fallback;
            var v = Vec(node, where);
            return new ShooterVec(v.X, v.Y, v.Z);
        }
        foreach (var (name, node) in setup["guns"] as JsonObject ?? new JsonObject())
        {
            var o = node as JsonObject ?? throw new ToolError($"setup.guns.{name} must be an object.");
            double D(string key, double fallback) => o[key]?.GetValue<double>() ?? fallback;
            var s = new GunSettings
            {
                Damage = D("damage", 10), FireRate = D("fire_rate", 6), Automatic = o["automatic"]?.GetValue<bool>() ?? false,
                Magazine = (int)D("magazine", 12), Reserve = (int)D("reserve", 48), ReloadSeconds = D("reload", 1.2), Spread = D("spread", 0),
                Pellets = (int)D("pellets", 1), Range = D("range", 100), ProjectileSpeed = D("speed", 0), ProjectileGravity = D("gravity", 0),
                BlastRadius = D("blast", 0), Kind = o["kind"]?.GetValue<string>() ?? "bullet", InfiniteReserve = o["infinite"]?.GetValue<bool>() ?? false,
            };
            object? holder = o["holder"]?.GetValue<string>() is string h ? Object(h) : null;
            shooterWorld.AddGun(Object(name), SV(o["position"], $"setup.guns.{name}.position", new ShooterVec(0, 1, 0)),
                SV(o["direction"], $"setup.guns.{name}.direction", ShooterVec.Forward), s, holder, o["player"]?.GetValue<bool>() ?? false);
        }
        foreach (var (name, node) in setup["targets"] as JsonObject ?? new JsonObject())
        {
            var o = node as JsonObject ?? throw new ToolError($"setup.targets.{name} must be an object.");
            shooterWorld.AddTarget(Object(name), SV(o["position"], $"setup.targets.{name}.position", ShooterVec.Zero), o["radius"]?.GetValue<double>() ?? 0.5);
        }
        foreach (var box in setup["boxes"] as JsonArray ?? new JsonArray())
            if (box is JsonArray six && six.Count == 6)
            {
                var v = six.Select(x => x!.GetValue<double>()).ToArray();
                shooterWorld.Walls.Add((new ShooterVec(v[0], v[1], v[2]), new ShooterVec(v[3], v[4], v[5])));
            }
    }

    /// <summary>
    /// Melee fighters (setup.fighters: {"Knight": {"position": [0, 1, 0], "forward": [0, 0, 1], "player": true,
    /// "attacks": [{"name": "Slash", "damage": 10, "windup": 0.15, "active": 0.12, "recovery": 0.3, "reach": 1.8,
    /// "arc": 100, "force": 2, "stagger": 0.25}], "combo_window": 0.5, "block_reduction": 80, "block_arc": 120,
    /// "parry_window": 0.2, "parry_stagger": 1, "parry_recovery": 0.35, "kind": "melee", "perfect_dodge_before": 0.25,
    /// "perfect_dodge_after": 0.05, "perfect_dodge_cooldown": 0.6, "slow_scale": 0.15, "slow_seconds": 1.1,
    /// "counter_window": 1.1, "counter_multiplier": 2, "counter_stagger": 1, "weapons": [{"name": "Sword", "attacks": [...],
    /// "draw_seconds": 0.26, "sheathe_seconds": 0.55, "grab_at": 0, "release_at": 0.55}], "start_drawn": false,
    /// "auto_draw": true, "sheathe_after": 1.8, "sheathe_after_in_combat": 6, "threat_radius": 8}}). Attacks may be
    /// "unblockable". Positions are the fighters' middles; fighters that are also characters or Behavior agents
    /// (setup.world) follow them. setup.targets are also things attacks can hit. The player's buttons: left mouse attacks,
    /// right mouse blocks, X draws or puts away, Q switches weapon.
    /// </summary>
    void ApplyFighters(JsonObject setup)
    {
        if (setup["fighters"] is null && (setup["targets"] is null || meleeWorld == null)) return;
        if (meleeWorld == null) throw new ToolError("setup.fighters needs the melee module's nodes in the catalog.");
        MeleeVec MV(JsonNode? node, string where, MeleeVec fallback)
        {
            if (node == null) return fallback;
            var v = Vec(node, where);
            return new MeleeVec(v.X, v.Y, v.Z);
        }
        foreach (var (name, node) in setup["fighters"] as JsonObject ?? new JsonObject())
        {
            var o = node as JsonObject ?? throw new ToolError($"setup.fighters.{name} must be an object.");
            double D(JsonObject from, string key, double fallback) => from[key]?.GetValue<double>() ?? fallback;
            var defaults = new MeleeSettings();
            var s = new MeleeSettings
            {
                ComboWindow = D(o, "combo_window", 0.5), BlockReduction = D(o, "block_reduction", 80), BlockArc = D(o, "block_arc", 120),
                ParryWindow = D(o, "parry_window", 0.2), ParryStagger = D(o, "parry_stagger", 1), Kind = o["kind"]?.GetValue<string>() ?? "melee",
                ParryRecovery = D(o, "parry_recovery", defaults.ParryRecovery),
                PerfectDodgeBefore = D(o, "perfect_dodge_before", defaults.PerfectDodgeBefore), PerfectDodgeAfter = D(o, "perfect_dodge_after", defaults.PerfectDodgeAfter),
                PerfectDodgeCooldown = D(o, "perfect_dodge_cooldown", defaults.PerfectDodgeCooldown),
                SlowScale = D(o, "slow_scale", defaults.SlowScale), SlowSeconds = D(o, "slow_seconds", defaults.SlowSeconds),
                CounterWindow = D(o, "counter_window", defaults.CounterWindow), CounterMultiplier = D(o, "counter_multiplier", defaults.CounterMultiplier),
                CounterStagger = D(o, "counter_stagger", defaults.CounterStagger),
                StartDrawn = o["start_drawn"]?.GetValue<bool>() ?? defaults.StartDrawn, AutoDraw = o["auto_draw"]?.GetValue<bool>() ?? defaults.AutoDraw,
                SheatheAfter = D(o, "sheathe_after", defaults.SheatheAfter), SheatheAfterInCombat = D(o, "sheathe_after_in_combat", defaults.SheatheAfterInCombat),
                ThreatRadius = D(o, "threat_radius", defaults.ThreatRadius),
            };
            List<MeleeAttack> Attacks(JsonArray list, string where)
            {
                var result = new List<MeleeAttack>();
                int i = 0;
                foreach (var a in list)
                {
                    var ao = a as JsonObject ?? throw new ToolError($"{where}[{i}] must be an object.");
                    var d = new MeleeAttack();
                    result.Add(new MeleeAttack
                    {
                        Name = ao["name"]?.GetValue<string>() ?? $"Attack {i + 1}", Damage = D(ao, "damage", d.Damage), Windup = D(ao, "windup", d.Windup),
                        Active = D(ao, "active", d.Active), Recovery = D(ao, "recovery", d.Recovery), Reach = D(ao, "reach", d.Reach),
                        Arc = D(ao, "arc", d.Arc), Force = D(ao, "force", d.Force), Stagger = D(ao, "stagger", d.Stagger),
                        Unblockable = ao["unblockable"]?.GetValue<bool>() ?? false,
                    });
                    i++;
                }
                return result;
            }
            if (o["attacks"] is JsonArray attacks) s.Attacks = Attacks(attacks, $"setup.fighters.{name}.attacks");
            if (o["weapons"] is JsonArray weapons)
            {
                int i = 0;
                foreach (var wn in weapons)
                {
                    var wo = wn as JsonObject ?? throw new ToolError($"setup.fighters.{name}.weapons[{i}] must be an object.");
                    var d = new MeleeWeapon();
                    s.Weapons.Add(new MeleeWeapon
                    {
                        Name = wo["name"]?.GetValue<string>() ?? $"Weapon {i + 1}",
                        Attacks = wo["attacks"] is JsonArray wa ? Attacks(wa, $"setup.fighters.{name}.weapons[{i}].attacks") : new List<MeleeAttack>(),
                        DrawSeconds = D(wo, "draw_seconds", d.DrawSeconds), SheatheSeconds = D(wo, "sheathe_seconds", d.SheatheSeconds),
                        GrabAt = D(wo, "grab_at", d.GrabAt), ReleaseAt = D(wo, "release_at", d.ReleaseAt),
                    });
                    i++;
                }
            }
            var body = meleeWorld.AddFighter(Object(name), MV(o["position"], $"setup.fighters.{name}.position", new MeleeVec(0, 1, 0)),
                MV(o["forward"], $"setup.fighters.{name}.forward", MeleeVec.Forward), s, o["player"]?.GetValue<bool>() ?? false);
            body.Radius = D(o, "radius", 0.4);
        }
        foreach (var (name, node) in setup["targets"] as JsonObject ?? new JsonObject())
        {
            var o = node as JsonObject ?? throw new ToolError($"setup.targets.{name} must be an object.");
            if (!meleeWorld.Bodies.ContainsKey(Object(name)))
                meleeWorld.AddTarget(Object(name), MV(o["position"], $"setup.targets.{name}.position", MeleeVec.Zero), o["radius"]?.GetValue<double>() ?? 0.5);
        }
    }

    static Vec3 Vec(JsonNode node, string where)
    {
        if (node is not JsonArray a || a.Count < 2 || a.Count > 3) throw new ToolError($"{where} must be [x, y, z].");
        return Vec3.FromVector(a.Select(x => x!.GetValue<double>()).ToArray());
    }

    /// <summary>The player's input from the held keys: WASD or arrows walk (W is +Z), Space jumps, Left Shift runs, C or Left Ctrl crouches.</summary>
    CharacterInput HeldInput()
    {
        bool H(params string[] keys) => keys.Any(k => held.Contains("<Keyboard>/" + k) || held.Contains(k));
        double x = (H("d", "rightArrow") ? 1 : 0) - (H("a", "leftArrow") ? 1 : 0);
        double z = (H("w", "upArrow") ? 1 : 0) - (H("s", "downArrow") ? 1 : 0);
        return new CharacterInput(new Vec3(x, 0, z), H("space", "<Gamepad>/buttonSouth"), H("leftShift", "<Gamepad>/leftStickPress"),
            H("c", "leftCtrl", "<Gamepad>/buttonEast"));
    }

    void Wall(JsonNode? pair, bool blocked, string where)
    {
        if (pair is not JsonArray two || two.Count != 2) throw new ToolError($"{where}: each wall is a pair of object names, such as [\"Guard\", \"Player\"].");
        var a = Object(two[0]!.GetValue<string>());
        var b = Object(two[1]!.GetValue<string>());
        if (blocked) { walls.Add((a, b)); walls.Add((b, a)); }
        else { walls.Remove((a, b)); walls.Remove((b, a)); }
    }

    /// <summary>Where a character or a Behavior agent is, for the camera's follow and look-at targets.</summary>
    (Cam.Vec3, Cam.Quat)? LocateForCamera(object obj)
    {
        if (obj is SimObject so && (so.Destroyed || !so.Active)) return null;
        if (characterWorld?.Find(obj) is SimpleCharacterWorld.Body cb)
            return (new Cam.Vec3(cb.Position.X, cb.Position.Y, cb.Position.Z), Cam.Quat.LookRotation(new Cam.Vec3(cb.Forward.X, 0, cb.Forward.Z)));
        if (world != null && world.Bodies.FirstOrDefault(b => Equals(b.Object, obj)) is { } agent)
            return (new Cam.Vec3(agent.Position.X, agent.Position.Y, agent.Position.Z), Cam.Quat.LookRotation(new Cam.Vec3(agent.Forward.X, 0, agent.Forward.Z)));
        return null;
    }

    static Cam.Vec3 CamVec(JsonNode node, string where)
    {
        if (node is not JsonArray a || a.Count < 2 || a.Count > 3) throw new ToolError($"{where} must be [x, y, z].");
        return Cam.Vec3.FromVector(a.Select(x => x!.GetValue<double>()).ToArray());
    }

    static Cam.Blend CamBlend(JsonNode node, string where)
    {
        var o = node as JsonObject ?? throw new ToolError($"{where} must be {{\"curve\": ..., \"duration\": seconds}}.");
        string curve = o["curve"]?.GetValue<string>() ?? "ease-in-out";
        if (!Cam.Blend.TryParse(curve, out var c)) throw new ToolError($"{where}.curve must be cut, linear, ease-in-out, ease-in or ease-out, not '{curve}'.");
        return new Cam.Blend(o["duration"]?.GetValue<double>() ?? 0.6, c);
    }

    /// <summary>Camera shots (setup.shots) and the brain (setup.camera).</summary>
    /// <summary>Mounts (setup.mounts): each with a position, a heading in degrees and optional gait speeds.</summary>
    void ApplyMounts(JsonObject setup)
    {
        if (setup["mounts"] is null) return;
        if (mountsWorld == null) throw new ToolError("setup.mounts needs the mounts and character modules' nodes in the catalog.");
        foreach (var (name, node) in setup["mounts"] as JsonObject ?? throw new ToolError("setup.mounts must be an object of mounts."))
        {
            var o = node as JsonObject ?? throw new ToolError($"setup.mounts.{name} must be an object.");
            var settings = new Mt.MountSettings();
            var p = settings.Profile;
            double Num(string key, double fallback) => o[key] is JsonNode n ? n.GetValue<double>() : fallback;
            p.WalkSpeed = Num("walk", p.WalkSpeed);
            p.TrotSpeed = Num("trot", p.TrotSpeed);
            p.CanterSpeed = Num("canter", p.CanterSpeed);
            p.GallopSpeed = Num("gallop", p.GallopSpeed);
            p.StaminaMax = Num("breath", p.StaminaMax);
            p.JumpHeight = Num("jump_height", p.JumpHeight);
            settings.Reach = Num("reach", settings.Reach);
            if (o["callable"] is JsonNode c) settings.Callable = c.GetValue<bool>();
            var at = o["position"] is JsonNode pos ? Vec(pos, $"setup.mounts.{name}.position") : Vec3.Zero;
            mountsWorld.Add(Object(name), at, Num("heading", 0), settings);
        }
    }

    /// <summary>Freeflow fights (setup.freeflow): a fighter (one of setup.characters) and its enemies.</summary>
    void ApplyFreeflow(JsonObject setup)
    {
        if (setup["freeflow"] is null) return;
        if (freeflowWorld == null || characterWorld == null) throw new ToolError("setup.freeflow needs the freeflow and character modules' nodes in the catalog.");
        foreach (var (name, node) in setup["freeflow"] as JsonObject ?? throw new ToolError("setup.freeflow must be an object of fights."))
        {
            var o = node as JsonObject ?? throw new ToolError($"setup.freeflow.{name} must be an object.");
            var fighterName = o["fighter"]?.GetValue<string>() ?? throw new ToolError($"setup.freeflow.{name} needs fighter (a name from setup.characters).");
            var fighter = Object(fighterName);
            if (!characterWorld.Bodies.TryGetValue(fighter, out var body) || body.Settings == null)
                throw new ToolError($"setup.freeflow.{name}.fighter: '{fighterName}' must be one of setup.characters.");
            if (!freeflowWorld.IsFighter(fighter))
            {
                var fs = new Ff.FreeflowSettings();
                if (o["blow_damage"] is JsonNode bd) fs.BlowDamage = bd.GetValue<double>();
                if (o["strike_range"] is JsonNode sr) fs.MaxStrikeRange = sr.GetValue<double>();
                if (o["counter_range"] is JsonNode cr) fs.CounterRange = cr.GetValue<double>();
                if (o["takedown_combo"] is JsonNode tc) fs.TakedownCombo = tc.GetValue<int>();
                freeflowWorld.AddFighter(fighter, body.Position, fs);
            }
            var enemies = new List<object>();
            foreach (var (enemyName, en) in o["enemies"] as JsonObject ?? throw new ToolError($"setup.freeflow.{name} needs enemies."))
            {
                var e = en as JsonObject ?? new JsonObject();
                var es = new Ff.FreeflowEnemySettings();
                if (e["health"] is JsonNode h) es.Health = h.GetValue<double>();
                if (e["damage"] is JsonNode d) es.Damage = d.GetValue<double>();
                if (e["attack_reach"] is JsonNode ar) es.AttackReach = ar.GetValue<double>();
                var enemy = Object(enemyName);
                var at = e["position"] is JsonNode p ? Vec(p, $"setup.freeflow.{name}.enemies.{enemyName}.position") : Vec3.Zero;
                var eb = freeflowWorld.AddEnemy(enemy, at, es);
                var toFighter = (body.Position - at).Flat;
                eb.Forward = e["forward"] is JsonNode f ? Vec(f, $"setup.freeflow.{name}.enemies.{enemyName}.forward").Flat.Normalized
                    : toFighter.Length > 1e-6 ? toFighter.Normalized : Vec3.Forward;
                freeflowWorld.Face(enemy, eb.Forward);
                enemies.Add(enemy);
            }
            var fight = freeflowWorld.AddFight(Object(name), fighter, enemies.ToArray());
            var ts = fight.Settings;
            if (o["start_radius"] is JsonNode r) ts.StartRadius = r.GetValue<double>();
            if (o["first_delay"] is JsonNode fd) ts.FirstDelay = fd.GetValue<double>();
            if (o["min_delay"] is JsonNode mn) ts.MinDelay = mn.GetValue<double>();
            if (o["max_delay"] is JsonNode mx) ts.MaxDelay = mx.GetValue<double>();
        }
    }

    void ApplyShots(JsonObject setup)
    {
        if (setup["shots"] is null && setup["camera"] is null) return;
        if (cameraWorld == null) throw new ToolError("setup.shots and setup.camera need the camera module's nodes in the catalog.");
        var camera = Cam.CameraService.Of(host);
        if (setup["camera"] is JsonObject brain)
        {
            if (brain["brain"]?.GetValue<string>() is string b) cameraWorld.Brain = Object(b);
            if (brain["default_blend"] is JsonNode d) camera.DefaultBlend = CamBlend(d, "setup.camera.default_blend");
            if (brain["seed"] is JsonNode sd) camera.Seed = sd.GetValue<int>();
            if (brain["aspect"] is JsonNode asp) cameraWorld.Aspect = asp.GetValue<double>();
        }
        foreach (var (name, node) in setup["shots"] as JsonObject ?? new JsonObject())
        {
            string at = $"setup.shots.{name}";
            var o = node as JsonObject ?? throw new ToolError($"{at} must be an object.");
            string kindText = o["kind"]?.GetValue<string>() ?? "third-person";
            if (!Cam.ShotSettings.TryParse(kindText, out var kind))
                throw new ToolError($"{at}.kind must be third-person, first-person, follow, fixed, lock-on, track, group, anchor or animation, not '{kindText}'.");
            if (o["live"] is not null || o["priority"] is not null)
                throw new ToolError($"{at}: live and priority are gone (camera 0.2). Mark the first shot with \"main\": true; Events change shots with camera.shot.change@1 and camera.shot.revert@1.");
            var s = new Cam.ShotSettings { Kind = kind };
            double D(string key, double fallback) => o[key]?.GetValue<double>() ?? fallback;
            bool B(string key, bool fallback) => o[key]?.GetValue<bool>() ?? fallback;
            s.IsMain = B("main", false);
            if (o["follow"]?.GetValue<string>() is string f) s.Follow = Object(f);
            if (o["look_at"]?.GetValue<string>() is string l) s.LookAt = Object(l);
            foreach (var t in o["targets"] as JsonArray ?? new JsonArray()) s.Targets.Add(Object(t!.GetValue<string>()));
            foreach (var (p, i) in (o["path"] as JsonArray ?? new JsonArray()).Select((p, i) => (p, i))) s.Path.Add(CamVec(p!, $"{at}.path[{i}]"));
            s.Fov = D("fov", s.Fov);
            s.Dutch = D("dutch", s.Dutch);
            s.Distance = D("distance", s.Distance);
            s.Height = D("height", s.Height);
            s.Side = D("side", s.Side);
            s.LookHeight = D("look_height", s.LookHeight);
            s.EyeHeight = D("eye_height", s.EyeHeight);
            s.Damping = D("damping", s.Damping);
            s.AimDamping = D("aim_damping", s.AimDamping);
            s.Yaw = D("yaw", s.Yaw);
            s.Pitch = D("pitch", s.Pitch);
            s.MinPitch = D("min_pitch", s.MinPitch);
            s.MaxPitch = D("max_pitch", s.MaxPitch);
            if (o["max_yaw"] is JsonNode my) s.MaxYaw = my.GetValue<double>();
            s.SensitivityX = D("sensitivity_x", s.SensitivityX);
            s.SensitivityY = D("sensitivity_y", s.SensitivityY);
            s.MatchView = B("match_view", s.MatchView);
            s.AutoAlign = B("auto_align", s.AutoAlign);
            s.AlignDelay = D("align_delay", s.AlignDelay);
            s.AlignSmooth = D("align_smooth", s.AlignSmooth);
            s.ZoomLevel = D("zoom_level", s.ZoomLevel);
            s.MinDistance = D("min_distance", s.MinDistance);
            s.ZoomSmooth = D("zoom_smooth", s.ZoomSmooth);
            s.ZoomSensitivity = D("zoom_sensitivity", s.ZoomSensitivity);
            s.UseZoomInput = B("zoom_input", s.UseZoomInput);
            s.BobAmount = D("bob_amount", s.BobAmount);
            s.BobFrequency = D("bob_frequency", s.BobFrequency);
            s.LeanAngle = D("lean_angle", s.LeanAngle);
            s.NoiseAngle = D("noise_angle", s.NoiseAngle);
            s.NoiseFrequency = D("noise_frequency", s.NoiseFrequency);
            s.Margin = D("margin", s.Margin);
            s.Duration = D("duration", s.Duration);
            if (o["path_curve"]?.GetValue<string>() is string pc)
            {
                if (!Cam.Blend.TryParse(pc, out var curve)) throw new ToolError($"{at}.path_curve must be linear, ease-in-out, ease-in or ease-out, not '{pc}'.");
                s.PathCurve = curve;
            }
            s.Loop = B("loop", s.Loop);
            s.UseInput = o["input"]?.GetValue<bool>() ?? s.UseInput;
            s.AvoidWalls = o["avoid_walls"]?.GetValue<bool>() ?? s.AvoidWalls;
            if (o["bounds"] is JsonNode bn)
            {
                if (bn is not JsonArray six || six.Count != 6) throw new ToolError($"{at}.bounds must be [minX, minY, minZ, maxX, maxY, maxZ].");
                var v = six.Select(x => x!.GetValue<double>()).ToArray();
                s.Bounds = (new Cam.Vec3(v[0], v[1], v[2]), new Cam.Vec3(v[3], v[4], v[5]));
            }
            if (o["blend_in"] is JsonNode bi) s.BlendIn = CamBlend(bi, $"{at}.blend_in");
            var position = o["position"] is JsonNode pos ? CamVec(pos, $"{at}.position") : Cam.Vec3.Zero;
            var forward = o["forward"] is JsonNode fw ? CamVec(fw, $"{at}.forward") : Cam.Vec3.Forward;
            cameraWorld.AddShot(Object(name), s, position, Cam.Quat.LookRotation(forward));
        }
        foreach (var obj in cameraWorld.Shots) camera.Shot(obj);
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
        if (modules.Contains("character") && host.TryGetService<CharacterService>(out var characters) && characterWorld != null)
        {
            var list = new JsonObject();
            foreach (var c in characters.Characters)
            {
                characterWorld.TryGetPosition(c.Object, out var at);
                var o = new JsonObject
                {
                    ["position"] = new JsonArray(Round(at.X), Round(at.Y), Round(at.Z)),
                    ["grounded"] = c.Grounded,
                    ["speed"] = Round(c.HorizontalSpeed),
                };
                if (c.Crouching) o["crouching"] = true;
                if (!c.Player) o["player"] = false;
                if (c.Walk != null) o["walking"] = true;
                if (locomotionWorld != null && Loco.LocomotionService.Of(host).TryGet(c.Object, out var lm))
                {
                    o["gait"] = Loco.LocomotionService.GaitName(lm.Model.Gait);
                    o["facing"] = Loco.LocomotionService.RotationName(lm.Model.RotationMode);
                    if (lm.OverlayName.Length > 0) o["overlay"] = lm.OverlayName;
                }
                if (interactionWorld != null && Inter.InteractionService.Of(host).TryGet(c.Object, out var who))
                {
                    if (who.Focus != null) o["focus"] = host.NameOf(who.Focus.Object);
                    if (who.Current != null) o["interacting"] = Inter.Interactive.Name(who.Current.Item.Kind) + " " + host.NameOf(who.Current.Item.Object);
                    if (who.Carrying != null) o["carrying"] = host.NameOf(who.Carrying.Object);
                    if (who.Hidden) o["hidden"] = true;
                }
                if (traversalWorld != null && TraversalService.Of(host).ParkourOf(c.Object) is ParkourRun pr) o["parkour"] = pr.Name;
                if (ragdollWorld != null && Rag.RagdollService.Of(host).Get(c.Object) is Rag.RagdollBody rbody && (rbody.Mode != Rag.RagdollMode.Off || rbody.GettingUp > 0))
                    o["ragdoll"] = rbody.GettingUp > 0 ? "getting up" : Rag.RagdollStateMachine.Name(rbody.Mode);
                if (traversalWorld != null && TraversalService.Of(host).HoldOf(c.Object) is Hold hold) o["holding"] = Traversable.Name(hold.On.Kind) + " " + host.NameOf(hold.On.Object);
                list[host.NameOf(c.Object)] = o;
            }
            state["characters"] = list;
        }
        if (modules.Contains("camera") && host.TryGetService<Cam.CameraService>(out var camera))
        {
            var o = new JsonObject { ["shot"] = camera.Current != null ? host.NameOf(camera.Current.Object) : null };
            if (camera.HasPose)
            {
                var pose = camera.Final;
                var f = pose.Rotation.Forward;
                o["position"] = new JsonArray(Round(pose.Position.X), Round(pose.Position.Y), Round(pose.Position.Z));
                o["forward"] = new JsonArray(Round(f.X), Round(f.Y), Round(f.Z));
                o["fov"] = Round(pose.Fov);
            }
            if (camera.IsBlending) o["blending"] = true;
            if (camera.Trauma > 0) o["trauma"] = Round(camera.Trauma);
            o["history"] = new JsonArray(camera.History.Select(x => (JsonNode)JsonValue.Create(host.NameOf(x.Object))!).ToArray());
            state["camera"] = o;
            state["camera_changes"] = cameraChanges;
        }
        if (modules.Contains("stats") && host.TryGetService<StatsService>(out var stats))
        {
            var list = new JsonObject();
            foreach (var block in stats.Blocks)
            {
                var o = new JsonObject();
                foreach (var a in block.Attributes) o[a.Id] = Round(a.Current);
                foreach (var s in block.Stats) if (s.Modifiers.Count > 0 || !block.Attributes.Any(a => a.Max == s.Id)) o[s.Id] = Round(s.Value);
                if (block.Effects.Count > 0) o["effects"] = new JsonArray(block.Effects.Select(e => (JsonNode)JsonValue.Create(e.Id)!).ToArray());
                list[host.NameOf(block.Object)] = o;
            }
            state["stats"] = list;
        }
        if (modules.Contains("shooter") && host.TryGetService<ShooterService>(out var shooter))
        {
            var list = new JsonObject();
            foreach (var g in shooter.Guns)
            {
                var o = new JsonObject { ["ammo"] = g.Ammo, ["reserve"] = g.Reserve, ["shots"] = g.ShotsFired };
                if (g.Reloading) o["reloading"] = true;
                list[host.NameOf(g.Object)] = o;
            }
            state["guns"] = list;
        }
        if (modules.Contains("melee") && host.TryGetService<MeleeService>(out var melee))
        {
            var list = new JsonObject();
            foreach (var f in melee.Fighters)
            {
                var o = new JsonObject { ["phase"] = f.Phase.ToString().ToLowerInvariant(), ["attacks"] = f.Swings };
                if (f.Attacking) { o["attack"] = f.Current?.Name; o["combo"] = f.Combo; }
                if (f.Counter) o["counter"] = true;
                if (f.Blocking) o["blocking"] = true;
                if (f.CurrentWeapon != null) { o["weapon"] = f.WeaponName; o["drawn"] = f.Drawn; }
                if (f.CounterReady) o["can_counter"] = true;
                if (f.Slowed) o["slowed"] = f.TimeScale;
                list[host.NameOf(f.Object)] = o;
            }
            state["fighters"] = list;
        }
        if (freeflowWorld != null && host.TryGetService<Ff.FreeflowService>(out var freeflow))
        {
            var list = new JsonObject();
            foreach (var fight in freeflow.Fights)
            {
                var o = new JsonObject { ["phase"] = Ff.FreeflowService.PhaseName(fight.Phase), ["left"] = fight.AliveCount };
                if (fight.Fighter is Ff.FreeflowFighter f)
                    o["fighter"] = new JsonObject
                    {
                        ["name"] = host.NameOf(f.Object), ["phase"] = Ff.FreeflowService.PhaseName(f.Phase), ["combo"] = f.Combo, ["best_combo"] = f.BestCombo,
                        ["takedown_ready"] = f.TakedownReady ? true : null, ["hits_taken"] = f.HitsTaken,
                    };
                var es = new JsonObject();
                foreach (var e in fight.Enemies)
                {
                    var eo = new JsonObject { ["phase"] = Ff.FreeflowService.PhaseName(e.Phase) };
                    if (e.Daze.IsDazed) eo["dazed"] = true;
                    if (!(statsWorld != null && StatsService.Of(host).TryGetBlock(e.Object, out _))) eo["health"] = Round(e.OwnHealth);
                    es[host.NameOf(e.Object)] = eo;
                }
                o["enemies"] = es;
                list[host.NameOf(fight.Object)] = o;
            }
            state["freeflow"] = list;
            state["freeflow_blows"] = freeflowLog;
        }
        if (mountsWorld != null && host.TryGetService<Mt.MountsService>(out var mounts))
        {
            var list = new JsonObject();
            var all = new List<object>();
            mountsWorld.Mounts(all);
            foreach (var obj in all)
            {
                if (!mounts.TryGetMount(obj, out var m) || m == null) continue;
                var body = mountsWorld.Bodies[obj];
                var o = new JsonObject
                {
                    ["position"] = new JsonArray(Round(body.Position.X), Round(body.Position.Y), Round(body.Position.Z)),
                    ["heading"] = Round(body.Heading), ["gait"] = Mt.MountsService.GaitName(m.Model.Gait), ["speed"] = Round(m.Model.Speed),
                    ["breath"] = Round(m.Model.StaminaShare),
                };
                if (m.Rider != null) { o["rider"] = host.NameOf(m.Rider); o["phase"] = Mt.MountsService.PhaseName(m.Phase); }
                if (m.IsCalled) o["called"] = true;
                if (m.Model.Exhausted) o["exhausted"] = true;
                if (m.Model.Airborne) o["airborne"] = true;
                list[host.NameOf(obj)] = o;
            }
            state["mounts"] = list;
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
        else if (step["look"] is JsonNode lookNode)
        {
            if (cameraWorld == null) throw new ToolError($"steps[{index}]: look needs the camera module's nodes in the catalog.");
            if (lookNode is not JsonArray two || two.Count < 2 || two.Count > 3) throw new ToolError($"steps[{index}].look must be [degrees right, degrees up] or [right, up, zoom notches in].");
            cameraWorld.Look = new Cam.LookInput(two[0]!.GetValue<double>(), two[1]!.GetValue<double>(), two.Count == 3 ? two[2]!.GetValue<double>() : 0);
            Tick(dt, ref ticks);
        }
        else if (Str("choose") is string choose)
        {
            if (!modules.Contains("dialogue")) throw new ToolError($"steps[{index}]: choose needs the dialogue module's nodes in the catalog.");
            DialogueService.Of(host).Script(choose);
        }
        else if (Str("place") is string place)
        {
            if (world == null && characterWorld == null && meleeWorld == null) throw new ToolError($"steps[{index}]: place needs the behavior, character or melee module's nodes in the catalog.");
            var obj = Object(place);
            if (world != null)
            {
                var body = world[obj];
                if (step["at"] is JsonNode at) body.Position = Point(at, $"steps[{index}].at");
                if (step["forward"] is JsonNode f) body.Forward = Point(f, $"steps[{index}].forward").Flat.Normalized;
            }
            if (characterWorld?.Find(obj) is SimpleCharacterWorld.Body cb)
            {
                var to = step["at"] is JsonNode at ? Vec(at, $"steps[{index}].at") : cb.Position;
                var forward = step["forward"] is JsonNode f ? Vec(f, $"steps[{index}].forward") : cb.Forward;
                if (cb.Settings != null) CharacterService.Of(host).Teleport(obj, to, forward);
                else { cb.Position = to; cb.Forward = forward.Flat.Normalized; }
            }
            if (meleeWorld != null && meleeWorld.Bodies.TryGetValue(obj, out var mb))
            {
                if (step["at"] is JsonNode at) { var v = Vec(at, $"steps[{index}].at"); mb.Position = new MeleeVec(v.X, v.Y, v.Z); }
                if (step["forward"] is JsonNode f) { var v = Vec(f, $"steps[{index}].forward"); mb.Forward = new MeleeVec(v.X, 0, v.Z).Normalized; }
            }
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
        else throw new ToolError($"steps[{index}]: unknown step. Use wait, ticks, command, fire, set, press, release, hold, look, choose, place, block, unblock, enable or disable.");
    }

    void Tick(double dt, ref int ticks)
    {
        if (++ticks > MaxTicks) throw new ToolError($"The simulation is limited to {MaxTicks} ticks. Use a larger dt or shorter waits.");
        if (characterWorld != null)
        {
            var input = HeldInput();
            foreach (var body in characterWorld.Bodies.Values) body.Input = input;
        }
        if (cameraWorld != null)
        {
            cameraWorld.Walls.Clear();
            if (characterWorld != null)
                foreach (var b in characterWorld.Boxes)
                    cameraWorld.Walls.Add((new Cam.Vec3(b.Min.X, b.Min.Y, b.Min.Z), new Cam.Vec3(b.Max.X, b.Max.Y, b.Max.Z)));
        }
        if (shooterWorld != null)
        {
            var guns = new GunInput(IsHeld("<Mouse>/leftButton") || IsHeld("<Gamepad>/rightTrigger"), IsHeld("<Keyboard>/r"));
            foreach (var g in shooterWorld.Guns.Values) g.Input = guns;
        }
        if (mountsWorld != null)
        {
            // E gets on and off, U whistles: once per press, like the Strand Rider's buttons.
            bool mount = IsHeld("<Keyboard>/e|<Gamepad>/buttonNorth"), whistle = IsHeld("<Keyboard>/u|<Gamepad>/dpad/up");
            var riderButtons = new Mt.RiderButtons(mount && !mountHeld, whistle && !whistleHeld);
            mountHeld = mount;
            whistleHeld = whistle;
            mountsWorld.Buttons = _ => riderButtons;
        }
        if (meleeWorld != null)
        {
            var buttons = new MeleeInput(IsHeld("<Mouse>/leftButton") || IsHeld("<Gamepad>/buttonWest"), IsHeld("<Mouse>/rightButton") || IsHeld("<Gamepad>/leftShoulder"),
                IsHeld("<Keyboard>/x") || IsHeld("<Gamepad>/dpad/up"), IsHeld("<Keyboard>/q") || IsHeld("<Gamepad>/dpad/right"));
            var agents = world?.Bodies.ToDictionary(x => x.Object);
            foreach (var (obj, b) in meleeWorld.Bodies)
            {
                b.Input = buttons;
                // Fighters that are characters or Behavior agents stand where those modules moved them (the middle is up from the feet).
                if (characterWorld?.Find(obj) is SimpleCharacterWorld.Body cb && cb.Settings != null)
                {
                    b.Position = new MeleeVec(cb.Position.X, cb.Position.Y + 0.9, cb.Position.Z);
                    b.Forward = new MeleeVec(cb.Forward.X, 0, cb.Forward.Z);
                }
                else if (agents != null && agents.TryGetValue(obj, out var agent))
                {
                    b.Position = new MeleeVec(agent.Position.X, agent.Position.Y + agent.Height / 2, agent.Position.Z);
                    b.Forward = new MeleeVec(agent.Forward.X, 0, agent.Forward.Z);
                }
            }
        }
        host.Tick(dt);
        if (cameraWorld != null) cameraWorld.Look = Cam.LookInput.None;
        if (characterWorld != null && world != null)
        {
            // Behavior senses see characters where the character module moved them.
            foreach (var (obj, body) in characterWorld.Bodies)
                if (body.Settings != null && obj is SimObject so)
                {
                    world[so].Position = new Point3(body.Position.X, body.Position.Y, body.Position.Z);
                    world[so].Forward = new Point3(body.Forward.X, body.Forward.Y, body.Forward.Z);
                }
        }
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
            characterWorld?.Add(obj, Vec3.Zero);
        }
        return obj;
    }

    void SetActive(SimObject obj, bool active)
    {
        obj.Active = active;
        if (world != null) world[obj].Present = active;
        if (characterWorld?.Find(obj) is SimpleCharacterWorld.Body cb) cb.Present = active;
        if (statsWorld != null) { if (active) statsWorld.Absent.Remove(obj); else statsWorld.Absent.Add(obj); }
        if (shooterWorld != null && shooterWorld.Targets.TryGetValue(obj, out var target)) target.Present = active;
        if (shooterWorld != null && shooterWorld.Guns.TryGetValue(obj, out var gun)) gun.Present = active;
        if (meleeWorld != null && meleeWorld.Bodies.TryGetValue(obj, out var fighter)) fighter.Present = active;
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
        if (characterWorld?.Find(obj) is SimpleCharacterWorld.Body cb) cb.Destroyed = true;
        statsWorld?.Destroyed.Add(obj);
        if (shooterWorld != null && shooterWorld.Targets.TryGetValue(obj, out var target)) target.Present = false;
        if (shooterWorld != null && shooterWorld.Guns.TryGetValue(obj, out var gun)) gun.Present = false;
        if (meleeWorld != null && meleeWorld.Bodies.TryGetValue(obj, out var fighter)) fighter.Present = false;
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
            case "unity.random.chance@1" or "godot.random.chance@1" or "stage.random.chance@1" or "unreal.random.chance@1": return random.NextDouble() * 100 < ctx.Number("percent");
            case "unity.gameobject.is-active@1" or "godot.node.is-active@1" or "stage.object.is-active@1" or "unreal.actor.is-active@1": return ObjectOf(ctx, "target") is SimObject a && a.Active;
            case "unity.gameobject.has-tag@1": return ObjectOf(ctx, "target") is SimObject t && t.Tag == ctx.Text("tag");
            case "godot.node.in-group@1": return ObjectOf(ctx, "target") is SimObject g && g.Tag == ctx.Text("group");
            case "stage.object.has-tag@1" or "unreal.actor.has-tag@1": return ObjectOf(ctx, "target") is SimObject st && string.Equals(st.Tag, ctx.Text("tag"), StringComparison.OrdinalIgnoreCase);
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
            case "unity.math.vector@1" or "godot.math.vector@1" or "stage.math.vector@1" or "unreal.math.vector@1": return Value.FromVector(ctx.Number("x"), ctx.Number("y"), ctx.Number("z"));
            case "unity.random.number@1" or "godot.random.number@1" or "stage.random.number@1" or "unreal.random.number@1":
            {
                double min = ctx.Number("min"), max = ctx.Number("max");
                if (ctx.Bool("whole")) return Value.FromNumber(random.Next((int)Math.Ceiling(min), (int)Math.Floor(max) + 1));
                return Value.FromNumber(min + random.NextDouble() * (max - min));
            }
            case "unity.gameobject.name@1" or "godot.node.name@1" or "stage.object.name@1" or "unreal.actor.name@1": return Value.FromText(ObjectOf(ctx, "target")?.Name ?? "");
            case "unity.transform.position@1" or "godot.node.position@1" or "stage.object.position@1" or "unreal.actor.location@1" when characterWorld != null && ObjectOf(ctx, "target") is SimObject c && characterWorld.Find(c) is { } cb:
                return cb.Position.ToValue();
            case "unity.transform.position@1" or "godot.node.position@1" or "stage.object.position@1" or "unreal.actor.location@1" when world != null && ObjectOf(ctx, "target") is SimObject placed:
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
            case "unity.event.send-command@1" or "godot.event.send-command@1" or "stage.event.send-command@1" or "unreal.event.send-command@1":
            {
                var target = ObjectOf(ctx, "target");
                string command = ctx.Text("command");
                bool children = ctx.Bool("children");
                if (target == null) return 0;
                foreach (var ev in host.Events.Where(e => e.Owner is SimObject o && (o == target || children && o.IsInside(target))).ToArray())
                    ev.SendCommand(command, ctx.Event.Owner, null);
                return 0;
            }
            case "unity.gameobject.set-active@1" or "godot.node.set-active@1" or "stage.object.set-active@1" or "unreal.actor.set-active@1":
                if (ObjectOf(ctx, "target") is SimObject o) SetActive(o, ctx.Bool("active"));
                return 0;
            case "unity.gameobject.destroy@1" or "godot.node.free@1" or "stage.object.destroy@1" or "unreal.actor.destroy@1":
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
