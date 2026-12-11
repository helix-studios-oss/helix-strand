#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Strand.Modules.Input;
using Strand.Modules.Save;
using Strand.Runtime;
using Strand.Values;

namespace Strand.GodotEngine.Tests
{
    /// <summary>Checks the Godot adapter in a running scene tree: nodes, Triggers and the ported modules.</summary>
    sealed class AdapterTests
    {
        readonly TestRunner runner;

        public AdapterTests(TestRunner runner) { this.runner = runner; }

        public IEnumerable<(string, Func<Node3D, Task>)> All()
        {
            yield return (nameof(TheCatalogHasGodotNodesAndModules), TheCatalogHasGodotNodesAndModules);
            yield return (nameof(EventsStartAndUseLocalVariables), EventsStartAndUseLocalVariables);
            yield return (nameof(SetActiveStopsTheEventsUnderANode), SetActiveStopsTheEventsUnderANode);
            yield return (nameof(TweensMoveNodesOverTime), TweensMoveNodesOverTime);
            yield return (nameof(InputBindingsFirePressAndRelease), InputBindingsFirePressAndRelease);
            yield return (nameof(TextColorMessagesAndCommands), TextColorMessagesAndCommands);
            yield return (nameof(SaveAndLoadRestoreTheScene), SaveAndLoadRestoreTheScene);
            yield return (nameof(GodotSignalsFireTriggers), GodotSignalsFireTriggers);
            yield return (nameof(AreasFireEnterAndExit), AreasFireEnterAndExit);
            yield return (nameof(SpawnPlacesASceneCopy), SpawnPlacesASceneCopy);
            yield return (nameof(PropertiesMethodsAndSignals), PropertiesMethodsAndSignals);
            yield return (nameof(InvalidDocumentsDoNotRun), InvalidDocumentsDoNotRun);
            yield return (nameof(TheBasicsDemoPlays), TheBasicsDemoPlays);
        }

        // ------------------------------------------------------------------ helpers

        static string J(string singleQuoted) => singleQuoted.Replace('\'', '"');

        static StrandEvent AddEvent(Node subject, string json, params Variant[] references)
        {
            var ev = new StrandEvent { Name = "Event", Document = J(json) };
            foreach (var r in references) ev.References.Add(r);
            subject.AddChild(ev);
            return ev;
        }

        static void Step(double dt = 1.0 / 60, int times = 1)
        {
            for (int i = 0; i < times; i++) StrandRunner.Current!.Step(dt, dt);
        }

        static Host Host => StrandRunner.EnsureHost();

        static void SetGlobal(string name, Value value) => Host.Variables.Set(VariableScope.Global, name, value);

        static Value Global(string name) => Host.Variables.TryGet(VariableScope.Global, name, out var v) ? v : Value.Null;

        static void Check(bool condition, string what)
        {
            if (!condition) throw new Exception(what);
        }

        static void Near(double actual, double expected, string what, double tolerance = 1e-3)
        {
            if (Math.Abs(actual - expected) > tolerance) throw new Exception($"{what}: expected {expected}, got {actual}");
        }

        // ------------------------------------------------------------------ tests

        Task TheCatalogHasGodotNodesAndModules(Node3D scene)
        {
            var ids = StrandCatalog.Current.All.Select(d => d.Id).ToHashSet();
            foreach (var id in new[]
            {
                "core.control.if@1", "godot.node.set-active@1", "godot.physics.on-enter@1", "godot.node.on-signal@1",
                "tween.transform.move-by@1", "tween.control.is-tweening@1", "audio.sound.play@1", "audio.music.play@1",
                "input.button.on-press@1", "input.move.with-input@1", "save.game.save@1", "save.game.on-load@1",
            })
                Check(ids.Contains(id), "missing " + id);
            Check(ids.Count(i => i.StartsWith("godot.")) == 27, "27 godot nodes, found " + ids.Count(i => i.StartsWith("godot.")));
            Check(ids.Count(i => i.StartsWith("tween.")) == 9, "9 tween nodes");
            Check(ids.Count(i => i.StartsWith("audio.")) == 6, "6 audio nodes");
            Check(ids.Count(i => i.StartsWith("input.")) == 6, "6 input nodes");
            Check(ids.Count(i => i.StartsWith("save.")) == 5, "5 save nodes");
            return Task.CompletedTask;
        }

