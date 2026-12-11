using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using Strand.Conformance;
using Strand.Runtime;
using Strand.Stage.Modules;
using Strand.Values;
using Xunit;
using static Strand.Stage.Tests.Scenes;

namespace Strand.Stage.Tests
{
    public class ConformanceTests
    {
        public static IEnumerable<object[]> Cases()
        {
            var root = Path.Combine(RepoRoot(), "conformance", "cases");
            return ConformanceRunner.FindCases(root).Select(f => new object[] { Path.GetRelativePath(root, f) });
        }

        [Theory]
        [MemberData(nameof(Cases))]
        public void CasePassesWithTheStageCatalog(string file)
        {
            var result = ConformanceRunner.RunFile(Path.Combine(RepoRoot(), "conformance", "cases", file), StageCatalog.Create());
            Assert.True(result.Passed, string.Join("\n", result.Failures));
        }
    }

    public class CatalogTests
    {
        [Fact]
        public void TheCatalogSnapshotIsUpToDate()
        {
            // STRAND_UPDATE_SNAPSHOTS=1 dotnet test rewrites it.
            string path = Path.Combine(RepoRoot(), "engines", "stage", "catalog", "stage.catalog.json");
            string json = StageCatalog.ExportJson();
            if (Environment.GetEnvironmentVariable("STRAND_UPDATE_SNAPSHOTS") == "1") File.WriteAllText(path, json);
            Assert.True(File.Exists(path), "engines/stage/catalog/stage.catalog.json is missing: run the tests with STRAND_UPDATE_SNAPSHOTS=1");
            Assert.True(File.ReadAllText(path) == json, "engines/stage/catalog/stage.catalog.json is out of date: run the tests with STRAND_UPDATE_SNAPSHOTS=1");
        }

        [Fact]
        public void ModulesKeepTheirUnityIdsAndEveryNodeIsPresented()
        {
            var catalog = StageCatalog.Create();
            foreach (var id in new[] { "tween.transform.move-by@1", "input.button.on-press@1", "audio.sound.play@1", "save.game.save@1", "stage.object.spawn@1" })
                Assert.True(catalog.TryGet(id, out _), id);
            foreach (var node in catalog.All)
                if (node.Id.StartsWith("stage.", StringComparison.Ordinal))
                {
                    Assert.False(string.IsNullOrEmpty(node.Icon), node.Id + " has no icon");
                    Assert.False(string.IsNullOrEmpty(node.Summary), node.Id + " has no summary");
                }
        }
    }

    public class SceneTests
    {
        [Fact]
        public void ScenesAreCheckedWhenRead()
        {
            Assert.Throws<FormatException>(() => SceneDocument.Parse("{\"format\": \"strand.scene/9\"}"));
            var e = Assert.Throws<FormatException>(() => SceneDocument.Parse("{\"format\": \"strand.scene/0\", \"objects\": [{\"name\": \"A\", \"colour\": \"#FFF\"}]}"));
            Assert.Contains("objects/0/colour", e.Message);
            e = Assert.Throws<FormatException>(() => SceneDocument.Parse("{\"format\": \"strand.scene/0\", \"objects\": [{\"name\": \"A/B\"}]}"));
            Assert.Contains("objects/0/name", e.Message);
            e = Assert.Throws<FormatException>(() => SceneDocument.Parse("{\"format\": \"strand.scene/0\", \"objects\": [{\"name\": \"A\", \"events\": [{}]}]}"));
            Assert.Contains("document or file", e.Message);
            var ok = SceneDocument.Parse("{\"format\": \"strand.scene/0\", \"objects\": [{\"name\": \"A\", \"x-editor\": {\"folded\": true}, \"shape\": \"ellipse\"}]}");
            Assert.Equal("ellipse", ok.Objects[0].Shape);
        }

