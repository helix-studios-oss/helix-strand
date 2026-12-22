using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Xunit;

namespace Strand.Mcp.Tests;

public class McpTests
{
    static readonly Knowledge K = new(new ServerOptions { Root = Path.GetTempPath() });
    static readonly StrandTools Tools = new(K);

    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "spec"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("repo root");
    }

    static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement.Clone();

    static JsonObject Result(CallToolResult r)
    {
        Assert.False(r.IsError, Text(r));
        return JsonNode.Parse(Text(r))!.AsObject();
    }

    static string Text(CallToolResult r) => ((TextContentBlock)r.Content[0]).Text;

    [Fact]
    public void UnityProjectCatalogAndGuidesAreUsed()
    {
        // A fake project: the Editor's exported catalog plus a module guide in Packages.
        string project = Path.Combine(Path.GetTempPath(), "strand-mcp-project-" + Guid.NewGuid().ToString("N"));
        try
        {
            var catalog = JsonNode.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "engines/unity/catalog/unity.catalog.json")))!.AsObject();
            catalog["nodes"]!.AsArray().Add(JsonNode.Parse("""
                {"id":"lights.light.switch@1","kind":"instruction","title":"Switch light","summary":"Switch {target} light {on}",
                 "params":[{"name":"target","type":"object","required":false,"default":null},{"name":"on","type":"bool","required":false,"default":true}]}
                """));
            Directory.CreateDirectory(Path.Combine(project, "Library", "Strand"));
            File.WriteAllText(Path.Combine(project, "Library", "Strand", "catalog.json"), catalog.ToJsonString());
            string guideDir = Path.Combine(project, "Packages", "com.example.lights");
            Directory.CreateDirectory(guideDir);
            File.Copy(Path.Combine(RepoRoot(), "modules/example-lights/unity/strand-guide.json"), Path.Combine(guideDir, "strand-guide.json"));

            var options = ServerOptions.Parse(["--unity-project", project]);
            Assert.Equal(Path.GetFullPath(project), options.Root);
            var tools = new StrandTools(new Knowledge(options));
            var found = Result(tools.CatalogSearch("switch light"));
            Assert.Contains("lights.light.switch@1", found.ToJsonString());
            var described = Result(tools.CatalogDescribe("lights.light.switch@1"));
            Assert.Contains("Lamps, alarms", described.ToJsonString());
            var valid = Result(tools.EventValidate(Json("""
                {"format":"strand.event/0","id":"lamp","name":"Lamp","triggers":[{"type":"core.lifecycle.on-start@1"}],
                 "instructions":[{"type":"lights.light.switch@1","params":{"on":false}}]}
                """)));
            Assert.True(valid["valid"]!.GetValue<bool>(), valid.ToJsonString());

            // Unity rewrites the file after a script reload: the server picks up the new node.
            Assert.DoesNotContain("lights.light.flicker@1", Result(tools.CatalogSearch("flicker")).ToJsonString());
            catalog["nodes"]!.AsArray().Add(JsonNode.Parse("""{"id":"lights.light.flicker@1","kind":"instruction","title":"Flicker","params":[]}"""));
            string file = Path.Combine(project, "Library", "Strand", "catalog.json");
            File.WriteAllText(file, catalog.ToJsonString());
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(1));
            Assert.Contains("lights.light.flicker@1", Result(tools.CatalogSearch("flicker")).ToJsonString());
            Assert.True(Result(tools.EventValidate(Json("""
                {"format":"strand.event/0","id":"f","name":"F","triggers":[],"instructions":[{"type":"lights.light.flicker@1"}]}
                """)))["valid"]!.GetValue<bool>());
        }
        finally { Directory.Delete(project, true); }
    }

    [Fact]
    public void OptionsAreChecked()
    {
        Assert.Throws<ArgumentException>(() => ServerOptions.Parse(["--rot", "x"]));
        Assert.Throws<ArgumentException>(() => ServerOptions.Parse(["--catalog", "nofile"]));
        Assert.Equal(Path.GetFullPath("a"), ServerOptions.Parse(["--unity-project", "b", "--root", "a"]).Root);
    }

    const string Door = """
        {"format":"strand.event/0","id":"open-door","name":"Open the door",
         "triggers":[{"type":"input.button.on-press@1","params":{"binding":"<Keyboard>/space"}}],
         "instructions":[
           {"type":"core.control.if@1","params":{
             "conditions":[{"type":"core.logic.is-true@1","params":{"value":{"signal":"core.variables.get@1","params":{"name":"hasKey"}}}}],
             "then":[{"type":"tween.transform.move-by@1","params":{"offset":[0,3,0],"duration":1}},
                     {"type":"core.debug.log@1","params":{"text":"Door open"}}]}},
           {"type":"core.control.else@1","params":{"then":[{"type":"unity.ui.show-message@1","params":{"text":"Locked"}}]}}]}
        """;

    const string Key = """
        {"format":"strand.event/0","id":"key","name":"Pick up key",
         "triggers":[{"type":"input.button.on-press@1","params":{"binding":"<Keyboard>/k"}}],
         "instructions":[{"type":"core.variables.set@1","params":{"name":"hasKey","value":true}},
                         {"type":"unity.gameobject.set-active@1","params":{"active":false}}]}
        """;

    [Fact]
    public void UnitySnapshotHasEveryNodeOfTheGuide()
    {
        var unity = K.Engine("unity");
        Assert.True(unity.Nodes.Count >= 86);
        foreach (var id in K.Guide("en").Nodes.Keys) Assert.True(unity.ById.ContainsKey(id), id + " has a guide page but is not in the Unity catalog");
        foreach (var id in K.Engine("core").ById.Keys) Assert.True(unity.ById.ContainsKey(id), id + " is a core node missing from Unity");
    }

    [Fact]
    public void SpanishGuideFallsBackToEnglish()
    {
        var es = K.Guide("es");
        Assert.Equal(K.Guide("en").Nodes.Count, es.Nodes.Count);
        Assert.Equal("es", es.Language);
    }

    [Fact]
    public void SearchFindsSoundNodes()
    {
        var r = Result(Tools.CatalogSearch("play sound"));
        Assert.Equal("audio.sound.play@1", r["nodes"]![0]!["id"]!.GetValue<string>());
        var hidden = Result(Tools.CatalogSearch("move by", module: "unity"));
        Assert.DoesNotContain(hidden["nodes"]!.AsArray(), n => n!["id"]!.GetValue<string>() == "unity.transform.move-by@1");
    }

    [Theory]
    [InlineData("key pressed", "input.button.on-press@1")]
    [InlineData("rotate lid", "tween.transform.rotate-by@1")]
    [InlineData("show message", "unity.ui.show-message@1")]
    [InlineData("player enters trigger zone", "unity.physics.on-trigger-enter@1")]
    [InlineData("delete object", "unity.gameobject.destroy@1")]
    public void SearchUnderstandsEverydayWords(string query, string first)
    {
        var r = Result(Tools.CatalogSearch(query, limit: 3));
        Assert.Equal(first, r["nodes"]![0]!["id"]!.GetValue<string>());
    }

    // Built through the MCP tools only (search, describe, validate, simulate, write), as an agent would.
    const string Chest = """
        {"format":"strand.event/0","id":"chest-open","name":"Open the chest","triggers":[{"type":"input.button.on-press@1","params":{"binding":"<Keyboard>/e"}}],"instructions":[{"type":"core.control.exit@1","params":{"conditions":[{"type":"core.logic.is-true@1","negate":true,"params":{"value":{"signal":"core.variables.get@1","params":{"name":"near","scope":"local"}}}}]}},{"type":"core.control.exit@1","params":{"conditions":[{"type":"core.logic.is-true@1","params":{"value":{"signal":"core.variables.get@1","params":{"name":"opened","scope":"local"}}}}]}},{"type":"core.control.if@1","params":{"conditions":[{"type":"core.compare.number@1","params":{"a":{"signal":"core.variables.get@1","params":{"name":"keys"}},"op":"ge","b":1}}],"then":[{"type":"core.variables.set@1","params":{"scope":"local","name":"opened","value":true}},{"type":"core.variables.set@1","params":{"name":"keys","value":{"signal":"core.math.subtract@1","params":{"a":{"signal":"core.variables.get@1","params":{"name":"keys"}},"b":1}}}},{"type":"core.variables.set@1","params":{"name":"gold","value":{"signal":"core.math.add@1","params":{"a":{"signal":"core.variables.get@1","params":{"name":"gold"}},"b":50}}}},{"type":"tween.transform.rotate-by@1","params":{"angles":[-100,0,0],"duration":0.5}},{"type":"core.debug.log@1","params":{"text":"Chest opened"}}]}},{"type":"core.control.else@1","params":{"then":[{"type":"unity.ui.show-message@1","params":{"text":"You need a key"}}]}}]}
        """;

    [Fact]
    public void ChestOpensOnceWithAKey()
    {
        JsonObject Local(string name, bool value) => new()
        {
            ["format"] = "strand.event/0", ["id"] = name, ["name"] = name,
            ["triggers"] = new JsonArray(new JsonObject { ["type"] = $"unity.physics.on-trigger-{name}@1", ["params"] = new JsonObject { ["tag"] = "Player" } }),
            ["instructions"] = new JsonArray(new JsonObject
            {
                ["type"] = "core.variables.set@1",
                ["params"] = new JsonObject { ["scope"] = "local", ["name"] = "near", ["value"] = value },
            }),
        };
        string Events() => new JsonArray(
            new JsonObject { ["object"] = "Chest", ["document"] = Local("enter", true), ["locals"] = new JsonObject { ["near"] = false, ["opened"] = false } },
            new JsonObject { ["object"] = "Chest", ["document"] = Local("exit", false) },
            new JsonObject { ["object"] = "Chest", ["document"] = JsonNode.Parse(Chest) }).ToJsonString();
        const string Press = """{"press":"<Keyboard>/e"},{"release":"<Keyboard>/e"},{"wait":1}""";
        string steps = "[" + Press + """,{"fire":"unity.physics.on-trigger-enter@1","object":"Chest","with":{"tag":"Player"},"target":"Player"},""" + Press + "," + Press + "]";

        var withKeys = Result(Tools.EventSimulate(events: Json(Events()), steps: Json(steps), globals: Json("""{"keys":2,"gold":0}""")));
        Assert.Equal(50, withKeys["variables"]!["global"]!["gold"]!.GetValue<int>());
        Assert.Equal(1, withKeys["variables"]!["global"]!["keys"]!.GetValue<int>());
        Assert.Single(withKeys["engine_calls"]!.AsArray());

        var noKey = Result(Tools.EventSimulate(events: Json(Events()), steps: Json(steps), globals: Json("""{"keys":0,"gold":0}""")));
        Assert.Equal(0, noKey["variables"]!["global"]!["gold"]!.GetValue<int>());
        Assert.Equal(2, noKey["engine_calls"]!.AsArray().Count(c => c!["node"]!.GetValue<string>() == "unity.ui.show-message@1"));
    }

    [Fact]
    public void TraceReadExplainsWhatRan()
    {
        // Recorded by the Unity Debugger's recorder (StrandDebugger) for a door with no key.
        string root = Path.Combine(Path.GetTempPath(), "strand-trace-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            File.Copy(Path.Combine(RepoRoot(), "tools/mcp/Strand.Mcp.Tests/Data/door.trace.json"), Path.Combine(root, "door.trace.json"));
            var tools = new StrandTools(new Knowledge(new ServerOptions { Root = root }));
            var all = Result(tools.TraceRead("door.trace.json"));
            var lines = all["entries"]!.AsArray().Select(e => e!["what"]!.GetValue<string>()).ToList();
            Assert.Contains("condition (keys) ≥ 1 was false", lines);
            Assert.Contains("false: 1. If (keys) ≥ 1", lines);
            Assert.Contains(lines, l => l.StartsWith("Run 1 FAILED at 3. Set tries", StringComparison.Ordinal) && l.Contains("Undefined variable"));

            var errors = Result(tools.TraceRead("door.trace.json", errors_only: true));
            Assert.Equal(2, errors["matching_entries"]!.GetValue<int>()); // the warning log and the failed run
            Assert.True(tools.TraceRead("").IsError); // no Unity project given
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void DescribeIncludesGuideAndEngines()
    {
        var r = Result(Tools.CatalogDescribe("core.control.wait-seconds@1"));
        Assert.Contains("core", r["engines"]!.AsArray().Select(x => x!.GetValue<string>()));
        Assert.NotNull(r["guide"]?["examples"]);
        var missing = Tools.CatalogDescribe("core.control.wait-secs@1");
        Assert.True(missing.IsError);
        Assert.Contains("core.control.wait-seconds@1", Text(missing));
    }

    [Fact]
    public void ValidatePreviewsAndExplainsSignals()
    {
        var ok = Result(Tools.EventValidate(Json(Door)));
        Assert.True(ok["valid"]!.GetValue<bool>());
        Assert.Contains("If (hasKey) is true", ok["preview"]!.GetValue<string>());
        Assert.Contains("Show message Locked", ok["preview"]!.GetValue<string>());

        var wrong = Result(Tools.EventValidate(Json(Door.Replace("{\"signal\":\"core.variables.get@1\"", "{\"type\":\"core.variables.get@1\""))));
        Assert.False(wrong["valid"]!.GetValue<bool>());
        Assert.Contains(wrong["advice"]!.AsArray(), a => a!.GetValue<string>().Contains("is a Signal"));

        var unknown = Result(Tools.EventValidate(Json(Door.Replace("tween.transform.move-by@1", "tween.transform.slide@1"))));
        Assert.Contains(unknown["problems"]!.AsArray(), p => p!["code"]!.GetValue<string>() == "unknown-node");

        var core = Result(Tools.EventValidate(Json(Door), engine: "core"));
        Assert.False(core["valid"]!.GetValue<bool>());
    }

    [Fact]
    public void DocumentsCanBeGivenAsText()
    {
        var r = Result(Tools.EventValidate(Json(JsonSerializer.Serialize(Door))));
        Assert.True(r["valid"]!.GetValue<bool>());
    }

    [Fact]
    public void SimulatesTheDoorAndTheKey()
    {
        var events = $$"""[{"object":"Door","document":{{Door}}},{"object":"Key","document":{{Key}}}]""";
        var steps = """[{"press":"<Keyboard>/space"},{"release":"<Keyboard>/space"},{"wait":0.5},{"press":"<Keyboard>/k"},{"wait":0.1},{"press":"<Keyboard>/space"},{"wait":1.5}]""";
        var r = Result(Tools.EventSimulate(events: Json(events), steps: Json(steps), globals: Json("""{"hasKey":false}""")));
        Assert.True(r["ok"]!.GetValue<bool>());
        Assert.True(r["variables"]!["global"]!["hasKey"]!.GetValue<bool>());
        var calls = r["engine_calls"]!.AsArray().Select(c => c!["node"]!.GetValue<string>()).ToList();
        Assert.Equal(new[] { "unity.ui.show-message@1", "unity.gameobject.set-active@1", "tween.transform.move-by@1" }, calls);
        var log = r["log"]!.AsArray().Single()!;
        Assert.Equal("Door open", log["text"]!.GetValue<string>());
        Assert.Equal(1.6, log["t"]!.GetValue<double>(), 3);   // pressed at 0.6, the tween waits 1 s
        Assert.Equal(1, r["runs"]!["canceled"]!.GetValue<int>()); // the key hides itself, which stops its own run
    }

    [Fact]
    public void GodotEngineValidatesAndSimulatesGodotNodes()
    {
        var overview = Result(Tools.CatalogOverview("godot"));
        Assert.Contains(overview["engines"]!.AsArray(), e => e!["engine"]!.GetValue<string>() == "godot");
        Assert.True(K.Engine("godot").ById.ContainsKey("godot.physics.on-enter@1"));
        Assert.True(K.Engine("godot").ById.ContainsKey("tween.transform.move-by@1"));

        var gate = """
            {"format":"strand.event/0","id":"gate","name":"Gate",
             "triggers":[{"type":"godot.physics.on-enter@1","params":{"group":"player"}}],
             "instructions":[{"type":"core.control.if@1","params":{
                 "conditions":[{"type":"godot.node.in-group@1","params":{"target":{"object":"target"},"group":"player"}}],
                 "then":[{"type":"godot.event.send-command@1","params":{"target":{"object":"#0"},"command":"open"}},
                         {"type":"godot.node.set-active@1","params":{"active":false}}]}}]}
            """;
        Assert.True(Result(Tools.EventValidate(Json(gate), "godot"))["valid"]!.GetValue<bool>());
        Assert.False(Result(Tools.EventValidate(Json(gate), "unity"))["valid"]!.GetValue<bool>());

        var door = """
            {"format":"strand.event/0","id":"door","name":"Door","triggers":[{"type":"core.event.on-command@1","params":{"command":"open"}}],
             "instructions":[{"type":"core.variables.set@1","params":{"scope":"local","name":"open","value":true}}]}
            """;
        var events = $$"""[{"object":"Gate","document":{{gate}},"references":["Door"]},{"object":"Door","document":{{door}}},{"object":"Hero","document":{"format":"strand.event/0","id":"h","triggers":[],"instructions":[]},"tag":"player"}]""";
        var steps = """[{"fire":"godot.physics.on-enter@1","object":"Gate","with":{"group":"player"},"target":"Hero"},{"ticks":2}]""";
        var r = Result(Tools.EventSimulate(events: Json(events), steps: Json(steps), engine: "godot"));
        Assert.True(r["ok"]!.GetValue<bool>(), r.ToJsonString());
        Assert.True(r["variables"]!["local"]!["Door"]!["open"]!.GetValue<bool>());
        var calls = r["engine_calls"]!.AsArray().Select(c => c!["node"]!.GetValue<string>()).ToList();
        Assert.Equal(new[] { "godot.event.send-command@1", "godot.node.set-active@1" }, calls);
    }

    [Fact]
    public void UnrealEngineValidatesAndSimulatesUnrealNodes()
    {
        Assert.Contains(Result(Tools.CatalogOverview("unreal"))["engines"]!.AsArray(), e => e!["engine"]!.GetValue<string>() == "unreal");
        Assert.True(K.Engine("unreal").ById.ContainsKey("unreal.physics.on-begin-overlap@1"));
        Assert.True(K.Engine("unreal").ById.ContainsKey("tween.transform.move-by@1"));
        Assert.False(K.Engine("unreal").ById.ContainsKey("unity.gameobject.set-active@1"));

        var gate = """
            {"format":"strand.event/0","id":"gate","name":"Gate",
             "triggers":[{"type":"unreal.physics.on-begin-overlap@1","params":{"tag":"Player"}}],
             "instructions":[{"type":"core.control.if@1","params":{
                 "conditions":[{"type":"unreal.actor.has-tag@1","params":{"target":{"object":"target"},"tag":"Player"}}],
                 "then":[{"type":"unreal.event.send-command@1","params":{"target":{"object":"#0"},"command":"open"}},
                         {"type":"unreal.actor.set-active@1","params":{"active":false}}]}}]}
            """;
        Assert.True(Result(Tools.EventValidate(Json(gate), "unreal"))["valid"]!.GetValue<bool>());
        Assert.False(Result(Tools.EventValidate(Json(gate), "unity"))["valid"]!.GetValue<bool>());

        var door = """
            {"format":"strand.event/0","id":"door","name":"Door","triggers":[{"type":"core.event.on-command@1","params":{"command":"open"}}],
             "instructions":[{"type":"core.variables.set@1","params":{"scope":"local","name":"open","value":true}}]}
            """;
        var events = $$"""[{"object":"Gate","document":{{gate}},"references":["Door"]},{"object":"Door","document":{{door}}},{"object":"Hero","document":{"format":"strand.event/0","id":"h","triggers":[],"instructions":[]},"tag":"Player"}]""";
        var steps = """[{"fire":"unreal.physics.on-begin-overlap@1","object":"Gate","with":{"tag":"Player"},"target":"Hero"},{"ticks":2}]""";
        var r = Result(Tools.EventSimulate(events: Json(events), steps: Json(steps), engine: "unreal"));
        Assert.True(r["ok"]!.GetValue<bool>(), r.ToJsonString());
        Assert.True(r["variables"]!["local"]!["Door"]!["open"]!.GetValue<bool>());
        var calls = r["engine_calls"]!.AsArray().Select(c => c!["node"]!.GetValue<string>()).ToList();
        Assert.Equal(new[] { "unreal.event.send-command@1", "unreal.actor.set-active@1" }, calls);
    }

    [Fact]
    public void UnrealProjectCatalogIsUsed()
    {
        string project = Path.Combine(Path.GetTempPath(), "strand-mcp-unreal-" + Guid.NewGuid().ToString("N"));
        try
        {
            var catalog = JsonNode.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "engines/unreal/catalog/unreal.catalog.json")))!.AsObject();
            catalog["nodes"]!.AsArray().Add(JsonNode.Parse("""
                {"id":"lights.light.switch@1","kind":"instruction","title":"Switch light","summary":"Switch {target} light {on}",
                 "params":[{"name":"target","type":"object","required":false,"default":null},{"name":"on","type":"bool","required":false,"default":true}]}
                """));
            Directory.CreateDirectory(Path.Combine(project, "Saved", "Strand"));
            File.WriteAllText(Path.Combine(project, "Saved", "Strand", "catalog.json"), catalog.ToJsonString());
            var options = ServerOptions.Parse(["--unreal-project", project]);
            Assert.Equal(Path.GetFullPath(project), options.Root);
            var knowledge = new Knowledge(options);
            Assert.True(knowledge.Engine("unreal").ById.ContainsKey("lights.light.switch@1"));
            Assert.Contains("Unreal project", knowledge.Engine("unreal").Source);
            Assert.Empty(knowledge.Warnings);

            var missing = new Knowledge(ServerOptions.Parse(["--unreal-project", Path.Combine(project, "nothing")]));
            Assert.Contains(missing.Warnings, w => w.Contains("Strand plugin"));
            Assert.False(missing.Engine("unreal").ById.ContainsKey("lights.light.switch@1"));
        }
        finally { if (Directory.Exists(project)) Directory.Delete(project, true); }
    }

    [Fact]
    public void UnityEventsPortToGodot()
    {
        var unity = """
            {"format":"strand.event/0","id":"exit","name":"Exit",
             "triggers":[{"type":"unity.physics.on-trigger-enter@1","params":{"tag":"Player"}}],
             "instructions":[{"type":"unity.ui.show-message@1","params":{"text":"Bye"}},
                             {"type":"core.control.if@1","params":{"conditions":[{"type":"unity.gameobject.has-tag@1","negate":true,"params":{"tag":"Enemy"}}],
                              "then":[{"type":"unity.scene.load@1","params":{"scene":"Level2"}}]}},
                             {"type":"core.variables.set@1","params":{"name":"spot","value":{"signal":"unity.transform.position@1","params":{"target":{"object":"target"}}}}}]}
            """;
        var r = Result(Tools.EventPort(Json(unity)));
        var doc = r["document"]!;
        Assert.Equal("godot.physics.on-enter@1", doc["triggers"]![0]!["type"]!.GetValue<string>());
        Assert.Equal("Player", doc["triggers"]![0]!["params"]!["group"]!.GetValue<string>());
        var branch = doc["instructions"]![1]!["params"]!;
        Assert.Equal("godot.node.in-group@1", branch["conditions"]![0]!["type"]!.GetValue<string>());
        Assert.True(branch["conditions"]![0]!["negate"]!.GetValue<bool>());
        Assert.Equal("Enemy", branch["conditions"]![0]!["params"]!["group"]!.GetValue<string>());
        Assert.Equal("godot.scene.change@1", branch["then"]![0]!["type"]!.GetValue<string>());
        Assert.Equal("godot.node.position@1", doc["instructions"]![2]!["params"]!["value"]!["signal"]!.GetValue<string>());
        Assert.Contains(r["checks"]!.AsArray(), c => c!.GetValue<string>().Contains("res://"));
        Assert.True(r["valid"]!.GetValue<bool>(), r["problems"]!.ToJsonString());
        Assert.True(Tools.EventPort(Json(unity), "unity", "unreal").IsError);
    }

    [Fact]
    public void StageEngineValidatesAndSimulatesStageNodes()
    {
        Assert.True(K.Engine("stage").ById.ContainsKey("stage.physics.on-enter@1"));
        Assert.True(K.Engine("stage").ById.ContainsKey("input.move.with-input@1"));
        var gate = """
            {"format":"strand.event/0","id":"gate","name":"Gate",
             "triggers":[{"type":"stage.physics.on-enter@1","params":{"tag":"player"}}],
             "instructions":[{"type":"core.control.if@1","params":{
                 "conditions":[{"type":"stage.object.has-tag@1","params":{"target":{"object":"target"},"tag":"Player"}}],
                 "then":[{"type":"stage.event.send-command@1","params":{"target":{"object":"#0"},"command":"open"}},
                         {"type":"stage.object.set-active@1","params":{"active":false}}]}}]}
            """;
        Assert.True(Result(Tools.EventValidate(Json(gate), "stage"))["valid"]!.GetValue<bool>());
        Assert.False(Result(Tools.EventValidate(Json(gate), "godot"))["valid"]!.GetValue<bool>());
        var door = """
            {"format":"strand.event/0","id":"door","name":"Door","triggers":[{"type":"core.event.on-command@1","params":{"command":"open"}}],
             "instructions":[{"type":"core.variables.set@1","params":{"scope":"local","name":"open","value":true}}]}
            """;
        var events = $$"""[{"object":"Gate","document":{{gate}},"references":["Door"]},{"object":"Door","document":{{door}}},{"object":"Hero","document":{"format":"strand.event/0","id":"h","triggers":[],"instructions":[]},"tag":"player"}]""";
        var steps = """[{"fire":"stage.physics.on-enter@1","object":"Gate","with":{"tag":"player"},"target":"Hero"},{"ticks":2}]""";
        var r = Result(Tools.EventSimulate(events: Json(events), steps: Json(steps), engine: "stage"));
        Assert.True(r["ok"]!.GetValue<bool>(), r.ToJsonString());
        Assert.True(r["variables"]!["local"]!["Door"]!["open"]!.GetValue<bool>());
        var calls = r["engine_calls"]!.AsArray().Select(c => c!["node"]!.GetValue<string>()).ToList();
        Assert.Equal(new[] { "stage.event.send-command@1", "stage.object.set-active@1" }, calls);
    }

    [Fact]
    public void UnityEventsPortToStage()
    {
        var unity = """
            {"format":"strand.event/0","id":"shoot","name":"Shoot",
             "triggers":[{"type":"input.button.on-press@1","params":{"binding":"<Keyboard>/space"}}],
             "instructions":[{"type":"unity.gameobject.spawn@1","params":{"prefab":{"asset":"#0"},"at":{"object":"self"}}},
                             {"type":"unity.scene.load@1","params":{"scene":"Level2"}}]}
            """;
        var r = Result(Tools.EventPort(Json(unity), "unity", "stage"));
        var doc = r["document"]!;
        Assert.Equal("input.button.on-press@1", doc["triggers"]![0]!["type"]!.GetValue<string>());
        Assert.Equal("stage.object.spawn@1", doc["instructions"]![0]!["type"]!.GetValue<string>());
        Assert.NotNull(doc["instructions"]![0]!["params"]!["template"]);
        Assert.Equal("stage.scene.load@1", doc["instructions"]![1]!["type"]!.GetValue<string>());
        Assert.Contains(r["checks"]!.AsArray(), c => c!.GetValue<string>().Contains("template"));
        // The prefab was an asset; a Stage template is an object, so the ported document needs that edit.
        Assert.False(r["valid"]!.GetValue<bool>());
    }

    [Fact]
    public void SceneFilesAreValidatedWithTheirEvents()
    {
        string demo = Path.Combine(RepoRoot(), "engines", "stage", "demo", "basics.scene.json");
        var r = Result(Tools.SceneValidate(Json(File.ReadAllText(demo))));
        Assert.True(r["valid"]!.GetValue<bool>(), r["problems"]!.ToJsonString());
        Assert.True(r["events"]!.GetValue<int>() >= 8);
        Assert.Contains(r["tree"]!.AsArray(), t => t!.GetValue<string>().StartsWith("Key (3 Events)", StringComparison.Ordinal));
        var bad = """
            {"format":"strand.scene/0","objects":[{"name":"A","children":[{"name":"B","events":[{"document":
              {"format":"strand.event/0","id":"x","triggers":[],"instructions":[{"type":"unity.ui.show-message@1"}]}}]}]}]}
            """;
        r = Result(Tools.SceneValidate(Json(bad)));
        Assert.False(r["valid"]!.GetValue<bool>());
        Assert.StartsWith("/objects/0/children/0/events/0/document", r["problems"]![0]!["path"]!.GetValue<string>());
        r = Result(Tools.SceneValidate(Json("""{"format":"strand.scene/0","objects":[{"name":"A","colour":"#FFF"}]}""")));
        Assert.Contains("colour", r["problems"]![0]!["message"]!.GetValue<string>());
    }

    [Fact]
    public void EnginesAgreeOnTheParamsOfSharedAndPortedNodes()
    {
        // Documents move between engines, so a node id every engine has must take the same params,
        // and a node a port map renames must take the params of its twin (after renamed params).
        var engines = new[] { "unity", "godot", "stage", "unreal" };
        var problems = new List<string>();
        static string Shape(JsonNode node) => string.Join(", ", (node["params"] as JsonArray ?? new JsonArray())
            .Select(p => $"{p!["name"]}:{p["type"]}" + (p["values"] is JsonArray v ? "[" + string.Join("|", v.Select(x => x!.GetValue<string>())) + "]" : "")));
        foreach (var id in engines.SelectMany(e => K.Engine(e).ById.Keys).Distinct())
        {
            var shapes = engines.Where(e => K.Engine(e).ById.ContainsKey(id)).Select(e => (e, Shape(K.Engine(e).ById[id]))).ToList();
            if (shapes.Select(x => x.Item2).Distinct().Count() > 1)
                problems.Add(id + ": " + string.Join(" / ", shapes.Select(x => $"{x.e}({x.Item2})")));
        }
        foreach (var to in new[] { "godot", "stage" })
        {
            var map = JsonNode.Parse(Knowledge.Resource($"port/unity-to-{to}.json")!)!["nodes"]!.AsObject();
            foreach (var (from, rule) in map)
            {
                var source = K.Engine("unity").ById[from];
                var target = K.Engine(to).ById.GetValueOrDefault(rule!["id"]!.GetValue<string>());
                if (target == null) { problems.Add($"{from} -> {rule["id"]}: missing in {to}"); continue; }
                var renames = rule["params"] as JsonObject;
                var unsupported = (rule["unsupported"] as JsonArray ?? new JsonArray()).Select(p => p!.GetValue<string>()).ToHashSet();
                var parameters = source["params"] as JsonArray ?? new JsonArray();
                foreach (string key in unsupported)
                    Assert.Contains(parameters, p => p!["name"]!.GetValue<string>() == key && p["required"]?.GetValue<bool>() != true);
                var expected = parameters.Where(p => !unsupported.Contains(p!["name"]!.GetValue<string>())).Select(p => (renames?[p!["name"]!.GetValue<string>()]?.GetValue<string>() ?? p!["name"]!.GetValue<string>())).OrderBy(x => x);
                var actual = (target["params"] as JsonArray ?? new JsonArray()).Select(p => p!["name"]!.GetValue<string>()).OrderBy(x => x);
                if (!expected.SequenceEqual(actual)) problems.Add($"{from} -> {rule["id"]}: ({string.Join(", ", expected)}) vs ({string.Join(", ", actual)})");
            }
        }
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public void GodotProjectCatalogIsUsed()
    {
        string project = Path.Combine(Path.GetTempPath(), "strand-mcp-godot-" + Guid.NewGuid().ToString("N"));
        try
        {
            var catalog = JsonNode.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "engines/godot/catalog/godot.catalog.json")))!.AsObject();
            catalog["nodes"]!.AsArray().Add(JsonNode.Parse("""
                {"id":"lights.light.switch@1","kind":"instruction","title":"Switch light","summary":"Switch {target} light {on}",
                 "params":[{"name":"target","type":"object","required":false,"default":null},{"name":"on","type":"bool","required":false,"default":true}]}
                """));
            Directory.CreateDirectory(Path.Combine(project, ".godot", "strand"));
            File.WriteAllText(Path.Combine(project, ".godot", "strand", "catalog.json"), catalog.ToJsonString());
            var options = ServerOptions.Parse(["--godot-project", project]);
            Assert.Equal(Path.GetFullPath(project), options.Root);
            var knowledge = new Knowledge(options);
            Assert.True(knowledge.Engine("godot").ById.ContainsKey("lights.light.switch@1"));
            Assert.Contains("Godot project", knowledge.Engine("godot").Source);
            Assert.False(knowledge.Engine("unity").ById.ContainsKey("lights.light.switch@1"));
            Assert.Empty(knowledge.Warnings);

            var missing = new Knowledge(ServerOptions.Parse(["--godot-project", Path.Combine(project, "nothing")]));
            Assert.Contains(missing.Warnings, w => w.Contains("Strand plugin"));
            Assert.False(missing.Engine("godot").ById.ContainsKey("lights.light.switch@1"));
        }
        finally { if (Directory.Exists(project)) Directory.Delete(project, true); }
    }

    [Fact]
    public void SendCommandReachesTheReferencedObject()
    {
        var button = """
            {"format":"strand.event/0","id":"b","name":"Button","triggers":[{"type":"unity.ui.on-click@1"}],
             "instructions":[{"type":"unity.event.send-command@1","params":{"target":{"object":"#0"},"command":"open"}}]}
            """;
        var gate = """
            {"format":"strand.event/0","id":"g","name":"Gate","triggers":[{"type":"core.event.on-command@1","params":{"command":"open"}}],
             "instructions":[{"type":"core.variables.set@1","params":{"scope":"local","name":"open","value":true}}]}
            """;
        var events = $$"""[{"object":"Button","document":{{button}},"references":["Gate"]},{"object":"Gate","document":{{gate}}}]""";
        var r = Result(Tools.EventSimulate(events: Json(events), steps: Json("""[{"fire":"unity.ui.on-click@1","object":"Button"}]""")));
        Assert.True(r["variables"]!["local"]!["Gate"]!["open"]!.GetValue<bool>());
    }

    [Fact]
    public void GuideExamplesAndDemoEventsAreValid()
    {
        var bad = new List<string>();
        foreach (var (id, page) in K.Guide("en").Nodes)
            foreach (var ex in page["examples"] as JsonArray ?? new JsonArray())
            {
                var ev = ex!["event"]!.DeepClone().AsObject();
                ev["format"] ??= "strand.event/0";
                ev["id"] ??= "example";
                var r = Result(Tools.EventValidate(Json(ev.ToJsonString())));
                if (!r["valid"]!.GetValue<bool>()) bad.Add($"{id} / {ex["title"]}: {r["problems"]}");
            }
        var demoFiles = Directory.GetFiles(Path.Combine(RepoRoot(), "engines/unity/com.helixstudios.strand/Editor/Demos/Data"), "*.json")
            .Concat(Directory.GetFiles(Path.Combine(RepoRoot(), "modules"), "*.json", SearchOption.AllDirectories)
                .Where(f => f.Replace('\\', '/').Contains("/Demo/Data/")));
        foreach (var file in demoFiles)
            foreach (var entry in JsonNode.Parse(File.ReadAllText(file))!["events"]!.AsArray())
            {
                var r = Result(Tools.EventValidate(Json(entry!["document"]!.ToJsonString())));
                if (!r["valid"]!.GetValue<bool>()) bad.Add($"{Path.GetFileName(file)} {entry["object"]}: {r["problems"]}");
            }
        Assert.Empty(bad);
    }

    [Fact]
    public void TheTriviaDemoRunsInTheSimulator()
    {
        // The scene builder (DemoQuiz.cs) adds the hierarchy and local variables; the data file has the Events.
        var demo = JsonNode.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "engines/unity/com.helixstudios.strand/Editor/Demos/Data/quiz.json")))!;
        var events = demo["events"]!.AsArray();
        foreach (var e in events)
        {
            string obj = e!["object"]!.GetValue<string>();
            if (obj.StartsWith("Question ") && int.TryParse(obj[9..], out int q)) { e["parent"] = "Questions"; e["locals"] = new JsonObject { ["id"] = q, ["asked"] = false }; }
            if (obj.StartsWith("Answer ") && int.TryParse(obj[7..], out int a)) { e["parent"] = "Answers"; e["locals"] = new JsonObject { ["id"] = a }; }
        }
        var r = Result(Tools.EventSimulate(events: Json(events.ToJsonString()), steps: Json("""[{"wait":1},{"press":"<Keyboard>/1"},{"wait":3}]""")));
        Assert.True(r["runs"]!["errors"]!.GetValue<int>() == 0, r["runs"]!.ToJsonString());
        Assert.Equal(1, r["variables"]!["global"]!["round"]!.GetValue<int>() >= 1 ? 1 : 0);
        Assert.Contains(r["engine_calls"]!.AsArray(), c => c!["node"]?.GetValue<string>() == "unity.ui.set-text@1");
    }

    [Fact]
    public void TheMushroomGateDemoRunsWithTheModules()
    {
        // Dialogue, Quest and Inventory run for real: talk to the guard, pick three mushrooms, hand them in.
        var demo = JsonNode.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "modules/quest/unity/Editor/Demo/Data/mushroom-gate.json")))!;
        var events = demo["events"]!.AsArray();
        foreach (var e in events)
        {
            string obj = e!["object"]!.GetValue<string>();
            if (obj == "Guard") e["locals"] = new JsonObject { ["near"] = false, ["decided"] = false };
            if (obj == "Chest") e["locals"] = new JsonObject { ["near"] = false };
        }
        const string Enter = "unity.physics.on-trigger-enter@1";
        var steps = $$"""
            [{"fire":"{{Enter}}","object":"Guard","target":"Player"},
             {"press":"<Keyboard>/e"},{"wait":2},
             {"fire":"{{Enter}}","object":"Mushroom 1","target":"Player"},
             {"fire":"{{Enter}}","object":"Mushroom 2","target":"Player"},
             {"fire":"{{Enter}}","object":"Mushroom 4","target":"Player"},{"wait":0.5},
             {"press":"<Keyboard>/e"},{"wait":3},
             {"fire":"unity.physics.on-trigger-exit@1","object":"Guard","target":"Player"},
             {"fire":"{{Enter}}","object":"Chest","target":"Player"},{"press":"<Keyboard>/e"},{"wait":1}]
            """;
        // What the scene builder (DemoMushroomGate.cs) puts in the quest asset and the chest.
        const string Setup = """
            {"items": [{"id": "potion", "name": "Healing Potion", "consumeOnUse": true}],
             "bags": {"Chest": {"slots": 8, "items": {"potion": 2, "coin": 10}}},
             "quests": [{"id": "mushrooms-for-the-healer", "title": "Mushrooms for the Healer", "order": "in-order",
                         "tasks": [{"id": "pick", "required": 3}, {"id": "bring"}]}]}
            """;
        var r = Result(Tools.EventSimulate(events: Json(events.ToJsonString()), steps: Json(steps), setup: Json(Setup)));
        Assert.True(r["runs"]!["errors"]!.GetValue<int>() == 0, r["runs"]!.ToJsonString());
        var modules = r["modules"]!;
        Assert.Equal("completed", modules["quests"]!["mushrooms-for-the-healer"]!["state"]!.GetValue<string>());
        Assert.Equal(15, modules["inventory"]!["Player"]!["coin"]!.GetValue<int>());
        Assert.Equal(2, modules["inventory"]!["Player"]!["potion"]!.GetValue<int>());
        Assert.Null(modules["inventory"]!["Player"]!["mushroom"]);
        Assert.Empty(modules["inventory"]!["Chest"]!.AsObject());
        var transcript = modules["dialogue"]!.AsArray();
        Assert.Contains(transcript, l => l!["picked"]?.GetValue<string>() == "I'll find them for her.");
        Assert.Contains(transcript, l => l!["text"]?.GetValue<string>() == "Those are the ones! The healer will be glad.");
        Assert.Contains(r["engine_calls"]!.AsArray(), c => c!["node"]?.GetValue<string>() == "tween.transform.move-by@1" && c["object"]?.GetValue<string>() == "Gate");
    }

    [Fact]
    public void TheNightWatchDemoRunsWithTheBehaviorModule()
    {
        // The guard patrols, hears a whistle, investigates, spots the player and catches them; a hen flees and clucks.
        var demo = JsonNode.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "modules/behavior/unity/Editor/Demo/Data/night-watch.json")))!;
        var events = demo["events"]!.AsArray();
        // What the scene builder (DemoNightWatch.cs) places: the route, the guard's senses and start state.
        const string Setup = """
            {"world": {
               "Guard": {"position": [10, 0, 10], "forward": [-1, 0, 0], "state": "patrol", "sight": {"range": 9, "angle": 100}},
               "Player": {"position": [0, 0, -10], "tag": "Player"},
               "Guard Route": {"stops": [[-10, 0, -6], [10, 0, -6], [10, 0, 10], [-10, 0, 10]]},
               "Hen 1": {"position": [-2, 0, 1]}, "Hen 2": {"position": [2, 0, 0]}, "Hen 3": {"position": [0, 0, -2.5]}},
             "walls": [["Guard", "Player"]]}
            """;
        const string Steps = """
            [{"wait": 3},
             {"place": "Player", "at": [0, 0, 7]}, {"press": "<Keyboard>/q"}, {"release": "<Keyboard>/q"}, {"wait": 1},
             {"place": "Player", "at": [-14, 0, -12]}, {"wait": 6},
             {"place": "Player", "at": [-2, 0, 2]}, {"wait": 0.5},
             {"unblock": ["Guard", "Player"]}, {"place": "Player", "at": [0, 0, 0]}, {"place": "Guard", "at": [0, 0, 6], "forward": [0, 0, -1]},
             {"wait": 8}]
            """;
        var r = Result(Tools.EventSimulate(events: Json(events.ToJsonString()), steps: Json(Steps), setup: Json(Setup),
            globals: Json("""{"has_idol": false}""")));
        Assert.True(r["runs"]!["errors"]!.GetValue<int>() == 0, r["runs"]!.ToJsonString());
        var states = r["modules"]!["behavior_states"]!.AsArray().Where(c => c!["agent"]!.GetValue<string>() == "Guard")
            .Select(c => c!["state"]!.GetValue<string>()).ToArray();
        // patrol → investigate (the whistle) → patrol → investigate (the hens cluck) → chase → caught
        Assert.True(states.Length >= 5 && states[0] == "patrol" && states[1] == "investigate" && states[2] == "patrol" &&
                    states[^3] == "investigate" && states[^2] == "chase" && states[^1] == "caught", r["modules"]!.ToJsonString());
        var agents = r["modules"]!["behavior"]!;
        Assert.Equal("caught", agents["Guard"]!["state"]!.GetValue<string>());
        Assert.Contains(r["engine_calls"]!.AsArray(), c => c!["node"]?.GetValue<string>() == "unity.scene.reload@1");
        Assert.Contains(r["engine_calls"]!.AsArray(), c => c!["node"]?.GetValue<string>() == "unity.renderer.set-color@1");
        // Hen 1 fled from the player, farther than it wanders.
        var hen = agents["Hen 1"]!["position"]!.AsArray().Select(v => v!.GetValue<double>()).ToArray();
        Assert.True(Math.Sqrt((hen[0] + 2) * (hen[0] + 2) + (hen[2] - 1) * (hen[2] - 1)) > 3, agents["Hen 1"]!.ToJsonString());
    }

    [Fact]
    public void LocomotionStrafesFacingTheViewAndSwapsOverlays()
    {
        const string Events = """
            [{"object": "Hero", "document": {"format": "strand.event/0", "id": "box", "name": "Box",
               "triggers": [{"type": "core.lifecycle.on-start@1"}],
               "instructions": [{"type": "locomotion.action.set-overlay@1", "params": {"overlay": "Box"}}]}}]
            """;
        const string Setup = """
            {"characters": {"Hero": {"position": [0, 0, 0], "forward": [0, 0, 1],
               "locomotion": {"rotation": "view", "overlays": ["Rifle", "Box"], "overlay": "Rifle", "view": [0, 0, 1]}}}}
            """;
        const string Steps = """[{"hold": "<Keyboard>/d"}, {"wait": 1}]""";
        var r = Result(Tools.EventSimulate(events: Json(Events), steps: Json(Steps), setup: Json(Setup), dt: 1.0 / 60));
        Assert.True(r["runs"]!["errors"]!.GetValue<int>() == 0, r.ToJsonString());
        var hero = r["modules"]!["characters"]!["Hero"]!;
        Assert.Equal("Box", hero["overlay"]!.GetValue<string>());
        Assert.Equal("view", hero["facing"]!.GetValue<string>());
        Assert.True(hero["gait"]!.GetValue<string>() == "run", hero.ToJsonString());
        Assert.Equal(3.5, hero["speed"]!.GetValue<double>(), 2); // the run's strafe speed
        Assert.True(hero["position"]![0]!.GetValue<double>() > 3, hero.ToJsonString());
    }

    [Fact]
    public void InteractorWalksToALeverPullsItAndPicksUpAKey()
    {
        const string Events = """
            [{"object": "Hero", "document": {"format": "strand.event/0", "id": "go", "name": "Go",
               "triggers": [{"type": "core.lifecycle.on-start@1"}],
               "instructions": [{"type": "interaction.action.interact@1", "params": {"with": {"object": "Lever"}}},
                                {"type": "interaction.action.interact@1", "params": {"with": {"object": "Key"}}},
                                {"type": "core.debug.log@1", "params": {"text": "done"}}]}},
             {"object": "Lever", "document": {"format": "strand.event/0", "id": "use", "name": "Use",
               "triggers": [{"type": "interaction.event.on-use@1"}],
               "instructions": [{"type": "core.debug.log@1", "params": {"text": {"signal": "core.args.param@1", "params": {"name": "kind"}}}}]}}]
            """;
        const string Setup = """
            {"characters": {"Hero": {"position": [0, 0, 0], "forward": [0, 0, 1], "interactor": true}},
             "interactives": {"Lever": {"kind": "switch", "position": [0, 1, 2], "facing": [0, 0, 1]},
                              "Key": {"kind": "pick", "position": [1.5, 0, 2]}}}
            """;
        var r = Result(Tools.EventSimulate(events: Json(Events), steps: Json("""[{"wait": 8}]"""), setup: Json(Setup), dt: 1.0 / 60));
        Assert.True(r["runs"]!["errors"]!.GetValue<int>() == 0, r.ToJsonString());
        var log = r["log"]!.AsArray().Select(l => l!["text"]!.GetValue<string>()).ToList();
        Assert.Equal(new[] { "switch", "done" }, log);
        var hero = r["modules"]!["characters"]!["Hero"]!;
        Assert.True(hero["carrying"]?.GetValue<string>() == "Key", hero.ToJsonString());
    }

    [Fact]
    public void ParkourVaultsALowWallOnTheJumpButton()
    {
        const string Events = """
            [{"object": "Hero", "document": {"format": "strand.event/0", "id": "pk", "name": "Parkour",
               "triggers": [{"type": "traversal.event.on-parkour@1", "params": {"when": "any"}}],
               "instructions": [{"type": "core.debug.log@1", "params": {"text": {"signal": "core.text.concat@1", "params": {"parts": [{"signal": "core.args.param@1", "params": {"name": "move"}}, " ", {"signal": "core.args.param@1", "params": {"name": "when"}}]}}}}]}}]
            """;
        const string Setup = """
            {"characters": {"Hero": {"position": [0, 0, 1], "forward": [0, 0, 1], "parkour": true}}, "boxes": [[-3, 0, 2, 3, 1, 2.3]]}
            """;
        const string Steps = """[{"wait": 0.1}, {"hold": "<Keyboard>/w"}, {"wait": 0.1}, {"press": "<Keyboard>/space"}, {"wait": 0.1}, {"release": "<Keyboard>/space"}, {"wait": 1}]""";
        var r = Result(Tools.EventSimulate(events: Json(Events), steps: Json(Steps), setup: Json(Setup), dt: 1.0 / 60));
        Assert.True(r["runs"]!["errors"]!.GetValue<int>() == 0, r.ToJsonString());
        var log = r["log"]!.AsArray().Select(l => l!["text"]!.GetValue<string>()).ToList();
        Assert.Equal(new[] { "vault start", "vault end" }, log);
        var hero = r["modules"]!["characters"]!["Hero"]!;
        Assert.True(hero["position"]![2]!.GetValue<double>() > 2.6, hero.ToJsonString());
    }

    [Fact]
    public void RagdollFallsLimpAndGetsUpOnceStill()
    {
        const string Events = """
            [{"object": "Hero", "document": {"format": "strand.event/0", "id": "fall", "name": "Fall",
               "triggers": [{"type": "core.lifecycle.on-start@1"}],
               "instructions": [{"type": "ragdoll.action.fall@1"}, {"type": "core.debug.log@1", "params": {"text": "down"}}]}},
             {"object": "Hero", "document": {"format": "strand.event/0", "id": "up", "name": "Up",
               "triggers": [{"type": "ragdoll.event.on-get-up@1"}],
               "instructions": [{"type": "core.debug.log@1", "params": {"text": {"signal": "core.args.param@1", "params": {"name": "faceUp"}}}}]}}]
            """;
        const string Setup = """
            {"characters": {"Hero": {"position": [0, 0, 0], "ragdoll": {"faceUp": false}}}}
            """;
        var r = Result(Tools.EventSimulate(events: Json(Events), steps: Json("""[{"wait": 1}]"""), setup: Json(Setup), dt: 1.0 / 60));
        Assert.True(r["runs"]!["errors"]!.GetValue<int>() == 0, r.ToJsonString());
        Assert.Equal("full", r["modules"]!["characters"]!["Hero"]!["ragdoll"]?.GetValue<string>());
        r = Result(Tools.EventSimulate(events: Json(Events), steps: Json("""[{"wait": 2}]"""), setup: Json(Setup), dt: 1.0 / 60));
        var log = r["log"]!.AsArray().Select(l => l!["text"]!.GetValue<string>()).ToList();
        Assert.Equal(new[] { "down", "false" }, log);
        Assert.Equal("getting up", r["modules"]!["characters"]!["Hero"]!["ragdoll"]?.GetValue<string>());
    }

    [Fact]
    public void MountsGetOnWithEAndGallopWithTheHeldKeys()
    {
        const string Events = """
            [{"object": "Hero", "document": {"format": "strand.event/0", "id": "ride", "name": "Ride",
               "triggers": [{"type": "mounts.event.on-mount@1"}],
               "instructions": [{"type": "core.debug.log@1", "params": {"text": {"signal": "core.args.param@1", "params": {"name": "side"}}}}]}}]
            """;
        const string Setup = """
            {"characters": {"Hero": {"position": [-1, 0, 0], "player": true}},
             "mounts": {"Horse": {"position": [0, 0, 0], "heading": 0}}}
            """;
        const string Steps = """
            [{"press":"<Keyboard>/e"},{"ticks":1},{"release":"<Keyboard>/e"},{"wait":2},
             {"press":"<Keyboard>/w"},{"press":"<Keyboard>/leftShift"},{"wait":4}]
            """;
        var r = Result(Tools.EventSimulate(events: Json(Events), steps: Json(Steps), setup: Json(Setup), dt: 1.0 / 60));
        Assert.True(r["runs"]!["errors"]!.GetValue<int>() == 0, r.ToJsonString());
        Assert.Equal(new[] { "left" }, r["log"]!.AsArray().Select(l => l!["text"]!.GetValue<string>()).ToArray());
        var horse = r["modules"]!["mounts"]!["Horse"]!;
        Assert.Equal("riding", horse["phase"]!.GetValue<string>());
        Assert.Equal("Hero", horse["rider"]!.GetValue<string>());
        Assert.Equal("gallop", horse["gait"]!.GetValue<string>());
        Assert.True(horse["position"]![2]!.GetValue<double>() > 10, horse.ToJsonString());
        Assert.True(horse["breath"]!.GetValue<double>() < 1, horse.ToJsonString());
    }

    [Fact]
    public void FreeflowStrikesGlideToTheEnemyAndWinTheFight()
    {
        const string Events = """
            [{"object": "Hero", "document": {"format": "strand.event/0", "id": "fight", "name": "Fight",
               "triggers": [{"type": "core.lifecycle.on-start@1"}],
               "instructions": [{"type": "freeflow.fight.begin@1", "params": {"fight": {"object": "Fight"}}},
                                {"type": "freeflow.fighter.press@1", "params": {"action": "strike"}},
                                {"type": "core.control.wait-seconds@1", "params": {"seconds": 1}},
                                {"type": "freeflow.fighter.press@1", "params": {"action": "strike"}},
                                {"type": "core.control.wait-seconds@1", "params": {"seconds": 1}},
                                {"type": "freeflow.fighter.press@1", "params": {"action": "strike"}}]}},
             {"object": "Fight", "document": {"format": "strand.event/0", "id": "end", "name": "End",
               "triggers": [{"type": "freeflow.event.on-fight-end@1"}],
               "instructions": [{"type": "core.debug.log@1", "params": {"text": {"signal": "core.args.param@1", "params": {"name": "won"}}}}]}}]
            """;
        const string Setup = """
            {"characters": {"Hero": {"position": [0, 0, 0]}},
             "freeflow": {"Fight": {"fighter": "Hero", "start_radius": 0, "first_delay": 100, "enemies": {"Thug": {"position": [0, 0, 3]}}}}}
            """;
        var r = Result(Tools.EventSimulate(events: Json(Events), steps: Json("""[{"wait": 3.5}]"""), setup: Json(Setup), dt: 1.0 / 60));
        Assert.True(r["runs"]!["errors"]!.GetValue<int>() == 0, r.ToJsonString());
        var fight = r["modules"]!["freeflow"]!["Fight"]!;
        Assert.Equal("won", fight["phase"]!.GetValue<string>());
        Assert.Equal(3, r["modules"]!["freeflow_blows"]!.AsArray().Count);
        Assert.Equal(new[] { "true" }, r["log"]!.AsArray().Select(l => l!["text"]!.GetValue<string>()).ToArray());
        Assert.True(r["modules"]!["characters"]!["Hero"]!["position"]![2]!.GetValue<double>() > 1.5, r["modules"]!.ToJsonString());
    }

    [Fact]
    public void CharactersWalkJumpAndLandWithTheHeldKeys()
    {
        const string Events = """
            [{"object": "Hero", "document": {"format": "strand.event/0", "id": "land", "name": "Land",
               "triggers": [{"type": "character.event.on-land@1", "params": {"height": 0.5}}],
               "instructions": [{"type": "core.debug.log@1", "params": {"text": {"signal": "core.args.param@1", "params": {"name": "height"}}}}]}},
             {"object": "Hero", "document": {"format": "strand.event/0", "id": "step", "name": "Step",
               "triggers": [{"type": "character.event.on-step@1"}],
               "instructions": [{"type": "core.variables.set@1", "params": {"name": "steps", "scope": "global", "value": {"signal": "core.math.add@1", "params": {"a": {"signal": "core.variables.get@1", "params": {"name": "steps", "scope": "global"}}, "b": 1}}}}]}}]
            """;
        const string Setup = """
            {"characters": {"Hero": {"position": [0, 0, 0]}}, "boxes": [[-2, 0, 4, 2, 1, 6]]}
            """;
        // Walk forward into a 1 m step, jump onto it, walk off the far side.
        const string Steps = """
            [{"hold": "<Keyboard>/w"}, {"wait": 0.6}, {"press": "<Keyboard>/space"}, {"wait": 0.3}, {"release": "<Keyboard>/space"}, {"wait": 2}, {"release": "<Keyboard>/w"}, {"wait": 1}]
            """;
        var r = Result(Tools.EventSimulate(events: Json(Events), steps: Json(Steps), setup: Json(Setup), globals: Json("""{"steps": 0}"""), dt: 1.0 / 60));
        Assert.True(r["runs"]!["errors"]!.GetValue<int>() == 0, r.ToJsonString());
        var hero = r["modules"]!["characters"]!["Hero"]!;
        Assert.True(hero["grounded"]!.GetValue<bool>());
        var at = hero["position"]!.AsArray().Select(v => v!.GetValue<double>()).ToArray();
        Assert.True(at[2] > 6, hero.ToJsonString());
        Assert.Equal(0, at[1], 3);
        // It landed on the step (a short fall from the jump's top) and then fell 1 m off its far side.
        Assert.True(r["log"]!.AsArray().Count >= 1, r["log"]!.ToJsonString());
        Assert.True(r["variables"]!["global"]!["steps"]!.GetValue<double>() >= 3, r["variables"]!.ToJsonString());
    }

    [Fact]
    public void StatsDamageDefenseEffectsAndDeathRunInTheSimulator()
    {
        const string Events = """
            [{"object": "Player", "document": {"format": "strand.event/0", "id": "hit", "name": "Hit",
               "triggers": [{"type": "core.event.on-command@1", "params": {"command": "hit"}}],
               "instructions": [{"type": "stats.damage.deal@1", "params": {"target": {"object": "Orc"}, "amount": 33, "kind": "melee"}},
                                {"type": "stats.effect.add@1", "params": {"target": {"object": "Orc"}, "effect": "poison", "seconds": 3, "attribute": "health", "perSecond": -5}}]}},
             {"object": "Orc", "document": {"format": "strand.event/0", "id": "hurt", "name": "Hurt",
               "triggers": [{"type": "stats.damage.on-damage@1", "params": {"kind": "melee"}}],
               "instructions": [{"type": "core.debug.log@1", "params": {"text": {"signal": "core.args.param@1", "params": {"name": "amount"}}}}]}},
             {"object": "Orc", "document": {"format": "strand.event/0", "id": "die", "name": "Die",
               "triggers": [{"type": "stats.attribute.on-empty@1", "params": {"attribute": "health"}}],
               "instructions": [{"type": "core.variables.set@1", "params": {"name": "kills", "scope": "global", "value": 1}}]}}]
            """;
        const string Setup = """{"stats": {"Orc": {"max-health": 50, "defense": 10}}}""";
        const string Steps = """[{"command": "hit"}, {"wait": 3.5}]""";
        var r = Result(Tools.EventSimulate(events: Json(Events), steps: Json(Steps), setup: Json(Setup), globals: Json("""{"kills": 0}""")));
        Assert.True(r["runs"]!["errors"]!.GetValue<int>() == 0, r.ToJsonString());
        Assert.Equal("30", r["log"]![0]!["text"]!.GetValue<string>());           // 33 × 100 / 110
        var orc = r["modules"]!["stats"]!["Orc"]!;
        Assert.Equal(5, orc["health"]!.GetValue<double>(), 3);                     // 50 - 30 - 3 × 5
        Assert.Null(orc["effects"]);
        Assert.Equal(0, r["variables"]!["global"]!["kills"]!.GetValue<double>());

        var again = Result(Tools.EventSimulate(events: Json(Events), steps: Json("""[{"command": "hit"}, {"command": "hit"}, {"wait": 0.1}]"""),
            setup: Json(Setup), globals: Json("""{"kills": 0}""")));
        Assert.Equal(1, again["variables"]!["global"]!["kills"]!.GetValue<double>());
    }

    [Fact]
    public void TurretsAimFireReloadAndHurtThroughStats()
    {
        const string Events = """
            [{"object": "Turret Gun", "document": {"format": "strand.event/0", "id": "shoot", "name": "Shoot",
               "triggers": [{"type": "core.lifecycle.on-start@1"}],
               "instructions": [{"type": "shooter.gun.aim-at@1", "params": {"at": {"object": "Hero"}}},
                                {"type": "shooter.gun.fire@1", "params": {"shots": 8}}]}},
             {"object": "Hero", "document": {"format": "strand.event/0", "id": "die", "name": "Die",
               "triggers": [{"type": "stats.attribute.on-empty@1", "params": {"attribute": "health"}}],
               "instructions": [{"type": "core.variables.set@1", "params": {"name": "dead", "scope": "global", "value": true}}]}}]
            """;
        const string Setup = """
            {"stats": {"Hero": {"max-health": 60}},
             "guns": {"Turret Gun": {"position": [0, 1, 0], "direction": [1, 0, 0], "damage": 10, "fire_rate": 5, "magazine": 4, "reserve": 10, "reload": 0.5}},
             "targets": {"Hero": {"position": [0, 1, 12], "radius": 0.5}}}
            """;
        var r = Result(Tools.EventSimulate(events: Json(Events), steps: Json("""[{"wait": 4}]"""), setup: Json(Setup), globals: Json("""{"dead": false}""")));
        Assert.True(r["runs"]!["errors"]!.GetValue<int>() == 0, r.ToJsonString());
        Assert.Equal(0, r["modules"]!["stats"]!["Hero"]!["health"]!.GetValue<double>(), 3);   // 6 of 8 shots kill it
        Assert.True(r["variables"]!["global"]!["dead"]!.GetValue<bool>());
        var gun = r["modules"]!["guns"]!["Turret Gun"]!;
        Assert.Equal(8, gun["shots"]!.GetValue<int>());
        Assert.Equal(4 + 10 - 8, gun["ammo"]!.GetValue<int>() + gun["reserve"]!.GetValue<int>());
    }

    [Fact]
    public void FightersParryAndFinishACombo()
    {
        // The orc slams; the knight raises the guard just in time (a parry), then a three-hit combo kills the orc.
        const string Events = """
            [{"object": "Orc", "document": {"format": "strand.event/0", "id": "fight", "name": "Fight",
               "triggers": [{"type": "core.lifecycle.on-start@1"}],
               "instructions": [{"type": "core.control.wait-seconds@1", "params": {"seconds": 0.5}},
                                {"type": "melee.fighter.attack@1", "params": {"attack": "Slam"}}]}},
             {"object": "Orc", "document": {"format": "strand.event/0", "id": "die", "name": "Die",
               "triggers": [{"type": "stats.attribute.on-empty@1", "params": {"attribute": "health"}}],
               "instructions": [{"type": "core.variables.set@1", "params": {"name": "won", "scope": "global", "value": true}}]}},
             {"object": "Knight", "document": {"format": "strand.event/0", "id": "parry", "name": "Parry",
               "triggers": [{"type": "melee.event.on-parry@1"}],
               "instructions": [{"type": "core.variables.set@1", "params": {"name": "parried", "scope": "global", "value": true}}]}}]
            """;
        const string Setup = """
            {"stats": {"Knight": {"max-health": 100}, "Orc": {"max-health": 40}},
             "fighters": {"Knight": {"position": [0, 1, 0], "forward": [0, 0, 1], "player": true},
                          "Orc": {"position": [0, 1, 1.2], "forward": [0, 0, -1],
                                  "attacks": [{"name": "Slam", "damage": 15, "windup": 0.4, "reach": 2}]}}}
            """;
        const string Steps = """
            [{"wait": 0.75}, {"hold": "<Mouse>/rightButton"}, {"wait": 0.3}, {"release": "<Mouse>/rightButton"},
             {"hold": "<Mouse>/leftButton"}, {"wait": 0.05}, {"release": "<Mouse>/leftButton"}, {"wait": 0.2},
             {"hold": "<Mouse>/leftButton"}, {"wait": 0.05}, {"release": "<Mouse>/leftButton"}, {"wait": 0.2},
             {"hold": "<Mouse>/leftButton"}, {"wait": 0.05}, {"release": "<Mouse>/leftButton"}, {"wait": 1.5}]
            """;
        var r = Result(Tools.EventSimulate(events: Json(Events), steps: Json(Steps), setup: Json(Setup), globals: Json("""{"won": false, "parried": false}""")));
        Assert.True(r["runs"]!["errors"]!.GetValue<int>() == 0, r.ToJsonString());
        Assert.True(r["variables"]!["global"]!["parried"]!.GetValue<bool>(), r.ToJsonString());
        Assert.True(r["variables"]!["global"]!["won"]!.GetValue<bool>(), r.ToJsonString());
        Assert.Equal(100, r["modules"]!["stats"]!["Knight"]!["health"]!.GetValue<double>(), 3);
        Assert.Equal(3, r["modules"]!["fighters"]!["Knight"]!["attacks"]!.GetValue<int>());
    }

    [Fact]
    public void FightersDrawSwitchWeaponsAndCounterAfterAParry()
    {
        const string Events = """
            [{"object": "Knight", "document": {"format": "strand.event/0", "id": "counter", "name": "Counter",
               "triggers": [{"type": "melee.event.on-counter@1"}],
               "instructions": [{"type": "core.variables.set@1", "params": {"name": "countered", "scope": "global", "value": true}}]}},
             {"object": "Orc", "document": {"format": "strand.event/0", "id": "fight", "name": "Fight",
               "triggers": [{"type": "core.lifecycle.on-start@1"}],
               "instructions": [{"type": "core.control.wait-seconds@1", "params": {"seconds": 0.6}},
                                {"type": "melee.fighter.attack@1", "params": {}}]}}]
            """;
        const string Setup = """
            {"stats": {"Knight": {"max-health": 100}, "Orc": {"max-health": 100}},
             "fighters": {"Knight": {"position": [0, 1, 0], "forward": [0, 0, 1], "player": true,
                                     "weapons": [{"name": "Sword"}, {"name": "Axe", "attacks": [{"name": "Chop", "damage": 25}]}]},
                          "Orc": {"position": [0, 1, 1.2], "forward": [0, 0, -1], "attacks": [{"name": "Slam", "damage": 15, "windup": 0.4}]}}}
            """;
        const string Steps = """
            [{"hold": "<Keyboard>/q"}, {"wait": 0.05}, {"release": "<Keyboard>/q"}, {"wait": 0.8},
             {"hold": "<Mouse>/rightButton"}, {"wait": 0.25}, {"release": "<Mouse>/rightButton"},
             {"hold": "<Mouse>/leftButton"}, {"wait": 0.05}, {"release": "<Mouse>/leftButton"}, {"wait": 0.6}]
            """;
        var r = Result(Tools.EventSimulate(events: Json(Events), steps: Json(Steps), setup: Json(Setup), globals: Json("""{"countered": false}""")));
        Assert.True(r["runs"]!["errors"]!.GetValue<int>() == 0, r.ToJsonString());
        var knight = r["modules"]!["fighters"]!["Knight"]!;
        Assert.Equal("Axe", knight["weapon"]!.GetValue<string>());
        Assert.True(knight["drawn"]!.GetValue<bool>(), r.ToJsonString());
        Assert.True(r["variables"]!["global"]!["countered"]!.GetValue<bool>(), r.ToJsonString());
        Assert.Equal(50, r["modules"]!["stats"]!["Orc"]!["health"]!.GetValue<double>(), 3);   // the axe's 25, doubled
        Assert.Equal(100, r["modules"]!["stats"]!["Knight"]!["health"]!.GetValue<double>(), 3);
    }

    [Fact]
    public void TheArenaTrialDemoRunsTheFirstWave()
    {
        // Two goblins come through the gate, walk up to the player and stab; the player keeps attacking
        // until both fall, and the second wave starts.
        var demo = JsonNode.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "modules/melee/unity/Editor/Demo/Data/arena-trial.json")))!;
        var events = demo["events"]!.AsArray();
        const string Stab = """{"name": "Stab", "damage": 8, "windup": 0.4, "active": 0.12, "recovery": 0.5, "reach": 1.5, "arc": 90, "stagger": 0.3}""";
        var setup = """
            {"characters": {"Player": {"position": [0, 0, -9], "forward": [0, 0, 1], "player": true}}, "floor": 0,
             "world": {"Goblin 1": {"position": [-1.5, 0, 18], "forward": [0, 0, -1], "height": 1.3},
                       "Goblin 2": {"position": [1.5, 0, 18], "forward": [0, 0, -1], "height": 1.3},
                       "Goblin 3": {"position": [-1.2, 0, 21.5], "forward": [0, 0, -1], "height": 1.3},
                       "Brute": {"position": [1.5, 0, 21.5], "forward": [0, 0, -1], "height": 2.3}},
             "fighters": {"Player": {"player": true}, "Goblin 1": {"attacks": [STAB]}, "Goblin 2": {"attacks": [STAB]},
                          "Goblin 3": {"attacks": [STAB]}, "Brute": {"attacks": [{"name": "Smash", "damage": 22, "windup": 0.75, "reach": 2.3}]}},
             "guns": {"Crossbow": {"holder": "Tower", "position": [10, 2, 3], "direction": [-1, 0, 0], "damage": 8, "fire_rate": 1,
                                   "magazine": 0, "infinite": true, "speed": 18, "spread": 0}},
             "targets": {"Tower": {"position": [10, 1, 3], "radius": 0.7}, "Player": {"position": [0, 0.9, -9], "radius": 0.4}},
             "stats": {"Player": {"max-health": 100}, "Goblin 1": {"max-health": 30}, "Goblin 2": {"max-health": 30},
                       "Goblin 3": {"max-health": 30}, "Brute": {"max-health": 90, "defense": 20}, "Tower": {"max-health": 40}}}
            """.Replace("STAB", Stab);
        var steps = new JsonArray { new JsonObject { ["wait"] = 12 } };
        for (int i = 0; i < 40; i++)
        {
            steps.Add(new JsonObject { ["hold"] = "<Mouse>/leftButton" });
            steps.Add(new JsonObject { ["wait"] = 0.1 });
            steps.Add(new JsonObject { ["release"] = "<Mouse>/leftButton" });
            steps.Add(new JsonObject { ["wait"] = 0.25 });
        }
        steps.Add(new JsonObject { ["wait"] = 1 });
        var r = Result(Tools.EventSimulate(events: Json(events.ToJsonString()), steps: Json(steps.ToJsonString()), setup: Json(setup),
            globals: Json("""{"wave": 0, "enemies": 0, "won": false, "over": false}""")));
        Assert.True(r["runs"]!["errors"]!.GetValue<int>() == 0, r.ToJsonString());
        var stats = r["modules"]!["stats"]!;
        Assert.Equal(0, stats["Goblin 1"]!["health"]!.GetValue<double>(), 3);
        Assert.Equal(0, stats["Goblin 2"]!["health"]!.GetValue<double>(), 3);
        double health = stats["Player"]!["health"]!.GetValue<double>();
        Assert.True(health > 40, $"player health {health}");
        var hurt = r["engine_calls"]!.AsArray().Count(c => c!["node"]?.GetValue<string>() == "audio.sound.play@1" && c["event"]?.GetValue<string>() == "Hurt");
        Assert.True(hurt > 0, "the goblins should land a stab or two");
        Assert.Equal(2, r["variables"]!["global"]!["wave"]!.GetValue<double>());
        Assert.False(r["variables"]!["global"]!["over"]!.GetValue<bool>());
        Assert.True(r["modules"]!["guns"]!["Crossbow"]!["shots"]!.GetValue<int>() > 0);   // the tower joined the second wave
    }

    [Fact]
    public void TheCloudClimbDemoRunsWithTheCharacterAndTraversalModules()
    {
        // The player climbs a ladder onto a tower, takes the feather and double jumps, falls into the kill zone
        // and comes back at the checkpoint, takes two coins and reaches the goal, which takes control away.
        var demo = JsonNode.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "modules/traversal/unity/Editor/Demo/Data/cloud-climb.json")))!;
        var events = demo["events"]!.AsArray();
        const string Setup = """
            {"world": {"Spawn": {"position": [0, 0, 0]}, "Checkpoint 2": {"position": [0, 6, 12]}},
             "characters": {"Player": {"position": [0, 0, 6], "forward": [0, 0, 1]}},
             "floor": 0, "boxes": [[-3, 0, 10, 3, 6, 40]],
             "traversables": {"Ladder": {"kind": "climb", "from": [0, 0, 10], "to": [0, 6, 10], "out": [0, 0, -1]}}}
            """;
        const string Enter = "unity.physics.on-trigger-enter@1";
        const string Steps = $$"""
            [{"hold": "<Keyboard>/w"}, {"wait": 4}, {"release": "<Keyboard>/w"}, {"wait": 0.5},
             {"fire": "{{Enter}}", "object": "Feather", "with": {"tag": "Player"}, "target": "Player"},
             {"press": "<Keyboard>/space"}, {"wait": 0.25}, {"release": "<Keyboard>/space"}, {"wait": 0.05},
             {"press": "<Keyboard>/space"}, {"wait": 0.1}, {"release": "<Keyboard>/space"}, {"wait": 2},
             {"fire": "{{Enter}}", "object": "Checkpoint 2", "with": {"tag": "Player"}, "target": "Player"},
             {"fire": "{{Enter}}", "object": "Kill Zone", "with": {"tag": "Player"}, "target": "Player"}, {"wait": 0.5},
             {"fire": "{{Enter}}", "object": "Coin 1", "with": {"tag": "Player"}, "target": "Player"},
             {"fire": "{{Enter}}", "object": "Coin 2", "with": {"tag": "Player"}, "target": "Player"},
             {"fire": "{{Enter}}", "object": "Goal", "with": {"tag": "Player"}, "target": "Player"}, {"wait": 0.5}]
            """;
        var r = Result(Tools.EventSimulate(events: Json(events.ToJsonString()), steps: Json(Steps), setup: Json(Setup),
            globals: Json("""{"coins": 0, "checkpoint": 1, "won": false}"""), dt: 1.0 / 60));
        Assert.True(r["runs"]!["errors"]!.GetValue<int>() == 0, r["runs"]!.ToJsonString());
        // Sounds, by the Event that played them.
        var sounds = r["engine_calls"]!.AsArray().Where(c => c!["node"]?.GetValue<string>() == "audio.sound.play@1")
            .Select(c => (Event: c!["event"]!.GetValue<string>(), Pitch: c["params"]!["pitch"]!.GetValue<double>())).ToArray();
        Assert.Contains(sounds, s => s.Event == "Grab");                            // the ladder
        Assert.Contains(sounds, s => s.Event == "Jump sound" && s.Pitch == 1.35);   // the air jump the feather gave
        Assert.Contains(sounds, s => s.Event == "Win");
        var globals = r["variables"]!["global"]!;
        Assert.Equal(2, globals["coins"]!.GetValue<double>());
        Assert.Equal(2, globals["checkpoint"]!.GetValue<double>());
        Assert.True(globals["won"]!.GetValue<bool>());
        var player = r["modules"]!["characters"]!["Player"]!;
        Assert.False(player["player"]!.GetValue<bool>(), player.ToJsonString());
        var at = player["position"]!.AsArray().Select(v => v!.GetValue<double>()).ToArray();
        Assert.True(Math.Abs(at[1] - 6) < 0.01 && Math.Abs(at[2] - 12) < 0.01, player.ToJsonString());
    }

    [Fact]
    public void TheCameraTourDemoSwitchesShotsWithButtonsAndTheGateCutscene()
    {
        // Lock-on, aim, first person and back with Revert; the lever's animation shot flies over the gate and
        // gives the camera back when it ends; the boom pad shakes it.
        var demo = JsonNode.Parse(File.ReadAllText(Path.Combine(RepoRoot(), "modules/camera/unity/Editor/Demo/Data/camera-tour.json")))!;
        var events = demo["events"]!.AsArray();
        const string Setup = """
            {"characters": {"Player": {"position": [0, 0, -9], "forward": [0, 0, 1]}, "Target Dummy": {"position": [9, 0, -9], "player": false}},
             "floor": 0,
             "shots": {"Player Shot": {"kind": "third-person", "follow": "Player", "main": true, "distance": 5.5, "side": 0.45},
                       "Aim Shot": {"kind": "third-person", "follow": "Player", "distance": 2.8, "side": 1.0, "fov": 42},
                       "Eyes Shot": {"kind": "first-person", "follow": "Player"},
                       "Lock Shot": {"kind": "lock-on", "follow": "Player", "distance": 4.5},
                       "Gate Dolly": {"kind": "animation", "path": [[9, 3, 30], [6, 4.5, 33], [0, 5.5, 32]], "duration": 4.5}},
             "camera": {"brain": "Main Camera"}}
            """;
        const string Steps = """
            [{"wait": 0.2}, {"press": "<Keyboard>/q"}, {"wait": 0.5}, {"release": "<Keyboard>/q"}, {"press": "<Keyboard>/q"}, {"wait": 0.5}, {"release": "<Keyboard>/q"},
             {"press": "<Keyboard>/f"}, {"wait": 0.3}, {"release": "<Keyboard>/f"}, {"press": "<Keyboard>/v"}, {"wait": 0.1}, {"release": "<Keyboard>/v"},
             {"press": "<Keyboard>/v"}, {"wait": 0.1}, {"release": "<Keyboard>/v"}, {"press": "<Keyboard>/f"}, {"wait": 0.5}, {"release": "<Keyboard>/f"},
             {"fire": "unity.physics.on-trigger-enter@1", "object": "Lever", "with": {"tag": "Player"}, "target": "Player"}, {"wait": 6.5},
             {"fire": "unity.physics.on-trigger-enter@1", "object": "Boom Pad", "with": {"tag": "Player"}, "target": "Player"}, {"ticks": 2}]
            """;
        var r = Result(Tools.EventSimulate(events: Json(events.ToJsonString()), steps: Json(Steps), setup: Json(Setup),
            globals: Json("""{"gateOpen": false, "arrived": false}"""), dt: 1.0 / 60));
        Assert.True(r["runs"]!["errors"]!.GetValue<int>() == 0, r["runs"]!.ToJsonString());
        var changes = r["modules"]!["camera_changes"]!.AsArray().Select(c => c!["to"]!.GetValue<string>()).ToArray();
        Assert.Equal(new[] { "Player Shot", "Lock Shot", "Player Shot", "Aim Shot", "Eyes Shot", "Aim Shot", "Player Shot", "Gate Dolly", "Player Shot" }, changes);
        Assert.True(r["variables"]!["global"]!["gateOpen"]!.GetValue<bool>());
        var camera = r["modules"]!["camera"]!;
        Assert.Equal("Player Shot", camera["shot"]!.GetValue<string>());
        Assert.Empty(camera["history"]!.AsArray());
        Assert.True(camera["trauma"]!.GetValue<double>() > 0.5, camera.ToJsonString());
        // "Camera: <shot>" messages from the camera's own Event.
        var messages = r["engine_calls"]!.AsArray().Where(c => c!["node"]?.GetValue<string>() == "unity.ui.show-message@1" && c["event"]?.GetValue<string>() == "Name the shot").ToArray();
        Assert.Equal(changes.Length, messages.Length);
    }

    [Fact]
    public void WritesOnlyInsideTheRoot()
    {
        var root = Directory.CreateTempSubdirectory("strand-mcp").FullName;
        var tools = new StrandTools(new Knowledge(new ServerOptions { Root = root }));
        var written = Result(tools.EventWrite("events/door.strand.json", Json(Door)));
        Assert.True(written["written"]!.GetValue<bool>());
        Assert.True(File.Exists(Path.Combine(root, "events", "door.strand.json")));
        Assert.True(tools.EventWrite("events/door.strand.json", Json(Door)).IsError);            // exists
        Assert.True(tools.EventWrite("../outside.json", Json(Door)).IsError);                     // outside the root
        Assert.True(tools.EventWrite("events/door.txt", Json(Door)).IsError);                     // not .json
        var read = Result(tools.EventRead("events/door.strand.json"));
        Assert.True(read["valid"]!.GetValue<bool>());
    }

    [Fact]
    public void ConformanceSuitePasses()
    {
        var r = Result(Tools.ConformanceRun());
        Assert.Equal(0, r["failed"]!.GetValue<int>());
        Assert.True(r["passed"]!.GetValue<int>() >= 79);
    }

    [Theory]
    [InlineData("instruction", null)]
    [InlineData("condition", null)]
    [InlineData("signal", "number")]
    [InlineData("trigger", null)]
    public void CoreScaffoldsCompile(string kind, string? returns)
    {
        var ps = Json("""[{"name":"amount","type":"number","default":2},{"name":"mode","type":"enum","values":["wait","continue"],"default":"wait"},{"name":"tint","type":"color"},{"name":"value","type":"any","default":null},{"name":"offset","type":"vector3","default":[0,1,0]}]""");
        var r = Result(Tools.NodeScaffold("game.test.thing@1", kind, "Thing", ps, "Does a thing.", "Thing {amount}", "box", returns, "core"));
        string code = r["usings"]!.GetValue<string>() + "\nnamespace T { static class Nodes { static void Add(NodeCatalog catalog, Host host, object source, object target) {\n"
            + string.Join('\n', r["code"]!.GetValue<string>().Split('\n').TakeWhile(l => !l.StartsWith("sealed class")))
            + "\n} }\n" + string.Join('\n', r["code"]!.GetValue<string>().Split('\n').SkipWhile(l => !l.StartsWith("sealed class"))) + "\n}";
        var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Append(typeof(Strand.Runtime.Host).Assembly.Location).Distinct();
        var refs = paths.Select(p => MetadataReference.CreateFromFile(p));
        var compilation = CSharpCompilation.Create("scaffold", new[] { CSharpSyntaxTree.ParseText(code) }, refs, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString()).ToList();
        Assert.True(errors.Count == 0, string.Join('\n', errors) + "\n" + code);
    }

    [Fact]
    public void ModuleScaffoldHasEveryFile()
    {
        var r = Result(Tools.ModuleScaffold("inventory", "Inventory", "com.mystudio.strand.inventory", "Items and bags."));
        var files = r["files"]!.AsObject().Select(f => f.Key).ToList();
        Assert.Contains("package.json", files);
        Assert.Contains("strand-module.json", files);
        Assert.Contains("Runtime/Mystudio.Strand.Inventory.asmdef", files);
        Assert.Contains("Runtime/InventoryModule.cs", files);
        Assert.True(Tools.ModuleScaffold("Bad Id", "x", "com.x.y").IsError);
    }

    [Fact]
    public async Task ServesToolsOverStdio()
    {
        var server = typeof(Knowledge).Assembly.Location;
        await using var client = await McpClient.CreateAsync(new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "strand", Command = "dotnet", Arguments = [server, "--root", Path.GetTempPath()],
        }));
        Assert.Contains("Strand builds game behavior", client.ServerInstructions);
        var tools = (await client.ListToolsAsync()).Select(t => t.Name).ToList();
        foreach (var name in new[] { "catalog_overview", "catalog_search", "catalog_describe", "guide_read", "guide_search", "spec_read", "event_validate", "event_port", "event_simulate", "event_read", "event_write", "scene_validate", "conformance_run", "node_scaffold", "module_scaffold" })
            Assert.Contains(name, tools);
        var result = await client.CallToolAsync("event_validate", new Dictionary<string, object?> { ["document"] = JsonNode.Parse(Door) });
        Assert.Contains("\"valid\": true", ((TextContentBlock)result.Content[0]).Text);
    }
}