        Task EventsStartAndUseLocalVariables(Node3D scene)
        {
            var box = new Node3D { Name = "Box" };
            scene.AddChild(box);
            var vars = new StrandVariables { Scope = StrandVariables.VariableScope.Local };
            vars.Variables["hp"] = 3;
            box.AddChild(vars);
            AddEvent(box, @"{ 'format': 'strand.event/0', 'id': 't1', 'name': 'Start',
              'triggers': [ { 'type': 'core.lifecycle.on-start@1' } ],
              'instructions': [
                { 'type': 'core.variables.set@1', 'params': { 'scope': 'local', 'name': 'hp',
                  'value': { 'signal': 'core.math.add@1', 'params': { 'a': { 'signal': 'core.variables.get@1', 'params': { 'scope': 'local', 'name': 'hp' } }, 'b': 2 } } } },
                { 'type': 'core.variables.set@1', 'params': { 'name': 'started', 'value': { 'signal': 'godot.node.name@1' } } }
              ] }");
            Check(Host.Variables.TryGet(VariableScope.Local, "hp", out var hp, box) && hp.AsNumber == 5, "local hp should be 5, is " + hp);
            Check(Global("started").ToText() == "Box", "the name Signal reads the Event's node");
            return Task.CompletedTask;
        }

        Task SetActiveStopsTheEventsUnderANode(Node3D scene)
        {
            SetGlobal("ticks", Value.FromNumber(0));
            var a = new Node3D { Name = "A" };
            scene.AddChild(a);
            AddEvent(a, @"{ 'format': 'strand.event/0', 'id': 't2', 'name': 'Count',
              'triggers': [ { 'type': 'core.lifecycle.on-tick@1' } ],
              'instructions': [ { 'type': 'core.variables.set@1', 'params': { 'name': 'ticks',
                'value': { 'signal': 'core.math.add@1', 'params': { 'a': { 'signal': 'core.variables.get@1', 'params': { 'name': 'ticks' } }, 'b': 1 } } } } ] }");
            var control = new Node { Name = "Control" };
            scene.AddChild(control);
            var ev = AddEvent(control, @"{ 'format': 'strand.event/0', 'id': 't2b', 'name': 'Switch',
              'triggers': [ { 'type': 'core.event.on-command@1', 'params': { 'command': 'off' } } ],
              'instructions': [
                { 'type': 'godot.node.set-active@1', 'params': { 'target': { 'object': '#0' }, 'active': false } },
                { 'type': 'core.variables.set@1', 'params': { 'name': 'a_active', 'value': true } },
                { 'type': 'core.control.if@1', 'params': { 'conditions': [ { 'type': 'godot.node.is-active@1', 'negate': true, 'params': { 'target': { 'object': '#0' } } } ],
                  'then': [ { 'type': 'core.variables.set@1', 'params': { 'name': 'a_active', 'value': false } } ] } }
              ] }", new NodePath("../../A"));
            Step(times: 3);
            Near(Global("ticks").AsNumber, 3, "ticks while active");
            ev.SendCommand("off");
            Check(!a.Visible && a.ProcessMode == Node.ProcessModeEnum.Disabled, "A is hidden and disabled");
            Check(Global("a_active").AsBool == false, "Is active is false");
            Step(times: 3);
            Near(Global("ticks").AsNumber, 3, "no ticks while inactive");
            Activity.SetActive(a, true);
            Step(times: 2);
            Near(Global("ticks").AsNumber, 5, "ticks again after reactivating");
            return Task.CompletedTask;
        }