        [Fact]
        public void ChildrenFollowTheirParentsTransform()
        {
            var world = World(out var log);
            Load(world, @"{'format': 'strand.scene/0', 'objects': [
                {'name': 'Arm', 'position': [100, 100], 'rotation': 90, 'scale': [2, 2], 'children': [
                    {'name': 'Hand', 'position': [10, 0], 'size': [4, 6]}]}]}");
            var hand = world.Find("Arm/Hand")!;
            Assert.Equal(100, hand.WorldPosition.X, 3);
            Assert.Equal(120, hand.WorldPosition.Y, 3); // 90° clockwise on screen: +x becomes +y (down)
            Assert.Equal(90, hand.WorldRotation, 3);
            Assert.Equal(new Vector2(8, 12), hand.WorldSize);
            hand.WorldPosition = new Vector2(100, 80);
            Assert.Equal(-10, hand.Position.X, 3);
            Assert.Equal(0, hand.Position.Y, 3);
            Assert.Same(hand, world.Find("Hand"));
            Assert.Same(hand, world.Find("/Arm/Hand"));
            Assert.Same(world.Find("Arm"), world.Find("..", hand));
            NoErrors(log);
        }

        [Fact]
        public void EventsStartOnceEveryObjectExists()
        {
            var world = World(out var log);
            Load(world, @"{'format': 'strand.scene/0', 'variables': {'score': 3}, 'objects': [
                {'name': 'First', 'events': [" + Event("{'type': 'core.lifecycle.on-start@1'}",
                    "{'type': 'stage.ui.set-text@1', 'params': {'target': {'object': 'Second'}, 'text': 'hello'}}") + @"]},
                {'name': 'Second', 'locals': {'hp': 5}}]}");
            Assert.Equal("hello", world.Find("Second")!.Text);
            Assert.True(world.Host.Variables.TryGet(VariableScope.Global, "score", out var score));
            Assert.Equal(3, score.AsNumber);
            Assert.True(world.Host.Variables.TryGet(VariableScope.Local, "hp", out var hp, world.Find("Second")));
            Assert.Equal(5, hp.AsNumber);
            NoErrors(log);
        }

