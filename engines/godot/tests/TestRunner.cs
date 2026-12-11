#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Strand.Conformance;
using Strand.GodotEngine;

namespace Strand.GodotEngine.Tests
{
    /// <summary>
    /// Runs the Strand checks inside Godot and quits with exit code 0 when everything passes:
    /// <code>godot --headless --path engines/godot res://tests/run_tests.tscn -- [--conformance] [--adapter] [--export-catalog file]</code>
    /// With no options it runs the conformance suite and the adapter tests. Without --headless,
    /// <c>--capture-demo file.png</c> plays the Basics demo for a moment and saves a screenshot instead.
    /// </summary>
    public partial class TestRunner : Node
    {
        int failures;

        public override async void _Ready()
        {
            int code = 1;
            try
            {
                var args = OS.GetCmdlineUserArgs().ToList();
                int capture = args.IndexOf("--capture-demo");
                if (capture >= 0 && capture + 1 < args.Count)
                {
                    await CaptureDemo(args[capture + 1]);
                    GetTree().Quit(0);
                    return;
                }
                bool all = !args.Contains("--conformance") && !args.Contains("--adapter") && !args.Contains("--export-catalog");
                int export = args.IndexOf("--export-catalog");
                if (export >= 0)
                {
                    string path = export + 1 < args.Count ? args[export + 1] : "godot.catalog.json";
                    System.IO.File.WriteAllText(path, StrandCatalog.ExportJson());
                    GD.Print($"catalog written to {path} ({StrandCatalog.Current.All.Count()} nodes)");
                }
                if (all || args.Contains("--conformance")) RunConformance();
                if (all || args.Contains("--adapter")) await RunAdapterTests();
                GD.Print(failures == 0 ? "ALL PASSED" : $"{failures} FAILED");
                code = failures == 0 ? 0 : 1;
            }
            catch (Exception e)
            {
                GD.PrintErr("test runner crashed: " + e);
            }
            GetTree().Quit(code);
        }

        /// <summary>Plays the Basics demo, picks up the key with a simulated K press and saves a screenshot.</summary>
        async Task CaptureDemo(string file)
        {
            var demo = GD.Load<PackedScene>("res://demo/basics.tscn").Instantiate();
            GetTree().Root.CallDeferred(Node.MethodName.AddChild, demo);
            await ToSignal(GetTree().CreateTimer(1.2), SceneTreeTimer.SignalName.Timeout);
            Modules.Input.InputBinding.Simulated.Add("<Keyboard>/k");
            await ToSignal(GetTree().CreateTimer(0.2), SceneTreeTimer.SignalName.Timeout);
            Modules.Input.InputBinding.Simulated.Clear();
            await ToSignal(GetTree().CreateTimer(1.0), SceneTreeTimer.SignalName.Timeout);
            GetViewport().GetTexture().GetImage().SavePng(file);
            GD.Print("saved " + file);
        }

        void RunConformance()
        {
            string dir = ProjectSettings.GlobalizePath("res://tests/conformance-cases");
            var cases = ConformanceRunner.FindCases(dir);
            int passed = 0;
            foreach (var path in cases)
            {
                var result = ConformanceRunner.RunFile(path, StrandCatalog.Current);
                if (result.Passed) { passed++; continue; }
                failures++;
                GD.PrintErr($"FAIL conformance {result.Id}: {string.Join("; ", result.Failures)}");
            }
            GD.Print($"conformance: {passed}/{cases.Count} passed");
        }

        async Task RunAdapterTests()
        {
            StrandRunner.ManualTicks = true;
            var tests = new AdapterTests(this);
            int passed = 0, total = 0;
            foreach (var (name, test) in tests.All())
            {
                total++;
                var scene = new Node3D { Name = "Test_" + name };
                AddChild(scene);
                try
                {
                    await test(scene);
                    passed++;
                    GD.Print($"PASS {name}");
                }
                catch (Exception e)
                {
                    failures++;
                    GD.PrintErr($"FAIL {name}: {e.Message}\n{e.StackTrace}");
                }
                scene.QueueFree();
                await NextFrame();
            }
            StrandRunner.ManualTicks = false;
            GD.Print($"adapter: {passed}/{total} passed");
        }

        internal async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        internal async Task NextPhysicsFrame() => await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }
}