        Task TweensMoveNodesOverTime(Node3D scene)
        {
            SetGlobal("tween_done", Value.False);
            var n3 = new Node3D { Name = "Mover" };
            scene.AddChild(n3);
            AddEvent(n3, @"{ 'format': 'strand.event/0', 'id': 't3', 'name': 'Move',
              'triggers': [ { 'type': 'core.lifecycle.on-start@1' } ],
              'instructions': [
                { 'type': 'tween.transform.move-by@1', 'params': { 'offset': [0, 2, 0], 'duration': 1, 'ease': 'linear' } },
                { 'type': 'core.variables.set@1', 'params': { 'name': 'tween_done', 'value': true } }
              ] }");
            var n2 = new Node2D { Name = "Mover2D" };
            scene.AddChild(n2);
            AddEvent(n2, @"{ 'format': 'strand.event/0', 'id': 't3b', 'name': 'Move 2D',
              'triggers': [ { 'type': 'core.lifecycle.on-start@1' } ],
              'instructions': [
                { 'type': 'tween.transform.move-to@1', 'params': { 'position': [100, 50, 0], 'duration': 1, 'ease': 'linear', 'mode': 'continue' } },
                { 'type': 'tween.transform.rotate-by@1', 'params': { 'angles': [0, 0, 90], 'duration': 1, 'ease': 'linear' } }
              ] }");
            Step(0.5);
            Near(n3.Position.Y, 1, "half way up");
            Near(n2.Position.X, 50, "2D half way");
            Near(n2.RotationDegrees, 45, "2D rotation half way", 0.01);
            Step(0.5);
            Near(n3.Position.Y, 2, "all the way up");
            Near(n2.Position.Y, 50, "2D at the end");
            Step(0.01);
            Check(Global("tween_done").AsBool, "the run goes on after the tween");
            Check(!Strand.Modules.Tween.StrandTweens.IsTweening(n3), "no tween left");
            return Task.CompletedTask;
        }

        Task InputBindingsFirePressAndRelease(Node3D scene)
        {
            SetGlobal("presses", Value.FromNumber(0));
            SetGlobal("released", Value.False);
            var n = new Node { Name = "Keys" };
            scene.AddChild(n);
            AddEvent(n, @"{ 'format': 'strand.event/0', 'id': 't4', 'name': 'Press',
              'triggers': [ { 'type': 'input.button.on-press@1', 'params': { 'binding': '<Keyboard>/k' } } ],
              'instructions': [ { 'type': 'core.variables.set@1', 'params': { 'name': 'presses',
                'value': { 'signal': 'core.math.add@1', 'params': { 'a': { 'signal': 'core.variables.get@1', 'params': { 'name': 'presses' } }, 'b': 1 } } } } ] }");
            var r = new Node { Name = "Release" };
            scene.AddChild(r);
            AddEvent(r, @"{ 'format': 'strand.event/0', 'id': 't4b', 'name': 'Release',
              'triggers': [ { 'type': 'input.button.on-release@1', 'params': { 'binding': '<Keyboard>/k|<Gamepad>/buttonSouth' } } ],
              'instructions': [ { 'type': 'core.variables.set@1', 'params': { 'name': 'released', 'value': true } } ] }");
            Step();
            InputBinding.Simulated.Add("<Keyboard>/k");
            Step(times: 3);
            Near(Global("presses").AsNumber, 1, "one press while held");
            Check(InputBinding.IsHeld("<Keyboard>/k|<Gamepad>/buttonSouth"), "either binding counts");
            Check(InputBinding.Vector("wasd") == Godot.Vector2.Zero, "no direction");
            InputBinding.Simulated.Add("<Keyboard>/d");
            InputBinding.Simulated.Add("<Keyboard>/w");
            var v = InputBinding.Vector("wasd");
            Near(v.X, Math.Sqrt(0.5), "wasd x");
            Near(v.Y, Math.Sqrt(0.5), "wasd y (up is positive)");
            InputBinding.Simulated.Clear();
            Step();
            Check(Global("released").AsBool, "release fires");
            Check(InputBinding.TryKey("f5", out var f5) && f5 == Key.F5, "f5 maps to F5");
            return Task.CompletedTask;
        }