        [Fact]
        public void InvalidEventsAreReportedAndSkipped()
        {
            var world = World(out var log);
            Load(world, @"{'format': 'strand.scene/0', 'objects': [
                {'name': 'Broken', 'events': [" + Event("{'type': 'core.lifecycle.on-start@1'}", "{'type': 'nope.missing@1'}") + "]}]}");
            Assert.Contains(log, l => l.StartsWith("error: Broken › Event 1", StringComparison.Ordinal));
            Assert.Null(world.Find("Broken")!.Events[0].Instance);
        }

        [Fact]
        public void TurningAnObjectOffStopsTheEventsOfItsChildren()
        {
            var world = World(out var log);
            Load(world, @"{'format': 'strand.scene/0', 'objects': [
                {'name': 'Panel', 'children': [{'name': 'Clock', 'events': [" +
                    Event("{'type': 'core.lifecycle.on-tick@1'}", "{'type': 'core.variables.set@1', 'params': {'name': 'ticks', 'value': {'signal': 'core.math.add@1', 'params': {'a': {'signal': 'core.variables.get@1', 'params': {'name': 'ticks'}}, 'b': 1}}}}") + "]}]}]}");
            world.Host.Variables.Set(VariableScope.Global, "ticks", Value.FromNumber(0));
            Steps(world, 3);
            world.Find("Panel")!.SetActive(false);
            Steps(world, 3);
            Assert.False(world.Find("Clock")!.ActiveInHierarchy);
            world.Find("Panel")!.SetActive(true);
            Steps(world, 2);
            world.Host.Variables.TryGet(VariableScope.Global, "ticks", out var ticks);
            Assert.Equal(5, ticks.AsNumber);
            NoErrors(log);
            NoErrors(log);
        }
    }

    public class ObjectTests
    {
        [Fact]
        public void OverlapsFireEnterAndExitWithTheOtherObjectAsTarget()
        {
            var world = World(out var log);
            Load(world, @"{'format': 'strand.scene/0', 'objects': [
                {'name': 'Coin', 'position': [100, 100], 'size': [20, 20], 'collider': 'area', 'events': [" +
                    Event("{'type': 'stage.physics.on-enter@1', 'params': {'tag': 'player'}}",
                        "{'type': 'core.debug.log@1', 'params': {'text': {'signal': 'stage.object.name@1', 'params': {'target': {'object': 'target'}}}}}") + "," +
                    Event("{'type': 'stage.physics.on-exit@1'}", "{'type': 'core.debug.log@1', 'params': {'text': 'left'}}") + @"]},
                {'name': 'Rock', 'position': [100, 100], 'size': [10, 10], 'collider': 'solid'},
                {'name': 'Hero', 'position': [300, 100], 'size': [20, 20], 'collider': 'area', 'tags': ['Player']}]}");
            Steps(world, 1);
            Assert.DoesNotContain(log, l => l == "info: Hero");
            world.Find("Hero")!.Position = new Vector2(105, 100);
            Steps(world, 2);
            Assert.Single(log, l => l == "info: Hero");
            world.Find("Hero")!.SetActive(false);
            Steps(world, 1);
            Assert.Single(log, l => l == "info: left");
            NoErrors(log);
        }

        [Fact]
        public void SolidObjectsStopMovingSolids()
        {
            var world = World(out var log);
            Load(world, @"{'format': 'strand.scene/0', 'objects': [
                {'name': 'Wall', 'position': [200, 100], 'size': [20, 200], 'collider': 'solid'},
                {'name': 'Box', 'position': [100, 100], 'size': [20, 20], 'collider': 'solid', 'events': [" +
                    Event("{'type': 'core.lifecycle.on-start@1'}", "{'type': 'stage.object.keep-moving@1', 'params': {'velocity': [100, 20, 0]}}") + "]}]}");
            var box = world.Find("Box")!;
            Seconds(world, 2);
            Assert.True(box.Collider == "solid" && world.Find("Wall")!.Collider == "solid", "colliders");
            Assert.Equal(180, box.WorldPosition.X, 2); // stopped by the wall's left edge (190 - 10)
            Assert.True(box.WorldPosition.Y > 130, "it slides along the wall");
            Assert.True(world.Host.Events.Count > 0);
            NoErrors(log);
        }

        [Fact]
        public void SpawnCopiesATemplateWithItsEventsAndDestroyRemovesIt()
        {
            var world = World(out var log);
            Load(world, @"{'format': 'strand.scene/0', 'objects': [
                {'name': 'Bullet', 'active': false, 'size': [4, 4], 'locals': {'damage': 2}, 'events': [" +
                    Event("{'type': 'core.lifecycle.on-start@1'}",
                        "{'type': 'stage.object.keep-moving@1', 'params': {'velocity': [0, -100, 0], 'space': 'self'}}") + "," +
                    Event("{'type': 'core.lifecycle.on-start@1'}", "{'type': 'stage.object.destroy@1', 'params': {'delay': 0.5}}") + @"]},
                {'name': 'Gun', 'position': [50, 300], 'rotation': 90, 'events': [" +
                    Event("{'type': 'core.event.on-command@1', 'params': {'command': 'fire'}}",
                        "{'type': 'stage.object.spawn@1', 'params': {'template': {'object': 'Bullet'}, 'at': {'object': 'self'}, 'offset': [10, 0, 0]}}") + "]}]}");
            world.Find("Gun")!.Events[0].Instance!.SendCommand("fire");
            var bullets = world.Roots.Where(o => o.Name == "Bullet").ToList();
            Assert.Equal(2, bullets.Count);
            var copy = bullets[1];
            Assert.True(copy.ActiveInHierarchy);
            Assert.Equal(new Vector2(60, 300), copy.WorldPosition);
            Assert.True(world.Host.Variables.TryGet(VariableScope.Local, "damage", out var damage, copy));
            Assert.Equal(2, damage.AsNumber);
            Seconds(world, 0.25);
            Assert.True(copy.WorldPosition.X > 80, "rotated 90°, self space 'up' moves right"); // (0,-100) turned 90° clockwise is (100, 0)
            Seconds(world, 0.3);
            Assert.True(copy.IsDestroyed);
            Assert.Single(world.Roots, o => o.Name == "Bullet");
            NoErrors(log);
        }

        [Fact]
        public void ClicksGoToTheFrontMostObjectWithAnOnClickTrigger()
        {
            var input = new TestInput();
            var world = World(out var log, input);
            Load(world, @"{'format': 'strand.scene/0', 'objects': [
                {'name': 'Back', 'position': [100, 100], 'size': [200, 200], 'events': [" + Event("{'type': 'stage.pointer.on-click@1'}", "{'type': 'core.debug.log@1', 'params': {'text': 'back'}}") + @"]},
                {'name': 'Front', 'position': [100, 100], 'size': [50, 50], 'shape': 'ellipse', 'layer': 1, 'events': [" + Event("{'type': 'stage.pointer.on-click@1'}", "{'type': 'core.debug.log@1', 'params': {'text': 'front'}}") + "]}]}");
            void Click(float x, float y)
            {
                input.Pointer = new Vector2(x, y);
                input.Mouse.Add("leftButton");
                world.Step(0.016);
                input.Mouse.Clear();
                world.Step(0.016);
            }
            Click(100, 100);
            Click(20, 20);
            Click(122, 122); // inside Front's box but outside its ellipse
            Assert.Equal(new[] { "info: front", "info: back", "info: back" }, log.ToArray());
        }

        [Fact]
        public void ConditionsAndSignalsReadObjects()
        {
            var world = World(out var log);
            Load(world, @"{'format': 'strand.scene/0', 'objects': [
                {'name': 'Floor', 'position': [100, 200], 'size': [200, 20], 'collider': 'solid', 'tags': ['ground']},
                {'name': 'Hero', 'position': [100, 180], 'size': [20, 20], 'collider': 'solid', 'tags': ['player'], 'events': [" +
                    Event("{'type': 'core.event.on-command@1', 'params': {'command': 'check'}}",
                        @"{'type': 'core.control.if@1', 'params': {'conditions': [
                            {'type': 'stage.physics.is-touching@1', 'params': {'tag': 'ground'}},
                            {'type': 'stage.object.has-tag@1', 'params': {'tag': 'PLAYER'}},
                            {'type': 'stage.object.is-active@1'}],
                          'then': [{'type': 'core.debug.log@1', 'params': {'text': {'signal': 'stage.object.position@1'}}}]}}") + "]}]}");
            world.Find("Hero")!.Events[0].Instance!.SendCommand("check");
            Assert.Equal(new[] { "info: (100, 180, 0)" }, log.ToArray());
        }
    }

    public class ModuleTests
    {
        [Fact]
        public void TweensMoveTurnScaleAndColorObjects()
        {
            var world = World(out var log);
            Load(world, @"{'format': 'strand.scene/0', 'objects': [
                {'name': 'Box', 'position': [0, 0], 'color': '#FF0000', 'events': [" + Event("{'type': 'core.lifecycle.on-start@1'}", @"
                    {'type': 'tween.transform.move-by@1', 'params': {'offset': [100, 50, 0], 'duration': 1, 'ease': 'linear', 'mode': 'continue'}},
                    {'type': 'tween.transform.rotate-by@1', 'params': {'angles': [0, 0, 720], 'duration': 1, 'mode': 'continue'}},
                    {'type': 'tween.transform.scale-to@1', 'params': {'scale': [2, 3, 1], 'duration': 1, 'mode': 'continue'}},
                    {'type': 'tween.renderer.color-to@1', 'params': {'color': '#0000FF', 'duration': 1}},
                    {'type': 'tween.renderer.fade@1', 'params': {'alpha': 0.5, 'duration': 0}}") + "]}]}");
            var box = world.Find("Box")!;
            Seconds(world, 0.5);
            Assert.Equal(50, box.Position.X, 1);
            Assert.True(world.Host.Events[0].ActiveRuns.Count == 1);
            Seconds(world, 0.6);
            Assert.Equal(100, box.Position.X, 3);
            Assert.Equal(50, box.Position.Y, 3);
            Assert.Equal(720, box.Rotation, 3);
            Assert.Equal(new Vector2(2, 3), box.Scale);
            Assert.Equal("#0000FF80", box.Color.ToHex());
            NoErrors(log);
        }

        [Fact]
        public void InputBindingsFireTriggersAndMoveObjects()
        {
            var input = new TestInput();
            var world = World(out var log, input);
            Load(world, @"{'format': 'strand.scene/0', 'size': [400, 300], 'objects': [
                {'name': 'Ship', 'position': [200, 150], 'size': [20, 20], 'events': [" +
                    Event("{'type': 'core.lifecycle.on-start@1'}", "{'type': 'input.move.with-input@1', 'params': {'speed': 100, 'onScreen': true, 'margin': 0}}") + "," +
                    Event("{'type': 'input.button.on-press@1', 'params': {'binding': '<Keyboard>/space|<Gamepad>/buttonSouth'}}", "{'type': 'core.debug.log@1', 'params': {'text': 'press'}}") + "," +
                    Event("{'type': 'input.button.on-release@1', 'params': {'binding': '<Keyboard>/space|<Gamepad>/buttonSouth'}}", "{'type': 'core.debug.log@1', 'params': {'text': 'release'}}") + "]}]}");
            var ship = world.Find("Ship")!;
            input.Keys.Add("d");
            input.Keys.Add("w");
            Seconds(world, 0.5);
            var p = ship.WorldPosition;
            Assert.True(p.X > 230 && p.Y < 120, $"moved right and up: {p}");
            input.Keys.Clear();
            input.Keys.Add("leftArrow");
            Seconds(world, 5);
            Assert.Equal(10, ship.WorldPosition.X, 2); // stays on screen
            input.Keys.Clear();
            world.Simulated.Add("<Keyboard>/space");
            Steps(world, 2);
            world.Simulated.Clear();
            Steps(world, 2);
            input.Pad.Add("buttonSouth");
            Steps(world, 2);
            input.Pad.Clear();
            Steps(world, 2);
            Assert.Equal(new[] { "info: press", "info: release", "info: press", "info: release" }, log.ToArray());
        }

        [Fact]
        public void SoundsPlayOnChannelsAndMusicCrossfades()
        {
            var audio = new TestAudio();
            var world = World(out var log, audio: audio);
            string folder = Path.Combine(Path.GetTempPath(), "strand-stage-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "a.wav"), "");
            File.WriteAllText(Path.Combine(folder, "b.wav"), "");
            string scene = Path.Combine(folder, "music.scene.json");
            File.WriteAllText(scene, (@"{'format': 'strand.scene/0', 'objects': [{'name': 'Jukebox', 'events': [" + Event("{'type': 'core.event.on-command@1', 'params': {'command': 'go'}}", @"
                {'type': 'audio.channel.set-volume@1', 'params': {'channel': 'sfx', 'volume': 0.5}},
                {'type': 'audio.sound.play@1', 'params': {'clip': {'asset': 'a.wav'}, 'volume': 0.8}},
                {'type': 'audio.music.play@1', 'params': {'clip': {'asset': '#0'}, 'fade': 0}},
                {'type': 'audio.music.play@1', 'params': {'clip': {'asset': 'a.wav'}, 'fade': 1}}", references: "'b.wav'") + "]}]}").Replace('\'', '"'));
            world.LoadSceneFile(scene);
            world.Find("Jukebox")!.Events[0].Instance!.SendCommand("go");
            Assert.Equal(3, audio.Voices.Count);
            Assert.Equal(0.4f, audio.Voices[0].Level, 3);
            Assert.EndsWith("b.wav", audio.Voices[1].Path);
            Seconds(world, 0.5);
            Assert.InRange(audio.Voices[1].Level, 0.45f, 0.55f);
            Assert.InRange(audio.Voices[2].Level, 0.45f, 0.55f);
            Seconds(world, 0.6);
            Assert.False(audio.Voices[1].Playing);
            Assert.Equal(1f, audio.Voices[2].Level, 3);
            NoErrors(log);
        }

        [Fact]
        public void SaveAndLoadRestoreVariablesAndObjects()
        {
            var world = World(out var log);
            Load(world, @"{'format': 'strand.scene/0', 'variables': {'coins': 0}, 'objects': [
                {'name': 'Chest', 'position': [10, 20], 'locals': {'open': false}, 'save': {'id': 'chest', 'transform': true, 'active': true}},
                {'name': 'Game', 'events': [" +
                    Event("{'type': 'core.event.on-command@1', 'params': {'command': 'save'}}", "{'type': 'save.game.save@1', 'params': {'slot': 2}}") + "," +
                    Event("{'type': 'core.event.on-command@1', 'params': {'command': 'load'}}", "{'type': 'save.game.load@1', 'params': {'slot': 2}}, {'type': 'core.control.else@1', 'params': {'then': [{'type': 'core.debug.log@1', 'params': {'text': 'empty'}}]}}") + "," +
                    Event("{'type': 'save.game.on-load@1'}", "{'type': 'core.debug.log@1', 'params': {'text': 'loaded'}}") + "]}]}");
            var chest = world.Find("Chest")!;
            var game = world.Find("Game")!;
            game.Events[1].Instance!.SendCommand("load");
            world.Host.Variables.Set(VariableScope.Global, "coins", Value.FromNumber(7));
            world.Host.Variables.Set(VariableScope.Local, "open", Value.True, chest);
            game.Events[0].Instance!.SendCommand("save");
            world.Host.Variables.Set(VariableScope.Global, "coins", Value.FromNumber(1));
            world.Host.Variables.Set(VariableScope.Local, "open", Value.False, chest);
            chest.Position = new Vector2(99, 99);
            chest.SetActive(false);
            game.Events[1].Instance!.SendCommand("load");
            world.Host.Variables.TryGet(VariableScope.Global, "coins", out var coins);
            world.Host.Variables.TryGet(VariableScope.Local, "open", out var open, chest);
            Assert.Equal(7, coins.AsNumber);
            Assert.True(open.AsBool);
            Assert.Equal(new Vector2(10, 20), chest.Position);
            Assert.True(chest.ActiveSelf);
            Assert.Equal(new[] { "info: empty", "info: loaded" }, log.ToArray());
            var file = SaveFiles.Of(world).PathOf(2);
            Assert.Contains("\"format\":\"strand.save/0\"", File.ReadAllText(file).Replace(" ", ""));
        }

        [Fact]
        public void LoadingAnotherSceneKeepsGlobals()
        {
            var world = World(out var log);
            string folder = Path.Combine(Path.GetTempPath(), "strand-stage-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "one.scene.json"), (@"{'format': 'strand.scene/0', 'variables': {'level': 1}, 'objects': [{'name': 'Exit', 'events': [" +
                Event("{'type': 'core.event.on-command@1', 'params': {'command': 'next'}}",
                    "{'type': 'core.variables.set@1', 'params': {'name': 'level', 'value': 2}}, {'type': 'stage.scene.load@1', 'params': {'scene': 'two.scene.json'}}") + "]}]}").Replace('\'', '"'));
            File.WriteAllText(Path.Combine(folder, "two.scene.json"), (@"{'format': 'strand.scene/0', 'variables': {'level': 0}, 'objects': [{'name': 'Sign', 'events': [" +
                Event("{'type': 'core.lifecycle.on-start@1'}", "{'type': 'stage.ui.set-text@1', 'params': {'text': {'signal': 'core.variables.get@1', 'params': {'name': 'level'}}}}") + "]}]}").Replace('\'', '"'));
            world.LoadSceneFile(Path.Combine(folder, "one.scene.json"));
            world.Find("Exit")!.Events[0].Instance!.SendCommand("next");
            Assert.NotNull(world.Find("Exit"));
            world.Step(0.016);
            Assert.Null(world.Find("Exit"));
            Assert.Equal("2", world.Find("Sign")!.Text);
            Assert.EndsWith("two.scene.json", world.ScenePath);
            NoErrors(log);
        }
    }

    public class DemoTests
    {
        [Fact]
        public void TheBasicsDemoPlays()
        {
            var input = new TestInput();
            var audio = new TestAudio();
            var world = World(out var log, input, audio);
            world.LoadSceneFile(Path.Combine(RepoRoot(), "engines", "stage", "demo", "basics.scene.json"));
            Seconds(world, 0.5); // the lamp's first color tween
            Assert.Contains(world.Messages, m => m.Text.StartsWith("Welcome to Strand!", StringComparison.Ordinal));
            Assert.Contains("info: Strand demo started", log);
            var door = world.Find("Door")!;
            var key = world.Find("Key")!;
            var lamp = world.Find("Lamp")!;
            float doorY = door.WorldPosition.Y;

            void Press(string key)
            {
                input.Keys.Add(key);
                Steps(world, 2);
                input.Keys.Remove(key);
                Steps(world, 2);
            }

            Press("space"); // locked
            Assert.Contains(world.Messages, m => m.Text.StartsWith("Locked.", StringComparison.Ordinal));
            Assert.EndsWith("locked.wav", audio.Voices.Last().Path);
            Press("f5");
            Press("k");
            Seconds(world, 0.6);
            Assert.False(key.ActiveSelf);
            Assert.Equal("#3BD16F", lamp.Color.ToHex());
            Press("space");
            Seconds(world, 1.3);
            Assert.True(door.WorldPosition.Y < doorY - 150, "the door slides up");
            Seconds(world, 3); // waits 2 s, then falls back for 1 s
            Assert.Equal(doorY, door.WorldPosition.Y, 1);
            Press("f9");
            Seconds(world, 0.5);
            Assert.True(key.ActiveSelf);
            Assert.Equal(Vector2.One, key.Scale);
            Assert.Equal("#E5383B", lamp.Color.ToHex());
            Assert.Contains(world.Messages, m => m.Text == "Game loaded.");
            NoErrors(log);
        }
    }
}