        Task TextColorMessagesAndCommands(Node3D scene)
        {
            SetGlobal("pings", Value.FromNumber(0));
            var label = new Label { Name = "Score" };
            scene.AddChild(label);
            var mesh = new MeshInstance3D { Name = "Lamp", Mesh = new BoxMesh() };
            scene.AddChild(mesh);
            var panel = new Node3D { Name = "Panel" };
            scene.AddChild(panel);
            foreach (var name in new[] { "B1", "B2" })
            {
                var b = new Node3D { Name = name };
                panel.AddChild(b);
                AddEvent(b, @"{ 'format': 'strand.event/0', 'id': 'ping', 'name': 'Ping',
                  'triggers': [ { 'type': 'core.event.on-command@1', 'params': { 'command': 'ping' } } ],
                  'instructions': [ { 'type': 'core.variables.set@1', 'params': { 'name': 'pings',
                    'value': { 'signal': 'core.math.add@1', 'params': { 'a': { 'signal': 'core.variables.get@1', 'params': { 'name': 'pings' } }, 'b': 1 } } } } ] }");
            }
            var hub = new Node { Name = "Hub" };
            scene.AddChild(hub);
            AddEvent(hub, @"{ 'format': 'strand.event/0', 'id': 't5', 'name': 'Hub',
              'triggers': [ { 'type': 'core.lifecycle.on-start@1' } ],
              'instructions': [
                { 'type': 'godot.ui.set-text@1', 'params': { 'target': { 'object': '#0' }, 'text': { 'signal': 'core.text.concat@1', 'params': { 'parts': ['Score: ', 5] } } } },
                { 'type': 'godot.node.set-color@1', 'params': { 'target': { 'object': 'Lamp' }, 'color': '#FF0000' } },
                { 'type': 'godot.ui.show-message@1', 'params': { 'text': 'Hello', 'seconds': 1 } },
                { 'type': 'godot.event.send-command@1', 'params': { 'target': { 'object': '#1' }, 'command': 'ping', 'children': true } }
              ] }", new NodePath("../../Score"), new NodePath("../../Panel"));
            Check(label.Text == "Score: 5", "label text is " + label.Text);
            Check(mesh.MaterialOverride is BaseMaterial3D m && m.AlbedoColor.IsEqualApprox(new Color(1, 0, 0)), "the mesh turned red");
            Check(StrandRunner.Messages.Contains("Hello"), "the message is on screen");
            Near(Global("pings").AsNumber, 2, "both buttons got the command");
            Step(1.2);
            Check(!StrandRunner.Messages.Contains("Hello"), "the message went away");
            return Task.CompletedTask;
        }

        Task SaveAndLoadRestoreTheScene(Node3D scene)
        {
            var chest = new Node3D { Name = "Chest", Position = new Vector3(1, 0, 0) };
            scene.AddChild(chest);
            var vars = new StrandVariables();
            vars.Variables["coins"] = 7;
            chest.AddChild(vars);
            chest.AddChild(new StrandSaveState { Id = "test-chest", TransformState = true, ActiveState = true });
            SetGlobal("save_g", Value.FromNumber(3));
            StrandSaveSystem.Save(99);
            Check(StrandSaveSystem.Exists(99), "slot 99 exists");
            chest.Position = new Vector3(5, 5, 5);
            Host.Variables.Set(VariableScope.Local, "coins", Value.FromNumber(1), chest);
            SetGlobal("save_g", Value.FromNumber(0));
            Activity.SetActive(chest, false);
            Check(StrandSaveSystem.Load(99), "load works");
            Check(chest.Position.IsEqualApprox(new Vector3(1, 0, 0)), "position restored: " + chest.Position);
            Check(Host.Variables.TryGet(VariableScope.Local, "coins", out var coins, chest) && coins.AsNumber == 7, "locals restored");
            Near(Global("save_g").AsNumber, 3, "globals restored");
            Check(Activity.IsActive(chest), "active again");
            StrandSaveSystem.Delete(99);
            Check(!StrandSaveSystem.Exists(99), "slot 99 deleted");
            Check(!StrandSaveSystem.Load(99), "an empty slot does not load");
            return Task.CompletedTask;
        }

        Task GodotSignalsFireTriggers(Node3D scene)
        {
            SetGlobal("hit_amount", Value.FromNumber(0));
            var n = new Node3D { Name = "Target" };
            scene.AddChild(n);
            n.AddUserSignal("hit", new Godot.Collections.Array
            {
                new Godot.Collections.Dictionary { { "name", "amount" }, { "type", (int)Variant.Type.Int } },
                new Godot.Collections.Dictionary { { "name", "by" }, { "type", (int)Variant.Type.Object } },
            });
            AddEvent(n, @"{ 'format': 'strand.event/0', 'id': 't6', 'name': 'Hit',
              'triggers': [ { 'type': 'godot.node.on-signal@1', 'params': { 'signal': 'hit' } } ],
              'instructions': [
                { 'type': 'core.variables.set@1', 'params': { 'name': 'hit_amount', 'value': { 'signal': 'core.args.param@1', 'params': { 'name': 'arg1' } } } },
                { 'type': 'core.variables.set@1', 'params': { 'name': 'hit_by', 'value': { 'signal': 'godot.node.name@1', 'params': { 'target': { 'object': 'target' } } } } }
              ] }");
            var attacker = new Node { Name = "Orc" };
            scene.AddChild(attacker);
            n.EmitSignal("hit", 5, attacker);
            Near(Global("hit_amount").AsNumber, 5, "the signal argument arrives as arg1");
            Check(Global("hit_by").ToText() == "Orc", "the first node argument is the Target");
            return Task.CompletedTask;
        }

        async Task AreasFireEnterAndExit(Node3D scene)
        {
            SetGlobal("entered_by", Value.FromText(""));
            SetGlobal("exits", Value.FromNumber(0));
            var area = new Area3D { Name = "Zone" };
            area.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 1 } });
            scene.AddChild(area);
            AddEvent(area, @"{ 'format': 'strand.event/0', 'id': 't7', 'name': 'Zone',
              'triggers': [ { 'type': 'godot.physics.on-enter@1', 'params': { 'group': 'player' } } ],
              'instructions': [ { 'type': 'core.variables.set@1', 'params': { 'name': 'entered_by', 'value': { 'signal': 'godot.node.name@1', 'params': { 'target': { 'object': 'target' } } } } } ] }");
            var exit = new StrandEvent { Name = "Exit", Document = J(@"{ 'format': 'strand.event/0', 'id': 't7b', 'name': 'Leave',
              'triggers': [ { 'type': 'godot.physics.on-exit@1' } ],
              'instructions': [ { 'type': 'core.variables.set@1', 'params': { 'name': 'exits',
                'value': { 'signal': 'core.math.add@1', 'params': { 'a': { 'signal': 'core.variables.get@1', 'params': { 'name': 'exits' } }, 'b': 1 } } } } ] }") };
            area.AddChild(exit);
            var stranger = Body("Stranger", new Vector3(0, 0, 10));
            var hero = Body("Hero", new Vector3(10, 0, 0));
            hero.AddToGroup("player");
            scene.AddChild(stranger);
            scene.AddChild(hero);
            for (int i = 0; i < 3; i++) await runner.NextPhysicsFrame();
            stranger.GlobalPosition = Vector3.Zero;
            for (int i = 0; i < 4; i++) await runner.NextPhysicsFrame();
            Check(Global("entered_by").ToText() == "", "a body outside the group does not fire On enter");
            hero.GlobalPosition = new Vector3(0.2f, 0, 0);
            for (int i = 0; i < 4; i++) await runner.NextPhysicsFrame();
            Check(Global("entered_by").ToText() == "Hero", "On enter fired for Hero, got '" + Global("entered_by").ToText() + "'");
            hero.GlobalPosition = new Vector3(10, 0, 0);
            for (int i = 0; i < 4; i++) await runner.NextPhysicsFrame();
            Near(Global("exits").AsNumber, 1, "On exit fired once");

            static CharacterBody3D Body(string name, Vector3 at)
            {
                var body = new CharacterBody3D { Name = name, Position = at };
                body.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.5f } });
                return body;
            }
        }

        Task SpawnPlacesASceneCopy(Node3D scene)
        {
            var proto = new Node3D { Name = "Bullet" };
            var packed = new PackedScene();
            packed.Pack(proto);
            proto.Free();
            var gun = new Node3D { Name = "Gun", Position = new Vector3(3, 1, 0) };
            scene.AddChild(gun);
            var ev = AddEvent(gun, @"{ 'format': 'strand.event/0', 'id': 't8', 'name': 'Fire',
              'triggers': [ { 'type': 'core.event.on-command@1', 'params': { 'command': 'fire' } } ],
              'instructions': [ { 'type': 'godot.node.spawn@1', 'params': { 'scene': { 'asset': '#0' }, 'offset': [0, 0, -1] } } ] }", packed);
            var tree = scene.GetTree();
            var parent = tree.CurrentScene ?? tree.Root;
            int before = parent.GetChildCount();
            ev.SendCommand("fire");
            Check(parent.GetChildCount() == before + 1, "one copy added");
            var bullet = parent.GetChild(parent.GetChildCount() - 1) as Node3D;
            Check(bullet != null && bullet.GlobalPosition.IsEqualApprox(new Vector3(3, 1, -1)), "the copy is at the gun plus the offset");
            bullet!.QueueFree();
            return Task.CompletedTask;
        }

        Task PropertiesMethodsAndSignals(Node3D scene)
        {
            var sprite = new Sprite2D { Name = "Sprite" };
            scene.AddChild(sprite);
            var target = new TestTarget { Name = "Script" };
            scene.AddChild(target);
            int pinged = 0;
            target.Pinged += () => pinged++;
            var hub = new Node { Name = "Hub" };
            scene.AddChild(hub);
            AddEvent(hub, @"{ 'format': 'strand.event/0', 'id': 't9', 'name': 'Props',
              'triggers': [ { 'type': 'core.lifecycle.on-start@1' } ],
              'instructions': [
                { 'type': 'godot.node.set-property@1', 'params': { 'target': { 'object': '#0' }, 'property': 'modulate', 'value': '#00FF00' } },
                { 'type': 'godot.node.set-property@1', 'params': { 'target': { 'object': '#0' }, 'property': 'position:x', 'value': 12 } },
                { 'type': 'godot.node.call@1', 'params': { 'target': { 'object': '#1' }, 'method': 'Bump', 'args': [3] } },
                { 'type': 'godot.node.emit-signal@1', 'params': { 'target': { 'object': '#1' }, 'signal': 'Pinged' } },
                { 'type': 'core.variables.set@1', 'params': { 'name': 'prop_x', 'value': { 'signal': 'godot.node.property@1', 'params': { 'target': { 'object': '#0' }, 'property': 'position:x' } } } },
                { 'type': 'core.variables.set@1', 'params': { 'name': 'prop_color', 'value': { 'signal': 'godot.node.property@1', 'params': { 'target': { 'object': '#0' }, 'property': 'modulate' } } } }
              ] }", new NodePath("../../Sprite"), new NodePath("../../Script"));
            Check(sprite.Modulate.IsEqualApprox(new Color(0, 1, 0)), "modulate set from text");
            Near(sprite.Position.X, 12, "a sub-property set");
            Check(target.Bumped == 3, "the method ran with its argument");
            Check(pinged == 1, "the signal was emitted");
            Near(Global("prop_x").AsNumber, 12, "a property read back");
            Check(Global("prop_color").ToText() == "#00FF00", "colors read as text: " + Global("prop_color").ToText());
            return Task.CompletedTask;
        }

        Task InvalidDocumentsDoNotRun(Node3D scene)
        {
            var n = new Node { Name = "Broken" };
            scene.AddChild(n);
            var bad = AddEvent(n, "{ not json");
            Check(bad.Instance == null, "bad JSON does not load");
            var unknown = AddEvent(n, @"{ 'format': 'strand.event/0', 'id': 'x', 'name': 'Unknown',
              'triggers': [], 'instructions': [ { 'type': 'unity.gameobject.set-active@1' } ] }");
            Check(unknown.Instance == null, "a Unity-only node does not validate in Godot");
            return Task.CompletedTask;
        }

        async Task TheBasicsDemoPlays(Node3D scene)
        {
            var packed = GD.Load<PackedScene>("res://demo/basics.tscn");
            Check(packed != null, "the demo scene loads");
            var demo = packed!.Instantiate();
            scene.AddChild(demo);
            await runner.NextFrame();
            Step();
            var key = demo.GetNode<Node3D>("Key");
            var door = demo.GetNode<Node3D>("Door");
            var lamp = demo.GetNode<MeshInstance3D>("Lamp");
            Check(Global("hasKey").Kind == ValueKind.Bool && !Global("hasKey").AsBool, "hasKey starts false");
            Check(StrandRunner.Messages.Any(m => m.StartsWith("Welcome")), "the welcome message shows");
            float doorY = door.Position.Y;

            // Space without the key: the door shakes and stays.
            InputBinding.Simulated.Add("<Keyboard>/space");
            Step();
            InputBinding.Simulated.Clear();
            Step(0.1, 5);
            Near(door.Position.Y, doorY, "a locked door stays down");
            Check(StrandRunner.Messages.Any(m => m.StartsWith("Locked")), "the locked message shows");

            // K picks up the key: the lamp turns green and the key goes away.
            InputBinding.Simulated.Add("<Keyboard>/k");
            Step();
            InputBinding.Simulated.Clear();
            Check(Global("hasKey").AsBool, "hasKey is true after K");
            Step(0.1, 6);
            Check(!Activity.IsActive(key), "the key is gone");
            Check(lamp.MaterialOverride is BaseMaterial3D m && m.AlbedoColor.G > 0.7f && m.AlbedoColor.R < 0.4f, "the lamp is green");

            // F5 saves; Space opens the door.
            InputBinding.Simulated.Add("<Keyboard>/f5");
            Step();
            InputBinding.Simulated.Clear();
            Check(StrandSaveSystem.Exists(1), "F5 saved slot 1");
            InputBinding.Simulated.Add("<Keyboard>/space");
            Step();
            InputBinding.Simulated.Clear();
            Step(0.1, 13);
            Check(door.Position.Y > doorY + 2, "the door went up: " + door.Position.Y);

            // F9 loads: the key comes back as it was saved (gone), hasKey stays true.
            InputBinding.Simulated.Add("<Keyboard>/f9");
            Step();
            InputBinding.Simulated.Clear();
            Check(StrandRunner.Messages.Any(m => m.StartsWith("Game loaded")), "F9 loads");
            StrandSaveSystem.Delete(1);
            demo.QueueFree();
        }
    }
}
